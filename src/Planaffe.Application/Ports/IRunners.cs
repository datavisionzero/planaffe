namespace Planaffe.Application.Ports;

public sealed record RunnerSignal(Guid Session, string Name, string Driver, string Signal);
public sealed record RunnerRunReport(Guid Session, string? Issue, string Outcome, long? Tokens);
public sealed record RunnerSummary(Guid Id, string Name, string Agent, string Driver, DateTimeOffset LastSeen,
    bool Online, bool Busy, string? Issue);
public sealed record RunnerRunSummary(Guid Id, Guid RunnerId, string Issue, string Title, string Driver,
    DateTimeOffset Started, DateTimeOffset? Finished, string Outcome, long? Tokens);
public sealed record RunnerOverview(IReadOnlyList<RunnerSummary> Runners, IReadOnlyList<RunnerRunSummary> Runs, int Ready);

public interface IRunners
{
    Task<bool> SignalAsync(Guid agent, Guid id, RunnerSignal signal, CancellationToken ct);
    Task<bool> ReportAsync(Guid agent, Guid id, Guid run, RunnerRunReport report, CancellationToken ct);
    Task<RunnerOverview> OverviewAsync(Guid owner, CancellationToken ct);
}
