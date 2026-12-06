using Planaffe.Application.Ports;
using Planaffe.Domain;

namespace Planaffe.Application.Acts;

public sealed class RunnerActs(ICallerIdentity caller, IRunners runners)
{
    public Task<RunnerOverview> OverviewAsync(CancellationToken ct) =>
        runners.OverviewAsync(caller.Caller.RequireUser("see runner activity").Id, ct);

    private Guid Agent() => caller.Caller.IsAgent ? caller.Caller.Id :
        throw new Refusal(RefusalCode.Forbidden, "Only an agent can report runner activity.");

    public async Task SignalAsync(Guid id, RunnerSignal signal, CancellationToken ct)
    {
        var agent = Agent();
        if (id == Guid.Empty || signal.Session == Guid.Empty || signal.Signal is not ("connect" or "heartbeat" or "disconnect")
            || string.IsNullOrWhiteSpace(signal.Name) || signal.Name.Length > 64 || signal.Name.Any(char.IsControl)
            || signal.Driver is not ("codex" or "claude" or "antigravity" or "opencode" or "custom"))
            throw Refusal.Validation("runner", "Supply a name of up to 64 characters, a driver, a session and a valid signal.");
        if (!await runners.SignalAsync(agent, id, signal, ct))
            throw new Refusal(RefusalCode.Transition, "The runner belongs to another session or agent. Use a distinct runner name.");
    }

    public async Task ReportAsync(Guid id, Guid run, RunnerRunReport report, CancellationToken ct)
    {
        var agent = Agent();
        if (run == Guid.Empty || report.Session == Guid.Empty || report.Tokens is < 0
            || report.Outcome is not ("running" or "review" or "question" or "failed" or "interrupted")
            || (report.Outcome == "running" && (string.IsNullOrEmpty(report.Issue) || report.Issue.Length > 80 || report.Tokens != null)))
            throw Refusal.Validation("run", "Supply a session, issue on start, a valid outcome and non-negative reported tokens.");
        if (!await runners.ReportAsync(agent, id, run, report, ct))
            throw new Refusal(RefusalCode.Transition, "This runner session cannot report that run or claim.");
    }
}
