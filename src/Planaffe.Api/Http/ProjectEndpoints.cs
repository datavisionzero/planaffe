using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Planaffe.Application.Acts;

namespace Planaffe.Api.Http;

/// <param name="Key">Upper case, a letter first, two to ten characters; never changed afterwards.</param>
public sealed record CreateProjectRequest(string? Key, string? Name, bool? TriageRequired, bool? ReviewRequired);

/// <summary>
/// Only what is present changes; the key is not among them.
/// <c>instructions</c> is the Markdown every agent is handed with every ticket,
/// and present as <c>null</c> — or blank — it takes the text away. This type is
/// the contract's; the act takes <see cref="ProjectChanges"/>, which tells
/// absent from null.
/// </summary>
public sealed record ChangeProjectRequest(string? Name = null, bool? TriageRequired = null, bool? ReviewRequired = null, string? Instructions = null, Guid? GroupId = null, Guid? WorkspaceId = null);

/// <summary>Projects (<c>docs/api.md</c>): read by anyone, changed by a user, deleted by an administrator.</summary>
public static class ProjectEndpoints
{
    public static IEndpointRouteBuilder MapProjects(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/admin/projects", (string? deleted, ListAdminProjects list, CancellationToken ct) =>
                list.ExecuteAsync(deleted, ct))
            .RequireAuthorization().WithName("ListAdminProjects")
            .WithSummary("Every project, optionally including deleted projects. Administrators only.")
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        // Outside the /projects group and outside the project-scope door: the
        // one read that answers across projects, and so the one with no key in
        // its path (ADR 0024). It scopes itself to what the caller may see.
        endpoints.MapGet("/standing", (ReadStanding read, CancellationToken cancellationToken) => read.ExecuteAsync(cancellationToken))
            .RequireAuthorization().WithName("ReadStanding")
            .WithSummary("How every project the caller sees is standing, worst first. Not paginated.")
            .Produces<OverviewShape>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        var door = endpoints.MapGroup("/projects")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        door.MapPost(string.Empty, async (CreateProjectRequest? request, CreateProject create, CancellationToken cancellationToken) =>
            {
                var project = await create.ExecuteAsync(
                    request?.Key, request?.Name, request?.TriageRequired ?? false, request?.ReviewRequired ?? false, cancellationToken);
                return Results.Created($"/projects/{project.Key}", project);
            })
            .WithName("CreateProject")
            .WithSummary("Create a project with its key and the `kind` label group. Users only.")
            .Produces<ProjectShape>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        door.MapGet(string.Empty, (ListProjects list, CancellationToken cancellationToken) => list.ExecuteAsync(cancellationToken))
            .WithName("ListProjects")
            .WithSummary("Every project the caller sees. Not paginated.");

        door.MapGet("/{key}", (string key, ReadProject read, CancellationToken cancellationToken) => read.ExecuteAsync(key, cancellationToken))
            .WithName("ReadProject")
            .WithSummary("One project by key.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        door.MapPatch("/{key}", async (string key, HttpRequest http, ChangeProject change, CancellationToken cancellationToken) =>
            {
                var body = await PatchBody.ReadObjectAsync(http, "A change", cancellationToken);
                return await change.ExecuteAsync(key, Changes(body), cancellationToken);
            })
            .WithName("ChangeProject")
            .WithSummary("Change the name, the switches or the instructions. Users only; the key is immutable.")
            .Accepts<ChangeProjectRequest>("application/json")
            .Produces<ProjectShape>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        door.MapDelete("/{key}", async (string key, DeleteProject delete, CancellationToken cancellationToken) =>
            {
                await delete.ExecuteAsync(key, cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeleteProject")
            .WithSummary("Soft-delete the project with everything in it. Administrators only.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        door.MapPost("/{key}/restore", (string key, RestoreProject restore, CancellationToken cancellationToken) =>
                restore.ExecuteAsync(key, cancellationToken))
            .WithName("RestoreProject")
            .WithSummary("Bring a deleted project back, with everything in it. Administrators only.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        door.MapGet("/{key}/users", (string key, ListProjectUsers list, CancellationToken cancellationToken) =>
                list.ExecuteAsync(key, cancellationToken))
            .WithName("ListProjectUsers")
            .WithSummary("Assigned users. Assigned users and administrators only.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        door.MapPut("/{key}/users/{id:guid}", async (string key, Guid id, GrantProjectAccess grant, CancellationToken cancellationToken) =>
            {
                await grant.ExecuteAsync(key, id, cancellationToken);
                return Results.NoContent();
            })
            .WithName("GrantProjectAccess")
            .WithSummary("Grant project access to a user. Administrators only.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        door.MapDelete("/{key}/users/{id:guid}", async (string key, Guid id, RevokeProjectAccess revoke, CancellationToken cancellationToken) =>
            {
                await revoke.ExecuteAsync(key, id, cancellationToken);
                return Results.NoContent();
            })
            .WithName("RevokeProjectAccess")
            .WithSummary("Remove a user's project access. Administrators only.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // The question at the centre of the product (VISION 10): the list, and the act.
        door.MapGet("/{key}/next", (string key, HttpRequest http, bool? ready, string? epic, string? repo, string? cycle, int? limit, string? cursor, Next next, CancellationToken cancellationToken) =>
                next.PreviewAsync(key, new NextRequest(ready, epic, [.. http.Query["label"].OfType<string>()], repo, limit, null, cycle), cancellationToken, cursor))
            .WithName("PreviewNext")
            .WithSummary("What the caller would be handed, in that order — the ready-for-agents list — and why the rest is not on it.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        door.MapPost("/{key}/next", (string key, NextRequest? request, Next next, CancellationToken cancellationToken) =>
                next.TakeAsync(key, request ?? new NextRequest(null, null, null, null, null, null), cancellationToken))
            .WithName("TakeNext")
            .WithSummary("Take the highest-ranked workable issue and claim it for the caller, in one transaction. 200 with `issue: null` when nothing is workable.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        door.MapGet("/{key}/needs-you", async (string key, string? cursor, int? limit, int? wait, HttpRequest request, HttpResponse response, NeedsYou needsYou, CancellationToken cancellationToken) =>
            {
                var answer = await needsYou.WaitAsync(key, cursor, limit, wait, request.Headers.IfNoneMatch, cancellationToken);
                response.Headers.ETag = answer.ETag;
                return answer.Page is null ? Results.StatusCode(StatusCodes.Status304NotModified) : Results.Ok(answer.Page);
            })
            .WithName("ListNeedsYou")
            .WithSummary("What only a human can resolve: questions, review, unready under triage, then stuck blocker chains.")
            .AddOpenApiOperationTransformer(NeedsYouValidator)
            .Produces<NeedsYouPage>()
            .Produces(StatusCodes.Status304NotModified)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return endpoints;
    }

    // Present, present-as-null and absent are three things in a PATCH, and only
    // the raw document tells them apart — the same reading `PATCH /issues/{key}`
    // does, for the same reason: `instructions` set to null takes the text
    // away, and leaving it out leaves it alone.
    private static ProjectChanges Changes(JsonElement body)
    {
        PatchBody.Object(body, "A change");

        return new ProjectChanges(
            PatchBody.Text(body, "name"),
            PatchBody.Flag(body, "triage_required"),
            PatchBody.Flag(body, "review_required"),
            PatchBody.Given(body, "instructions"),
            PatchBody.Text(body, "instructions"), PatchBody.Given(body, "workspace_id") || PatchBody.Given(body, "group_id"), WorkspaceId(body));
    }


    private static Guid? WorkspaceId(JsonElement body)
    {
        Guid? Read(string field)
        {
            if (!body.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null) return null;
            if (value.ValueKind == JsonValueKind.String && value.TryGetGuid(out var id)) return id;
            throw Planaffe.Domain.Refusal.Validation(field, "A workspace ID is a UUID or null.");
        }
        if (!PatchBody.Given(body, "workspace_id")) return Read("group_id");
        var workspace = Read("workspace_id");
        if (PatchBody.Given(body, "group_id") && workspace != Read("group_id"))
            throw Planaffe.Domain.Refusal.Validation("workspace_id", "The workspace_id and group_id values disagree.");
        return workspace;
    }
    private static Task NeedsYouValidator(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "If-None-Match",
            In = ParameterLocation.Header,
            Description = "The ETag of the last page; with wait, return when that page changes.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String },
        });

        foreach (var status in new[] { "200", "304" })
        {
            var response = (OpenApiResponse)operation.Responses![status];
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers["ETag"] = new OpenApiHeader
            {
                Description = "Validator for this needs-you page.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            };
        }

        return Task.CompletedTask;
    }
}
