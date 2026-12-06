using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Planaffe.Application.Ports;
using Planaffe.Domain;
using Planaffe.Domain.Identities;
using Planaffe.Domain.Projects;

namespace Planaffe.Application.Acts;

public sealed record GitLabConnectionShape(Guid Id, string Repository);
public sealed record ConnectGitLabRequest(string Repository);
public sealed record ConnectedGitLab(Guid Id, string Repository, string Secret);

public sealed class GitLabConnections(ICallerIdentity caller, ProjectScope scope, IProjects projects, InstanceSettings settings, IGitLab store)
{
    private async Task<Project> ProjectAsync(string key, CancellationToken token)
    {
        caller.Caller.RequireUser("manage GitLab connections");
        var project = await projects.LiveAsync(key, settings, token);
        await scope.RequireAsync(project.Id, token);
        return project;
    }

    public async Task<IReadOnlyList<GitLabConnectionShape>> ListAsync(string key, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        var connections = await store.ConnectionsAsync(project.Id, token);
        return [.. connections.Select(c => new GitLabConnectionShape(c.Id, c.Repository))];
    }

    public async Task<ConnectedGitLab> ConnectAsync(string key, string? repository, CancellationToken token)
    {
        var project = await ProjectAsync(key, token);
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var connection = new GitLabConnection
        {
            ProjectId = project.Id,
            Repository = GitLabConnection.RepositoryUrl(repository),
            ConfiguredBy = caller.Caller.Id,
            SecretHash = TokenSecret.HashOf(secret),
        };
        await store.AddAsync(connection, token);
        return new(connection.Id, connection.Repository, secret);
    }

    public async Task RemoveAsync(string key, Guid id, CancellationToken token) =>
        await store.RemoveAsync((await ProjectAsync(key, token)).Id, id, token);
}

public sealed partial class ReceiveGitLab(IGitLab store, IProjects projects)
{
    public async Task<GitLabConnection> AuthenticateAsync(Guid id, string? secret, CancellationToken token)
    {
        if (secret?.Length == 64 && await store.AuthenticateAsync(id, TokenSecret.HashOf(secret), token) is { } connection)
            return connection;
        throw new Refusal(RefusalCode.Unauthenticated, "Invalid GitLab webhook credentials.");
    }

    public async Task RecordAsync(GitLabConnection connection, string? repository, long number, string? title,
        string? sourceBranch, string? targetBranch, string? description, string? state, string? updatedAt, CancellationToken token)
    {
        if (GitLabConnection.RepositoryUrl(repository) != connection.Repository)
            throw Refusal.Validation("repository", "The event belongs to a different GitLab repository.");
        if (number <= 0 || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(targetBranch)
            || state is not ("opened" or "merged" or "closed" or "locked")
            || !DateTimeOffset.TryParse(updatedAt?.Replace(" UTC", " +00:00", StringComparison.Ordinal), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at))
            throw Refusal.Validation("object_attributes", "Expected a merge request number, title, target branch, state and update time.");

        var project = await projects.FindByIdAsync(connection.ProjectId, token);
        if (project is null || project.Deleted) return;
        var numbers = new HashSet<int>();
        foreach (Match match in References().Matches($"{sourceBranch}\n{title}\n{description}"))
        {
            if (IssueKey.TryParse(match.Value, out var key, out var n) && key == project.Key)
                numbers.Add(n);
        }
        var update = new MergeRequestUpdate(number, title, targetBranch, state is "opened" or "locked" ? "open" : state, at);
        await store.RecordAsync(connection, update, numbers, token);
    }

    [GeneratedRegex(@"(?<![A-Za-z0-9])([A-Za-z][A-Za-z0-9]{1,9}-[1-9][0-9]{0,8})(?![A-Za-z0-9])")]
    private static partial Regex References();
}
