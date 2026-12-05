using Planaffe.Application.Acts;

namespace Planaffe.Api.Http;

public sealed record SaveWorkspaceRequest(string? Name, string? Description);

public static class WorkspaceEndpoints
{
    public static void MapWorkspaces(this IEndpointRouteBuilder endpoints)
    {
        MapCollection(endpoints, "/workspaces", "Workspace");
        MapCollection(endpoints, "/project-groups", "ProjectGroup");
    }

    private static void MapCollection(IEndpointRouteBuilder endpoints, string path, string name)
    {
        var door = endpoints.MapGroup(path).RequireAuthorization().WithTags("Workspaces");
        door.MapGet("", (WorkspaceActs acts, CancellationToken ct) => acts.ListAsync(ct))
            .WithName($"List{name}s").WithSummary("List visible workspaces.");
        door.MapPost("", async (SaveWorkspaceRequest body, WorkspaceActs acts, CancellationToken ct) =>
        {
            var workspace = await acts.SaveAsync(null, body.Name, body.Description, ct);
            return Results.Created($"{path}/{workspace.Id}", workspace);
        }).WithName($"Create{name}").Produces<WorkspaceShape>(StatusCodes.Status201Created);
        door.MapPut("/{id:guid}", (Guid id, SaveWorkspaceRequest body, WorkspaceActs acts, CancellationToken ct) =>
            acts.SaveAsync(id, body.Name, body.Description, ct)).WithName($"Change{name}");
        door.MapDelete("/{id:guid}", async (Guid id, WorkspaceActs acts, CancellationToken ct) =>
        {
            await acts.DeleteAsync(id, ct);
            return Results.NoContent();
        }).WithName($"Delete{name}").Produces(StatusCodes.Status204NoContent);
    }
}
