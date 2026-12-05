using Planaffe.Domain.Issues;
using Planaffe.Domain.Projects;

namespace Planaffe.Application.Ports;

public sealed record CycleMember(Guid? IssueId, int Number, string? Title, IssueStatus Status);

public interface ICycles
{
    Task LockProjectAsync(Guid projectId, CancellationToken token);
    Task<IReadOnlyList<Cycle>> ListAsync(Guid projectId, CancellationToken token);
    Task<Cycle> FindAsync(Guid projectId, Guid cycleId, CancellationToken token);
    Task<(Cycle Cycle, IReadOnlyList<CycleMember> Members)> ReadAsync(Guid projectId, Guid cycleId, CancellationToken token);
    Task<bool> ActiveAsync(Guid projectId, CancellationToken token);
    Task<IReadOnlyList<CycleMember>> MembersAsync(Cycle cycle, CancellationToken token);
    Task LockMembersAsync(Guid cycleId, CancellationToken token);
    Task SnapshotAsync(Cycle cycle, IReadOnlyList<CycleMember> members, CancellationToken token);
    Task AssignAsync(Guid projectId, Guid? cycleId, int[] numbers, Guid by, CancellationToken token);
    Task<Guid?> AssignmentAsync(Guid issueId, CancellationToken token);
    void Add(Cycle cycle);
    Task SaveAsync(Guid projectId, CancellationToken token);
}
