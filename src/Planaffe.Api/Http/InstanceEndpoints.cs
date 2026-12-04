using Planaffe.Api.Hosting;
using Planaffe.Application.Acts;
using Planaffe.Application.Ports;

namespace Planaffe.Api.Http;

/// <summary>What <c>GET /version</c> answers.</summary>
public sealed record VersionResponse(string Version);

public sealed record InstanceTitleDetails(string? Title);

/// <summary>Public instance information and the authenticated caller.</summary>
public static class InstanceEndpoints
{
    public static IEndpointRouteBuilder MapInstance(this IEndpointRouteBuilder endpoints)
    {
        // No authentication, by design: the CLI asks this before it knows
        // whether its token is any good, to report skew as skew and not as a
        // refusal.
        endpoints.MapGet("/version", () => new VersionResponse(InstanceVersion.Value))
            .AllowAnonymous()
            .WithName("ReadVersion")
            .WithSummary("The version of this instance.");

        endpoints.MapGet("/instance/title", async (IInstanceTitle store, CancellationToken cancellationToken) =>
                new InstanceTitleDetails(await store.ReadAsync(cancellationToken)))
            .AllowAnonymous()
            .WithName("ReadInstanceTitle")
            .WithSummary("The title shown on the sign-in screen.");

        endpoints.MapPut("/instance/title", async (InstanceTitleDetails body, SetInstanceTitle set, CancellationToken cancellationToken) =>
            {
                await set.ExecuteAsync(body.Title, cancellationToken);
                return Results.NoContent();
            })
            .RequireAuthorization()
            .WithName("SetInstanceTitle")
            .WithSummary("Set or clear the sign-in title. Administrators only.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        endpoints.MapGet("/me", (ReadMe readMe, CancellationToken cancellationToken) =>
                readMe.ExecuteAsync(cancellationToken))
            .RequireAuthorization()
            .WithName("ReadMe")
            .WithSummary("The caller: identity, role, owner, the token it came in under, and the instance's deletion grace.")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return endpoints;
    }
}
