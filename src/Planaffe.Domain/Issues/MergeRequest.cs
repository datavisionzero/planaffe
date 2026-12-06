namespace Planaffe.Domain.Issues;

/// <summary>A GitLab merge request linked to one issue, in the last state GitLab reported.</summary>
public sealed class MergeRequest
{
    public required Guid IssueId { get; init; }
    public required string Repository { get; init; }
    public required long Number { get; init; }
    public required string Title { get; set; }
    public required string TargetBranch { get; set; }
    public required string State { get; set; }
    public required DateTimeOffset UpdatedAt { get; set; }

    public string Url => $"{Repository}/-/merge_requests/{Number}";
}
