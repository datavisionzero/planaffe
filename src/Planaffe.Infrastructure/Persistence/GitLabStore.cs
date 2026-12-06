using Microsoft.EntityFrameworkCore;
using Npgsql;
using Planaffe.Application.Ports;
using Planaffe.Domain;
using Planaffe.Domain.History;
using Planaffe.Domain.Issues;
using Planaffe.Domain.Projects;

namespace Planaffe.Infrastructure.Persistence;

public sealed class GitLabStore(PlanaffeDbContext context, IIssues issues, ITransactions transactions, TimeProvider clock) : IGitLab
{
    private DbSet<GitLabConnection> Connections => context.Set<GitLabConnection>();
    private DbSet<MergeRequest> Requests => context.Set<MergeRequest>();

    public async Task<IReadOnlyList<GitLabConnection>> ConnectionsAsync(Guid projectId, CancellationToken token) =>
        await Connections.AsNoTracking().Where(c => c.ProjectId == projectId).OrderBy(c => c.Repository).ToListAsync(token);

    public async Task AddAsync(GitLabConnection connection, CancellationToken token)
    {
        Connections.Add(connection);
        try { await context.SaveChangesAsync(token); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Entry(connection).State = EntityState.Detached;
            throw Refusal.Validation("repository", "This repository is already connected to the project.");
        }
    }

    public async Task RemoveAsync(Guid projectId, Guid id, CancellationToken token)
    {
        if (await Connections.Where(c => c.ProjectId == projectId && c.Id == id).ExecuteDeleteAsync(token) == 0)
            throw new Refusal(RefusalCode.NotFound, "No such GitLab connection.");
    }

    public Task<GitLabConnection?> AuthenticateAsync(Guid id, byte[] hash, CancellationToken token) =>
        Connections.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.SecretHash == hash, token);

    public async Task<IReadOnlyList<MergeRequest>> ForIssueAsync(Guid issueId, CancellationToken token) =>
        await Requests.AsNoTracking().Where(m => m.IssueId == issueId).OrderByDescending(m => m.UpdatedAt)
            .ThenBy(m => m.Repository).ThenBy(m => m.Number).ToListAsync(token);

    public Task RecordAsync(GitLabConnection connection, MergeRequestUpdate update, IReadOnlySet<int> numbers, CancellationToken token) =>
        transactions.RunAsync(async () =>
        {
            // Serialize deliveries with each other, disconnect and project deletion.
            var live = await context.Database.SqlQuery<bool>($"""
                select true as "Value" from gitlab_connection c join project p on p.id = c.project_id
                where c.id = {connection.Id} and p.deleted_at is null for update of c for share of p
                """).ToListAsync(token);
            if (live.Count == 0) return false;

            var linked = Requests.Where(m => m.Repository == connection.Repository && m.Number == update.Number);
            var mentioned = numbers.ToArray();
            var ids = await context.IssueReads.Where(i => i.ProjectId == connection.ProjectId
                && (mentioned.Contains(i.Number) || linked.Any(m => m.IssueId == i.Id)))
                .Select(i => i.Id).Order().ToListAsync(token);

            var links = await linked.Where(m => ids.Contains(m.IssueId)).ToDictionaryAsync(m => m.IssueId, token);
            // An older delivery cannot introduce stale metadata on a newly mentioned issue either.
            if (links.Values.Any(m => m.UpdatedAt > update.UpdatedAt
                || (m.State == "merged" && update.State != "merged")
                || (m.UpdatedAt == update.UpdatedAt && m.State == "closed" && update.State == "open")))
                return false;

            foreach (var id in ids)
            {
                links.TryGetValue(id, out var link);
                var previous = link?.State;
                if (link is not null && link.UpdatedAt == update.UpdatedAt && link.State == update.State
                    && link.Title == update.Title && link.TargetBranch == update.TargetBranch) continue;

                var issue = await issues.LoadForWriteAsync(id, token);
                if (issue is null) continue;
                if (link is null)
                {
                    Requests.Add(new MergeRequest
                    {
                        IssueId = id,
                        Repository = connection.Repository,
                        Number = update.Number,
                        Title = update.Title,
                        State = update.State,
                        TargetBranch = update.TargetBranch,
                        UpdatedAt = update.UpdatedAt,
                    });
                }
                else
                {
                    link.Title = update.Title;
                    link.State = update.State;
                    link.TargetBranch = update.TargetBranch;
                    link.UpdatedAt = update.UpdatedAt;
                }
                if (previous != update.State)
                    context.History.Add(HistoryEntry.OnIssue(id, connection.ConfiguredBy, update.UpdatedAt, HistoryField.MergeRequest,
                        previous, update.State, $"{connection.Repository}!{update.Number}"));
                issue.Touch(clock.GetUtcNow());
            }
            await context.SaveChangesAsync(token);
            return true;
        }, token);
}
