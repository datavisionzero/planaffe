using Planaffe.Application.Acts;

namespace Planaffe.Api.Http;

public static class CycleEndpoints
{
    public static void MapCycles(this IEndpointRouteBuilder endpoints)
    {
        var door = endpoints.MapGroup("/projects/{key}/cycles").RequireAuthorization();
        door.MapGet("", (string key, CycleActs acts, CancellationToken ct) => acts.ListAsync(key, ct)).WithName("ListCycles");
        door.MapGet("/{id:guid}", (string key, Guid id, CycleActs acts, CancellationToken ct) => acts.ReadAsync(key, id, ct)).WithName("ReadCycle");
        door.MapPost("", async (string key, CreateCycleRequest body, CycleActs acts, CancellationToken ct) =>
        {
            var cycle = await acts.CreateAsync(key, body, ct);
            return TypedResults.Created($"/projects/{key}/cycles/{cycle.Id}", cycle);
        }).WithName("CreateCycle");
        door.MapPost("/assign", async (string key, AssignCycleRequest body, CycleActs acts, CancellationToken ct) =>
        {
            await acts.AssignAsync(key, body, ct);
            return TypedResults.NoContent();
        }).WithName("AssignCycle");
        door.MapPost("/{id:guid}/start", async (string key, Guid id, CycleActs acts, CancellationToken ct) =>
        {
            await acts.StartAsync(key, id, ct);
            return TypedResults.NoContent();
        }).WithName("StartCycle");
        door.MapPost("/{id:guid}/finish", async (string key, Guid id, FinishCycleRequest body, CycleActs acts, CancellationToken ct) =>
        {
            await acts.FinishAsync(key, id, body, ct);
            return TypedResults.NoContent();
        }).WithName("FinishCycle");
    }
}
