using Planaffe.Application.Ports;
using Planaffe.Domain;
using Planaffe.Domain.Issues;
using Planaffe.Domain.Projects;

namespace Planaffe.Application.Acts;

public sealed record CreateCycleRequest(string Name, DateOnly StartDate, DateOnly EndDate);
public sealed record AssignCycleRequest(Guid? Cycle, IReadOnlyList<string> Issues);
public sealed record FinishCycleRequest(Guid? Successor, bool StartSuccessor, IReadOnlyList<string> Carry, IReadOnlyList<string> Unplan);
public sealed record CycleShape(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, string Status, bool EndDateReached,
    IdentityRef? StartedBy, DateTimeOffset? StartedAt, IdentityRef? FinishedBy, DateTimeOffset? FinishedAt);
public sealed record CycleIssueShape(string? Key, string? Title, IssueStatus Status);
public sealed record CycleDetail(CycleShape Cycle, IReadOnlyList<CycleIssueShape> Issues, int Done, int Canceled, int Open);

public sealed class CycleActs(IProjects projects, ProjectScope scope, ICycles cycles, IIdentities identities, ICallerIdentity caller,
    ITransactions transactions, InstanceSettings settings, TimeProvider clock)
{
    public async Task<IReadOnlyList<CycleShape>> ListAsync(string key, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        return await ShapesAsync(await cycles.ListAsync(project.Id, token), token);
    }

    public async Task<CycleDetail> ReadAsync(string key, Guid id, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        var (cycle, members) = await cycles.ReadAsync(project.Id, id, token);
        var done = members.Count(m => m.Status == IssueStatus.Done);
        var canceled = members.Count(m => m.Status == IssueStatus.Canceled);
        return new CycleDetail((await ShapesAsync([cycle], token))[0],
            [.. members.Select(m => new CycleIssueShape(m.IssueId.HasValue ? IssueKey.Of(project.Key, m.Number) : null, m.Title, m.Status))],
            done, canceled, members.Count - done - canceled);
    }

    public async Task<CycleShape> CreateAsync(string key, CreateCycleRequest request, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        var cycle = Cycle.Plan(project.Id, request.Name, request.StartDate, request.EndDate);
        await transactions.RunAsync(async () =>
        {
            await cycles.LockProjectAsync(project.Id, token);
            cycles.Add(cycle);
            await cycles.SaveAsync(project.Id, token);
            return true;
        }, token);
        return (await ShapesAsync([cycle], token))[0];
    }

    public async Task StartAsync(string key, Guid id, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        await transactions.RunAsync(async () =>
        {
            await cycles.LockProjectAsync(project.Id, token);
            var cycle = await cycles.FindAsync(project.Id, id, token);
            if (await cycles.ActiveAsync(project.Id, token))
                throw new Refusal(RefusalCode.Transition, "Finish the active cycle before starting another.");
            cycle.Start(caller.Caller.Id, clock.GetUtcNow());
            await cycles.SaveAsync(project.Id, token);
            return true;
        }, token);
    }

    public async Task AssignAsync(string key, AssignCycleRequest request, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        var numbers = Numbers(project, request.Issues);
        if (numbers.Length == 0) throw Refusal.Validation("issues", "Select at least one issue.");
        await transactions.RunAsync(async () =>
        {
            await cycles.LockProjectAsync(project.Id, token);
            await cycles.AssignAsync(project.Id, request.Cycle, numbers, caller.Caller.Id, token);
            await cycles.SaveAsync(project.Id, token);
            return true;
        }, token);
    }

    public async Task FinishAsync(string key, Guid id, FinishCycleRequest request, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        var carry = Numbers(project, request.Carry);
        var unplan = Numbers(project, request.Unplan);
        if (request.Successor == id || request.Successor is null && (carry.Length > 0 || request.StartSuccessor))
            throw Refusal.Validation("successor", "Choose a planned successor to receive work or start next.");
        await transactions.RunAsync(async () =>
        {
            await cycles.LockProjectAsync(project.Id, token);
            var cycle = await cycles.FindAsync(project.Id, id, token);
            var successor = request.Successor is { } next ? await cycles.FindAsync(project.Id, next, token) : null;
            if (successor?.StartedAt is not null)
                throw Refusal.Validation("successor", "The successor must still be planned.");

            await cycles.LockMembersAsync(id, token);
            var members = await cycles.MembersAsync(cycle, token);
            var open = members.Where(m => m.Status is not IssueStatus.Done and not IssueStatus.Canceled).Select(m => m.Number).ToHashSet();
            if (carry.Length + unplan.Length != open.Count || !open.SetEquals(carry.Concat(unplan)))
                throw new Refusal(RefusalCode.Stale, "The unfinished issues changed. Refresh and choose where each goes.");
            var now = clock.GetUtcNow();
            var actor = caller.Caller.Id;
            cycle.Finish(actor, now);
            await cycles.SnapshotAsync(cycle, members, token);
            await cycles.AssignAsync(project.Id, request.Successor, carry, actor, token);
            await cycles.AssignAsync(project.Id, null, members.Select(m => m.Number).Except(carry).ToArray(), actor, token);
            // Release the partial unique index before acquiring it for the successor in this transaction.
            await cycles.SaveAsync(project.Id, token);
            if (request.StartSuccessor)
            {
                successor!.Start(actor, now);
                await cycles.SaveAsync(project.Id, token);
            }
            return true;
        }, token);
    }

    private async Task<Project> ProjectAsync(string key, CancellationToken token)
    {
        var project = await projects.LiveAsync(key, settings, token);
        await scope.RequireAsync(project.Id, token);
        return project;
    }

    private async Task<IReadOnlyList<CycleShape>> ShapesAsync(IReadOnlyList<Cycle> rows, CancellationToken token)
    {
        var ids = rows.SelectMany(c => new[] { c.StartedBy, c.FinishedBy }).OfType<Guid>().Distinct().ToArray();
        var people = await identities.FindManyAsync(ids, token);
        IdentityRef? Person(Guid? id) => id is { } who && people.TryGetValue(who, out var person) ? IdentityRef.Of(person) : null;
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        return [.. rows.Select(c => new CycleShape(c.Id, c.Name, c.StartDate, c.EndDate,
            c.FinishedAt.HasValue ? "finished" : c.StartedAt.HasValue ? "active" : "planned",
            c.StartedAt.HasValue && !c.FinishedAt.HasValue && today > c.EndDate,
            Person(c.StartedBy), c.StartedAt, Person(c.FinishedBy), c.FinishedAt))];
    }

    private static int[] Numbers(Project project, IReadOnlyList<string>? keys)
    {
        if (keys is null) throw Refusal.Validation("issues", "Supply the issue keys.");
        return [.. keys.Select(key => IssueKey.TryParse(key, out var prefix, out var number) && prefix == project.Key
            ? number : throw Refusal.Validation("issues", "Select issue keys from this project.")).Distinct()];
    }
}
