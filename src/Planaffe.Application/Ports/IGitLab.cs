using Planaffe.Domain.Issues;
using Planaffe.Domain.Projects;

namespace Planaffe.Application.Ports;

public interface IGitLab
{
    Task<IReadOnlyList<GitLabConnection>> ConnectionsAsync(Guid projectId, CancellationToken token);
    Task AddAsync(GitLabConnection connection, CancellationToken token);
    Task RemoveAsync(Guid projectId, Guid id, CancellationToken token);
    Task<GitLabConnection?> AuthenticateAsync(Guid id, byte[] hash, CancellationToken token);
    Task<IReadOnlyList<MergeRequest>> ForIssueAsync(Guid issueId, CancellationToken token);
    Task RecordAsync(GitLabConnection connection, MergeRequestUpdate update, IReadOnlySet<int> numbers, CancellationToken token);
}

public sealed record MergeRequestUpdate(long Number, string Title, string TargetBranch, string State, DateTimeOffset UpdatedAt);
