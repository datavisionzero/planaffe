using Planaffe.Application.Acts;
using Planaffe.Application.Ports;

namespace Planaffe.Api.Http;

public static class RunnerEndpoints
{
    public static void MapRunners(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/me/runners").RequireAuthorization()
            .ProducesProblem(401).ProducesProblem(403);
        group.MapGet("", (RunnerActs acts, CancellationToken ct) => acts.OverviewAsync(ct))
            .WithName("ReadRunnerOverview").WithSummary("Your runners, capacity and latest 100 visible runs.");
        group.MapPut("/{id:guid}", async (Guid id, RunnerSignal body, RunnerActs acts, CancellationToken ct) =>
            {
                await acts.SignalAsync(id, body, ct);
                return Results.NoContent();
            }).WithName("SignalRunner").Produces(204).ProducesProblem(400).ProducesProblem(422);
        group.MapPut("/{id:guid}/runs/{run:guid}", async (Guid id, Guid run, RunnerRunReport body, RunnerActs acts, CancellationToken ct) =>
            {
                await acts.ReportAsync(id, run, body, ct);
                return Results.NoContent();
            }).WithName("ReportRunnerRun").Produces(204).ProducesProblem(400).ProducesProblem(422);
    }
}
