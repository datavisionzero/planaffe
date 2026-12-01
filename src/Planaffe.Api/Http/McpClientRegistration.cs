using System.Globalization;
using System.Text.Json;

namespace Planaffe.Api.Http;

public static class McpClientRegistration
{
    private const int MaximumBodyBytes = 16 * 1024;
    private static readonly string[] Methods = ["none", "client_secret_basic", "client_secret_post"];
    private static readonly string[] Grants = ["authorization_code", "refresh_token"];
    public const string MetadataPath = "/.well-known/oauth-authorization-server";

    public static IServiceCollection AddMcpClientRegistry(this IServiceCollection services) =>
        services.AddScoped<McpClientRegistry>();

    public static void MapMcpClientRegistration(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(MetadataPath, (McpOAuthSettings settings) => Results.Json(new
        {
            issuer = settings.Issuer,
            authorization_endpoint = settings.Issuer + "/oauth/authorize",
            token_endpoint = settings.Issuer + "/oauth/token",
            revocation_endpoint = settings.Issuer + "/oauth/revoke",
            registration_endpoint = settings.Issuer + "/oauth/register",
            response_types_supported = new[] { "code" },
            grant_types_supported = Grants,
            code_challenge_methods_supported = new[] { "S256" },
            scopes_supported = new[] { McpOAuth.Scope },
            token_endpoint_auth_methods_supported = Methods,
            revocation_endpoint_auth_methods_supported = Methods,
            authorization_response_iss_parameter_supported = true,
        })).AllowAnonymous().ExcludeFromDescription();
        endpoints.MapPost("/oauth/register", RegisterAsync).AllowAnonymous().ExcludeFromDescription();
    }

    private static async Task<IResult> RegisterAsync(HttpContext http, LoginThrottle throttle, McpClientRegistry clients)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!throttle.TryRegisterMcpClient(LoginThrottle.SourceOf(http.Connection.RemoteIpAddress), out var wait))
        {
            http.Response.Headers.RetryAfter = Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }
        if (!http.Request.HasJsonContentType()) return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        if (http.Request.ContentLength > MaximumBodyBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        var ct = http.RequestAborted;
        var body = new byte[MaximumBodyBytes + 1];
        var length = await http.Request.Body.ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false, ct);
        if (length > MaximumBodyBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        JsonElement metadata;
        try
        {
            using var document = JsonDocument.Parse(body.AsMemory(0, length), new JsonDocumentOptions { AllowDuplicateProperties = false });
            metadata = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Invalid("invalid_client_metadata", "Expected one JSON client metadata document.");
        }
        if (metadata.ValueKind != JsonValueKind.Object)
            return Invalid("invalid_client_metadata", "Expected an object.");
        var redirects = Strings(metadata, "redirect_uris");
        if (redirects is not { Length: > 0 and <= 16 } || !redirects.All(McpClientRegistry.IsValidRedirect))
            return Invalid("invalid_redirect_uri", "Register HTTPS callback URLs or HTTP loopback callbacks.");

        var name = metadata.TryGetProperty("client_name", out var clientName)
            ? Text(clientName) : "MCP client";
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128 || name.Any(char.IsControl))
            return Invalid("invalid_client_metadata", "client_name must be a short display name.");

        // RFC 7591 defaults token_endpoint_auth_method to client_secret_basic.
        var method = metadata.TryGetProperty("token_endpoint_auth_method", out var authenticationMethod)
            ? Text(authenticationMethod) : "client_secret_basic";
        if (method is null || !Methods.Contains(method, StringComparer.Ordinal))
            return Invalid("invalid_client_metadata", "Unsupported token_endpoint_auth_method.");

        // The registration response names the grants this issuer supports.
        // Some client metadata also offers an enterprise assertion grant.
        if (metadata.TryGetProperty("grant_types", out _)
            && (Strings(metadata, "grant_types") is not { } grants || !grants.Contains("authorization_code")))
            return Invalid("invalid_client_metadata", "The client must support the authorization code grant.");
        if (metadata.TryGetProperty("response_types", out _) && Strings(metadata, "response_types") is not ["code"])
            return Invalid("invalid_client_metadata", "Only the code response type is supported.");

        var (id, secret) = await clients.RegisterAsync(name, redirects, method, ct);
        var response = new Dictionary<string, object>
        {
            ["client_id"] = id,
            ["client_name"] = name,
            ["redirect_uris"] = redirects,
            ["token_endpoint_auth_method"] = method,
            ["grant_types"] = Grants,
            ["response_types"] = new[] { "code" },
            ["scope"] = McpOAuth.Scope,
        };
        if (secret is not null)
        {
            response.Add("client_secret", secret);
            response.Add("client_secret_expires_at", 0);
        }
        return Results.Json(response, statusCode: StatusCodes.Status201Created);
    }

    private static string? Text(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string[]? Strings(JsonElement metadata, string key)
    {
        if (!metadata.TryGetProperty(key, out var values) || values.ValueKind != JsonValueKind.Array) return null;
        var items = new List<string>();
        foreach (var element in values.EnumerateArray())
        {
            if (Text(element) is not { } value) return null;
            items.Add(value);
        }
        return items.ToArray();
    }

    private static IResult Invalid(string error, string description) =>
        Results.Json(new { error, error_description = description }, statusCode: StatusCodes.Status400BadRequest);
}
