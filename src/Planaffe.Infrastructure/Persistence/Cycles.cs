using Microsoft.EntityFrameworkCore;
using Planaffe.Application.Ports;
using Planaffe.Domain;
using Planaffe.Domain.History;
using Planaffe.Domain.Projects;

namespace Planaffe.Infrastructure.Persistence;

public sealed class Cycles(PlanaffeDbContext db, TimeProvider clock) : ICycles
{
    // All membership and lifecycle writes take the same row first, including bulk issue creation.
    public async Task LockProjectAsync(Guid projectId, CancellationToken token)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Cycle writes require a transaction.");
        var ids = await db.Database.SqlQuery<Guid>($"""select id as "Value" from project where id = {projectId} and deleted_at is null for update""").ToListAsync(token);
        if (ids.Count == 0) throw new Refusal(RefusalCode.NotFound, "No such project.");
    }

    public async Task<IReadOnlyList<Cycle>> ListAsync(Guid projectId, CancellationToken token) =>
        await db.Set<Cycle>().AsNoTracking().Where(c => c.ProjectId == projectId)
            .OrderByDescending(c => c.StartDate).ThenBy(c => c.Name).ThenBy(c => c.Id).ToListAsync(token);

    public async Task<Cycle> FindAsync(Guid projectId, Guid cycleId, CancellationToken token) =>
        await db.Set<Cycle>().SingleOrDefaultAsync(c => c.ProjectId == projectId && c.Id == cycleId, token)
            ?? throw new Refusal(RefusalCode.NotFound, "No such cycle in this project.");

    public async Task<(Cycle Cycle, IReadOnlyList<CycleMember> Members)> ReadAsync(Guid projectId, Guid cycleId, CancellationToken token)
    {
        // A single snapshot keeps metadata and membership consistent during a concurrent finish.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, token);
        var cycle = await FindAsync(projectId, cycleId, token);
        var members = await MembersAsync(cycle, token);
        await tx.CommitAsync(token);
        return (cycle, members);
    }

    public Task<bool> ActiveAsync(Guid projectId, CancellationToken token) =>
        db.Set<Cycle>().AnyAsync(c => c.ProjectId == projectId && c.StartedAt != null && c.FinishedAt == null, token);

    public async Task<IReadOnlyList<CycleMember>> MembersAsync(Cycle cycle, CancellationToken token)
    {
        if (cycle.FinishedAt.HasValue)
            return await (from s in db.Set<CycleSnapshot>()
                          join live in db.IssueReads on s.IssueId equals live.Id into available
                          from issue in available.DefaultIfEmpty()
                          where s.CycleId == cycle.Id
                          orderby (int?)issue.Number, s.Id
                          select new CycleMember((Guid?)issue.Id, (int?)issue.Number ?? 0, issue.Title, s.Status)).ToListAsync(token);

        var assigned = db.Set<CycleAssignment>().Where(a => a.CycleId == cycle.Id);
        return await db.IssueReads.Where(i => assigned.Any(a => a.IssueId == i.Id)).OrderBy(i => i.Number)
            .Select(i => new CycleMember(i.Id, i.Number, i.Title, i.Status)).ToListAsync(token);
    }

    public Task LockMembersAsync(Guid cycleId, CancellationToken token) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            select i.id from issue i join cycle_assignment a on a.issue_id = i.id
            where a.cycle_id = {cycleId} order by i.id for update of i
            """, token);

    public async Task SnapshotAsync(Cycle cycle, IReadOnlyList<CycleMember> members, CancellationToken token)
    {
        db.AddRange(members.Select(m => new CycleSnapshot(Guid.CreateVersion7(), cycle.Id, m.IssueId, m.Status)));
        // A soft-deleted issue is absent from the snapshot; restoring it later must leave it unplanned.
        await db.Set<CycleAssignment>().Where(a => a.CycleId == cycle.Id && !db.IssueReads.Any(i => i.Id == a.IssueId))
            .ExecuteDeleteAsync(token);
    }

    public async Task AssignAsync(Guid projectId, Guid? cycleId, int[] numbers, Guid by, CancellationToken token)
    {
        if (cycleId is { } id && (await FindAsync(projectId, id, token)).FinishedAt.HasValue)
            throw new Refusal(RefusalCode.Transition, "A finished cycle cannot receive issues.");
        if (numbers.Length == 0) return;

        var ids = await db.Database.SqlQuery<Guid>($"""
            select id as "Value" from issue where project_id = {projectId} and deleted_at is null
            and number = any({numbers}) order by id for update
            """).ToListAsync(token);
        if (ids.Count != numbers.Length)
            throw Refusal.Validation("issues", "Every selected issue must still exist in this project.");
        var assignments = db.Set<CycleAssignment>();
        var now = clock.GetUtcNow();
        var before = await assignments.AsNoTracking().Where(a => ids.Contains(a.IssueId)).ToDictionaryAsync(a => a.IssueId, a => a.CycleId, token);
        var changed = ids.Where(i => !before.TryGetValue(i, out var previous) ? cycleId.HasValue : previous != cycleId).ToArray();
        if (changed.Length == 0) return;
        await assignments.Where(a => changed.Contains(a.IssueId)).ExecuteDeleteAsync(token);
        foreach (var issue in changed)
        {
            if (cycleId is { } destination) db.Add(new CycleAssignment(issue, destination));
            db.Add(HistoryEntry.OnIssue(issue, by, now, HistoryField.Cycle, before.TryGetValue(issue, out var old) ? old.ToString() : null, cycleId?.ToString()));
        }
        await db.Issues.Where(i => changed.Contains(i.Id)).ExecuteUpdateAsync(set => set.SetProperty(i => i.UpdatedAt, now), token);
    }

    public Task<Guid?> AssignmentAsync(Guid issueId, CancellationToken token) =>
        db.Set<CycleAssignment>().Where(a => a.IssueId == issueId).Select(a => (Guid?)a.CycleId).SingleOrDefaultAsync(token);

    public void Add(Cycle cycle) => db.Add(cycle);

    public async Task SaveAsync(Guid projectId, CancellationToken token)
    {
        await db.SaveChangesAsync(token);
        var channel = $"planaffe_{projectId:N}";
        await db.Database.ExecuteSqlInterpolatedAsync($"select pg_notify({channel}, '')", token);
    }
}
