using Planaffe.Domain.Issues;

namespace Planaffe.Domain.Projects;

public sealed class Cycle
{
    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = null!;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public Guid? StartedBy { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public Guid? FinishedBy { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    public static Cycle Plan(Guid project, string? name, DateOnly start, DateOnly end)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
            throw Refusal.Validation("name", "Enter a cycle name of at most 200 characters.");
        if (start == default || end < start)
            throw Refusal.Validation("end_date", "The end date must be on or after the start date.");
        return new Cycle { Id = Guid.CreateVersion7(), ProjectId = project, Name = name.Trim(), StartDate = start, EndDate = end };
    }

    public void Start(Guid by, DateTimeOffset now)
    {
        if (StartedAt.HasValue)
            throw new Refusal(RefusalCode.Transition, "Only a planned cycle can start.");
        StartedBy = by;
        StartedAt = now;
    }

    public void Finish(Guid by, DateTimeOffset now)
    {
        if (!StartedAt.HasValue || FinishedAt.HasValue)
            throw new Refusal(RefusalCode.Transition, "Only an active cycle can finish.");
        FinishedBy = by;
        FinishedAt = now;
    }
}

public sealed record CycleAssignment(Guid IssueId, Guid CycleId);

/// <summary>Retained even when the live issue is later purged.</summary>
public sealed record CycleSnapshot(Guid Id, Guid CycleId, Guid? IssueId, IssueStatus Status);
