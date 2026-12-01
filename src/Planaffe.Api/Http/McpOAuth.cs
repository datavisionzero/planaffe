using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Planaffe.Application.Ports;
using Planaffe.Domain.Identities;

namespace Planaffe.Api.Http;

public static class McpOAuth
{
    public const string Policy = "Planaffe.Mcp";
    public const string HttpClientName = "Planaffe.Mcp.Introspection";
    public const string Scope = "planaffe:mcp";
    public const string MetadataPath = "/.well-known/oauth-protected-resource/mcp";
    internal const string Scheme = "McpOAuth";

    public static IServiceCollection AddMcpOAuth(this IServiceCollection services, McpOAuthSettings settings)
    {
        services.AddSingleton(settings);
        services.AddHttpClient(HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 64 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
        });

        new AuthenticationBuilder(services)
            .AddScheme<AuthenticationSchemeOptions, McpOAuthHandler>(Scheme, null);
        // Select the resource scheme before CSRF, project access and idempotency inspect the caller.
        services.Configure<AuthenticationSchemeOptions>(TokenAuthentication.Scheme, options =>
            options.ForwardDefaultSelector = context => context.GetEndpoint()?.Metadata
                .GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy == Policy) == true ? Scheme : null);
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy =>
            policy.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser());
        return services;
    }

    public static void MapMcpResourceMetadata(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(MetadataPath, (McpOAuthSettings settings) => Results.Json(new
        {
            resource = settings.Resource.AbsoluteUri,
            authorization_servers = new[] { settings.Issuer },
            scopes_supported = new[] { Scope },
            bearer_methods_supported = new[] { "header" },
        })).AllowAnonymous().ExcludeFromDescription();
    }
}

/// <summary>Authenticates a delegated MCP connection using its grant or the configured external issuer.</summary>
internal sealed class McpOAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    McpOAuthSettings settings, IHttpClientFactory clients, TimeProvider clock, ITokens tokens, IIdentities identities, IMcpGrants grants)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private int _status = StatusCodes.Status401Unauthorized;
    private string? _error;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Query.ContainsKey("access_token"))
        {
            return Refuse(StatusCodes.Status400BadRequest, "invalid_request");
        }
        if (Request.Headers.Authorization.Count == 0)
        {
            return AuthenticateResult.NoResult();
        }
        if (Request.Headers.Authorization.Count != 1
            || !AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(header.Parameter) || header.Parameter.Length > 16384
            || header.Parameter.Any(c => !char.IsAsciiLetterOrDigit(c) && "-._~+/=".IndexOf(c) < 0))
        {
            return Refuse(StatusCodes.Status401Unauthorized, "invalid_token");
        }

        string secret = header.Parameter;
        var ct = Context.RequestAborted;
        if (settings.External is not { } external)
        {
            var caller = await grants.AuthenticateAsync(secret, settings.Resource.AbsoluteUri, ct);
            return caller is null ? Refuse(StatusCodes.Status401Unauthorized, "invalid_token") : Admit(caller);
        }

        // The bootstrap token has no reserved prefix. Keep every local credential, including
        // a retired one, out of the external issuer's introspection request.
        if (secret.StartsWith("mcp_", StringComparison.Ordinal) || secret.StartsWith(TokenSecret.Prefix, StringComparison.Ordinal)
            || TokenSecret.IsAcceptable(secret) && await tokens.FindByHashAsync(TokenSecret.HashOf(secret), ct) is not null)
        {
            return Refuse(StatusCodes.Status401Unauthorized, "invalid_token");
        }

        Introspection? token;
        try
        {
            token = await InspectAsync(external, secret, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Refuse(StatusCodes.Status503ServiceUnavailable, "Introspection unavailable.");
        }

        long now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (token?.Active != true || token.Issuer != settings.Issuer
            || !string.Equals(token.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase)
            || !token.HasAudience(settings.Resource.AbsoluteUri)
            || token.Expires is null || token.Expires <= now || token.NotBefore > now
            || token.Subject is null || !external.Subjects.TryGetValue(token.Subject, out var tokenId))
        {
            return Refuse(StatusCodes.Status401Unauthorized, "invalid_token");
        }

        var local = await tokens.FindAsync(tokenId, ct);
        if (local is not { Kind: IdentityKind.Agent, Revoked: false }
            || await identities.FindAgentAsync(local.IdentityId, ct) is not { } agent
            || (await identities.FindUserAsync(agent.OwnerId, ct))?.State != UserState.Active)
        {
            return Refuse(StatusCodes.Status401Unauthorized, "invalid_token");
        }
        if (token.Scope?.Split(' ').Contains(McpOAuth.Scope, StringComparer.Ordinal) != true)
        {
            return Refuse(StatusCodes.Status403Forbidden, "insufficient_scope");
        }

        return Admit(Caller.Of(agent, local));
    }

    private AuthenticateResult Admit(Caller caller)
    {
        Context.Features.Set(caller);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, caller.Id.ToString())], Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    private async Task<Introspection?> InspectAsync(McpOAuthSettings.ExternalIssuer external, string secret, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, external.IntrospectionEndpoint);
        // client_secret_basic encodes each component before joining them (RFC 6749 §2.3.1).
        string credentials = WebUtility.UrlEncode(external.ClientId) + ":" + WebUtility.UrlEncode(external.ClientSecret);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes(credentials)));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["token"] = secret,
            ["token_type_hint"] = "access_token",
        });
        using var client = clients.CreateClient(McpOAuth.HttpClientName);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Introspection>(cancellationToken: ct);
    }

    private AuthenticateResult Refuse(int status, string error)
    {
        _status = status;
        _error = error;
        return AuthenticateResult.Fail(error);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = _status;
        Response.Headers.CacheControl = "no-store";
        if (_status != StatusCodes.Status503ServiceUnavailable)
        {
            string metadata = new Uri(settings.Resource, McpOAuth.MetadataPath).AbsoluteUri;
            string challenge = $"Bearer resource_metadata=\"{metadata}\", scope=\"{McpOAuth.Scope}\"";
            Response.Headers.WWWAuthenticate = _error is null ? challenge : $"{challenge}, error=\"{_error}\"";
        }
        return Task.CompletedTask;
    }

    private sealed record Introspection(
        bool Active,
        [property: JsonPropertyName("iss")] string? Issuer,
        [property: JsonPropertyName("sub")] string? Subject,
        [property: JsonPropertyName("aud")] JsonElement Audience,
        [property: JsonPropertyName("exp")] long? Expires,
        [property: JsonPropertyName("nbf")] long? NotBefore,
        string? Scope,
        [property: JsonPropertyName("token_type")] string? TokenType)
    {
        public bool HasAudience(string resource) => Audience.ValueKind switch
        {
            JsonValueKind.String => Audience.GetString() == resource,
            JsonValueKind.Array => Audience.EnumerateArray().Any(a => a.ValueKind == JsonValueKind.String && a.GetString() == resource),
            _ => false,
        };
    }
}
