namespace Planaffe.Domain.Issues;

/// <summary>A recipient's record of an assignment or question on an issue.</summary>
public sealed class InboxEntry
{
    public Guid Id { get; private init; }
    public Guid RecipientId { get; private init; }
    public Guid IssueId { get; private init; }
    public Guid? QuestionId { get; private init; }
    public DateTimeOffset CreatedAt { get; private init; }
    public bool Read { get; private set; }

    public static InboxEntry Deliver(Guid recipientId, Guid issueId, Guid? questionId, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(), RecipientId = recipientId, IssueId = issueId, QuestionId = questionId, CreatedAt = now };
}
