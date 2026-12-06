using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Planaffe.Application.Acts;
using Planaffe.Domain;

namespace Planaffe.Api.Http;

public static class GitLabEndpoints
{
    public static void MapGitLab(this IEndpointRouteBuilder endpoints)
    {
        var connections = endpoints.MapGroup("/projects/{key}/gitlab").RequireAuthorization();
        connections.MapGet("", (string key, GitLabConnections act, CancellationToken ct) => act.ListAsync(key, ct))
            .WithName("ListGitLabConnections")
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound);
        connections.MapPost("", async (string key, ConnectGitLabRequest request, HttpResponse response, GitLabConnections act, CancellationToken ct) =>
            {
                response.Headers.CacheControl = "no-store";
                return await act.ConnectAsync(key, request.Repository, ct);
            })
            .WithName("ConnectGitLab").ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound).ShownOnce();
        connections.MapDelete("/{id:guid}", async (string key, Guid id, GitLabConnections act, CancellationToken ct) =>
            {
                await act.RemoveAsync(key, id, ct);
                return Results.NoContent();
            }).WithName("DisconnectGitLab").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/hooks/gitlab/{id:guid}", ReceiveAsync).AllowAnonymous()
            .WithName("ReceiveGitLabWebhook").WithSummary("Receive a GitLab merge request event for a connected repository.")
            .WithMetadata(new RequestSizeLimitAttribute(2 * 1024 * 1024))
            .Accepts<JsonElement>("application/json").Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status400BadRequest);
    }

    private static async Task<IResult> ReceiveAsync(Guid id, HttpRequest http, [FromHeader(Name = "X-Gitlab-Token")] string? secret,
        ReceiveGitLab act, CancellationToken ct)
    {
        var connection = await act.AuthenticateAsync(id, secret, ct);
        if (http.Headers["X-Gitlab-Event"] != "Merge Request Hook") return Results.NoContent();
        var body = await PatchBody.ReadObjectAsync(http, "A GitLab webhook", ct);
        if (Text(body, "object_kind") != "merge_request" || !body.TryGetProperty("object_attributes", out var mr)
            || mr.ValueKind != JsonValueKind.Object || !mr.TryGetProperty("iid", out var iid)
            || iid.ValueKind != JsonValueKind.Number || !iid.TryGetInt64(out var number))
            throw Refusal.Validation("object_attributes", "Expected a GitLab merge request event.");
        var repository = mr.TryGetProperty("target", out var target) ? Text(target, "web_url") : null;
        if (repository is null && body.TryGetProperty("project", out var project)) repository = Text(project, "web_url");
        await act.RecordAsync(connection, repository, number, Text(mr, "title"), Text(mr, "source_branch"), Text(mr, "target_branch"),
            Text(mr, "description"), Text(mr, "state"), Text(mr, "actioned_at") ?? Text(mr, "updated_at"), ct);
        return Results.NoContent();
    }

    private static string? Text(JsonElement element, string field) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;
}
