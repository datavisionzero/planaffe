using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Planaffe.Application.Ports;

namespace Planaffe.Api.Http;

/// <summary>The token and revocation endpoints for the instance's authorization server.</summary>
public static class McpTokenEndpoints
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static void MapMcpTokenEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/oauth/token", (HttpContext http, McpClientRegistry clients, IMcpGrants grants,
            McpOAuthSettings settings) => HandleAsync(http, clients, grants, settings, revoke: false))
            .AllowAnonymous().ExcludeFromDescription();
        endpoints.MapPost("/oauth/revoke", (HttpContext http, McpClientRegistry clients, IMcpGrants grants,
            McpOAuthSettings settings) => HandleAsync(http, clients, grants, settings, revoke: true))
            .AllowAnonymous().ExcludeFromDescription();
    }

    private static async Task<IResult> HandleAsync(HttpContext http, McpClientRegistry clients, IMcpGrants grants,
        McpOAuthSettings settings, bool revoke)
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.Pragma = "no-cache";
        if (!string.Equals(http.Request.ContentType?.Split(';')[0].Trim(), "application/x-www-form-urlencoded",
                StringComparison.OrdinalIgnoreCase))
            return Error("invalid_request");

        IFormCollection form;
        try
        {
            form = await http.Request.ReadFormAsync(http.RequestAborted);
        }
        catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
        {
            return Error("invalid_request");
        }
        if (form.Any(field => field.Value.Count != 1)) return Error("invalid_request");
        var ct = http.RequestAborted;
        var client = Credentials(http.Request, form);
        if (client is null || !await clients.AuthenticateAsync(client.Value.Id, client.Value.Method, client.Value.Secret, ct))
        {
            if (http.Request.Headers.ContainsKey("Authorization")) http.Response.Headers.WWWAuthenticate = "Basic realm=\"planaffe\"";
            return Error("invalid_client", 401);
        }
        var id = client.Value.Id;
        if (revoke)
        {
            if (form["token"].ToString() is not { Length: > 0 } token) return Error("invalid_request");
            await grants.RevokeAsync(token, id, ct);
            return Results.Ok();
        }

        string resource = settings.Resource.AbsoluteUri;
        if (form.ContainsKey("resource") && form["resource"].ToString() != resource)
            return Error("invalid_target");
        if (form.ContainsKey("scope") && form["scope"].ToString() != McpOAuth.Scope)
            return Error("invalid_scope");

        McpTokenPair? pair;
        switch (form["grant_type"].ToString())
        {
            case "authorization_code":
                string? redirect = form.ContainsKey("redirect_uri") ? form["redirect_uri"].ToString() : null;
                if (form["code"].ToString() is not { Length: > 0 } code || redirect is { Length: 0 }
                    || form["code_verifier"].ToString() is not { Length: > 0 } verifier)
                    return Error("invalid_request");
                pair = await grants.ExchangeAsync(code, id, redirect, resource, verifier, ct);
                break;
            case "refresh_token":
                if (form["refresh_token"].ToString() is not { Length: > 0 } refresh)
                    return Error("invalid_request");
                pair = await grants.RefreshAsync(refresh, id, resource, ct);
                break;
            default:
                return Error(form.ContainsKey("grant_type") ? "unsupported_grant_type" : "invalid_request");
        }
        return pair is null ? Error("invalid_grant") : Results.Json(new
        {
            access_token = pair.AccessToken,
            token_type = "Bearer",
            expires_in = pair.ExpiresIn,
            refresh_token = pair.RefreshToken,
            scope = McpOAuth.Scope,
        });
    }

    private static (string Id, string Method, string? Secret)? Credentials(HttpRequest request, IFormCollection form)
    {
        if (request.Headers.TryGetValue("Authorization", out var headers))
        {
            if (headers.Count != 1 || form.ContainsKey("client_secret")
                || !AuthenticationHeaderValue.TryParse(headers[0], out var header)
                || !header.Scheme.Equals("Basic", StringComparison.OrdinalIgnoreCase) || header.Parameter is null)
                return null;
            try
            {
                var parts = Utf8.GetString(Convert.FromBase64String(header.Parameter)).Split(':', 2);
                if (parts.Length != 2) return null;
                string basicId = WebUtility.UrlDecode(parts[0]);
                if (form.ContainsKey("client_id") && form["client_id"].ToString() != basicId) return null;
                return (basicId, "client_secret_basic", WebUtility.UrlDecode(parts[1]));
            }
            catch (Exception ex) when (ex is FormatException or DecoderFallbackException)
            {
                return null;
            }
        }

        var id = form["client_id"].ToString();
        if (id.Length == 0) return null;
        return form.TryGetValue("client_secret", out var secret)
            ? (id, "client_secret_post", secret.ToString()) : (id, "none", null);
    }

    private static IResult Error(string error, int status = 400) => Results.Json(new { error }, statusCode: status);
}
