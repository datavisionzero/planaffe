namespace Planaffe.Domain.Projects;

/// <summary>A repository authorized to report merge requests to one project.</summary>
public sealed class GitLabConnection
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid ProjectId { get; init; }
    public required string Repository { get; init; }
    public required byte[] SecretHash { get; init; }
    public required Guid ConfiguredBy { get; init; }

    public static string RepositoryUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.Host.Length == 0
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0
            || uri.AbsolutePath.Trim('/').Split('/').Length < 2 || uri.AbsoluteUri.Length > 1024)
            throw Refusal.Validation("repository", "Enter the GitLab project web URL, including its namespace.");
        return uri.AbsoluteUri.TrimEnd('/');
    }
}
