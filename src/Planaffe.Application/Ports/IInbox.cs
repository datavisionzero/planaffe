namespace Planaffe.Application.Ports;

public sealed record InboxItem(
    Guid Id, string Project, string ProjectName, int IssueNumber, string Title,
    Guid? QuestionId, string? Question, bool Answered, DateTimeOffset CreatedAt, bool Read);

public sealed record InboxRows(IReadOnlyList<InboxItem> Items, int Total);

public interface IInbox
{
    /// <summary>Queue delivery in the issue writer's transaction if the recipient has project access.</summary>
    Task DeliverAsync(Guid recipient, Guid project, Guid issue, Guid? question, DateTimeOffset at, CancellationToken ct);
    Task<InboxRows> ListAsync(Guid recipient, string? project, Guid? workspace, Guid? before, int count, CancellationToken ct);
    Task<bool> MarkReadAsync(Guid recipient, Guid entry, CancellationToken ct);
}
