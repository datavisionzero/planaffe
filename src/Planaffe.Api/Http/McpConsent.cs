using Microsoft.AspNetCore.WebUtilities;
using Planaffe.Application.Acts;
using Planaffe.Application.Ports;
using Planaffe.Domain;

namespace Planaffe.Api.Http;

/// <summary>Browser authorization for the instance's MCP clients. Only a signed-in user can grant access.</summary>
public static class McpConsent
{
    private sealed record Authorization(string ClientId, string ClientName, string RedirectUri,
        string Challenge, string? State, string Issuer, string Resource)
    {
        public string Callback(string key, string value)
        {
            var parameters = new Dictionary<string, string?> { [key] = value, ["iss"] = Issuer, ["state"] = State };
            return QueryHelpers.AddQueryString(RedirectUri, parameters);
        }
    }

    public sealed record Decision(bool? Approve, Guid? AgentId);

    public static void MapMcpConsent(this IEndpointRouteBuilder endpoints)
    {
        var oauth = endpoints.MapGroup("/oauth").ExcludeFromDescription().AddEndpointFilter(ValidateAsync);
        oauth.MapGet("/authorize", (HttpRequest request) =>
            Results.LocalRedirect("/oauth/approve" + request.QueryString)).AllowAnonymous();
        oauth.MapGet("/consent", ShowAsync).RequireAuthorization();
        oauth.MapPost("/consent", DecideAsync).RequireAuthorization().ShownOnce();
    }

    private static async ValueTask<object?> ValidateAsync(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var http = invocation.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers["Referrer-Policy"] = "no-referrer";
        var query = http.Request.Query;
        var clientId = query["client_id"];
        var redirect = query["redirect_uri"];
        var registry = http.RequestServices.GetRequiredService<McpClientRegistry>();
        if (clientId.Count != 1 || redirect.Count != 1 || string.IsNullOrEmpty(clientId[0]) || string.IsNullOrEmpty(redirect[0])
            || await registry.FindForRedirectAsync(clientId[0]!, redirect[0]!, http.RequestAborted) is not { } clientName)
            return Error("invalid_request", "The client ID or callback address is invalid.");

        var settings = http.RequestServices.GetRequiredService<McpOAuthSettings>();
        var resource = settings.Resource.AbsoluteUri;
        var auth = new Authorization(clientId[0]!, clientName, redirect[0]!, query["code_challenge"].ToString(),
            query["state"].Count == 1 ? query["state"][0] : null, settings.Issuer, resource);

        IResult Refuse(string error, string description) => http.Request.Path == "/oauth/authorize"
            ? Results.Redirect(auth.Callback("error", error))
            : Error(error, description);

        if (query.Any(pair => pair.Value.Count != 1))
            return Refuse("invalid_request", "The authorization request repeats a parameter.");
        if (query["response_type"] != "code")
            return Refuse("unsupported_response_type", "Only the authorization code response type is supported.");
        if (query.ContainsKey("response_mode") && query["response_mode"] != "query")
            return Refuse("invalid_request", "Only query response mode is supported.");
        if (query.ContainsKey("scope") && query["scope"] != McpOAuth.Scope)
            return Refuse("invalid_scope", $"Request the {McpOAuth.Scope} scope.");
        if (query.ContainsKey("resource") && query["resource"] != resource)
            return Refuse("invalid_target", "The requested resource is not this MCP endpoint.");
        if (query["code_challenge_method"] != "S256" || auth.Challenge.Length != 43
            || !auth.Challenge.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return Refuse("invalid_request", "A SHA-256 PKCE challenge is required.");

        http.Features.Set(auth);
        return await next(invocation);
    }

    private static async Task<IResult> ShowAsync(HttpContext http, ICallerIdentity caller, ListAgents agents, CancellationToken ct)
    {
        if (caller.Caller.SessionId is null) return BrowserRequired();
        var auth = http.Features.Get<Authorization>()!;
        var owned = (await agents.ExecuteAsync(ct))
            .Where(a => a.Owner.Id == caller.Caller.Id && a.Token.RevokedAt is null)
            .Select(a => new { a.Id, a.Name });
        return Results.Ok(new { auth.ClientName, auth.RedirectUri, Agents = owned });
    }

    private static async Task<IResult> DecideAsync(Decision decision, HttpContext http, ICallerIdentity caller,
        CreateAgent create, ITokens tokens, IMcpGrants grants, ITransactions transactions, CancellationToken ct)
    {
        if (caller.Caller.SessionId is null) return BrowserRequired();
        var auth = http.Features.Get<Authorization>()!;
        if (decision.Approve is null) return Error("invalid_request", "Choose whether to allow this client.");
        if (decision.Approve == false) return Results.Ok(new { RedirectUri = auth.Callback("error", "access_denied") });

        // A newly created identity and the code naming it are committed together.
        // The grant store checks ownership and token status at issuance and redemption.
        var code = await transactions.RunAsync(async () =>
        {
            var tokenId = decision.AgentId is { } agentId
                ? (await tokens.FindActiveAgentTokenAsync(agentId, ct))?.Id
                : (await create.ExecuteAsync(null, ct)).Token.Id;
            var issued = tokenId is null ? null : await grants.IssueCodeAsync(caller.Caller.Id, tokenId.Value,
                auth.ClientId, auth.RedirectUri, auth.Resource, auth.Challenge, ct);
            return issued ?? throw Refusal.Validation("agent_id", "Choose an active agent you own.");
        }, ct);

        return Results.Ok(new { RedirectUri = auth.Callback("code", code) });
    }

    private static IResult Error(string error, string detail) =>
        Results.BadRequest(new { error, error_description = detail });

    private static IResult BrowserRequired() =>
        Problems.Result(RefusalCode.Forbidden, "Sign in to planaffe in this browser to authorize a client.");
}
