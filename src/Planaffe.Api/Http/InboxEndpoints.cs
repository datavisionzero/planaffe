using Planaffe.Application.Acts;

namespace Planaffe.Api.Http;

public static class InboxEndpoints
{
    public static void MapInbox(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/me/inbox").RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("", (string? project, Guid? workspace, string? cursor, int? limit, InboxActs acts, CancellationToken ct) =>
                acts.ListAsync(project, workspace, cursor, limit, ct))
            .WithName("ListInbox").WithSummary("Personal assignments and questions across accessible projects.")
            .ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapPut("/{id:guid}/read", async (Guid id, InboxActs acts, CancellationToken ct) =>
            {
                await acts.MarkReadAsync(id, ct);
                return Results.NoContent();
            })
            .WithName("ReadInboxEntry").WithSummary("Mark one entry in the caller's inbox as read.")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);
    }
}
