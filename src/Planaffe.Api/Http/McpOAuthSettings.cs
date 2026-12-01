using System.Text.Json;

namespace Planaffe.Api.Http;

/// <summary>Trusted addresses and local agent token bindings for the OAuth protected resource.</summary>
public sealed class McpOAuthSettings
{
    private const string Prefix = "PLANAFFE_MCP_";
    private static readonly string[] Variables = ["ISSUER", "INTROSPECTION_URL", "CLIENT_ID", "CLIENT_SECRET", "SUBJECTS"];

    public required Uri Resource { get; init; }
    public required string Issuer { get; init; }
    public ExternalIssuer? External { get; init; }

    public sealed record ExternalIssuer(Uri IntrospectionEndpoint, string ClientId, string ClientSecret,
        IReadOnlyDictionary<string, Guid> Subjects);

    public static McpOAuthSettings? FromConfiguration(IConfiguration configuration, Uri? publicUrl)
    {
        if (Variables.All(key => string.IsNullOrWhiteSpace(configuration[Prefix + key])))
        {
            publicUrl ??= SiteOrigin(configuration["PLANAFFE_SITE_ADDRESS"]);
            if (publicUrl is null || publicUrl.Scheme != "https") return null;
            if (publicUrl.UserInfo.Length != 0)
                throw new ArgumentException("PLANAFFE_PUBLIC_URL must be an HTTPS origin without user information.");
            return new McpOAuthSettings
            {
                Resource = new Uri(publicUrl, "/mcp"),
                Issuer = publicUrl.GetLeftPart(UriPartial.Authority),
            };
        }
        foreach (var key in Variables)
        {
            if (string.IsNullOrWhiteSpace(configuration[Prefix + key]))
            {
                throw new ArgumentException($"{Prefix}{key} is required when MCP is configured.");
            }
        }
        if (publicUrl is null || publicUrl.Scheme != "https" || publicUrl.UserInfo.Length != 0)
        {
            throw new ArgumentException("PLANAFFE_PUBLIC_URL must be an HTTPS origin for MCP.");
        }

        string issuer = configuration[Prefix + "ISSUER"]!;
        HttpsAddress(issuer, "ISSUER");
        return new McpOAuthSettings
        {
            Resource = new Uri(publicUrl, "/mcp"),
            Issuer = issuer, // RFC 8414 issuer comparisons use the exact configured string.
            External = new ExternalIssuer(HttpsAddress(configuration[Prefix + "INTROSPECTION_URL"]!, "INTROSPECTION_URL"),
                configuration[Prefix + "CLIENT_ID"]!, configuration[Prefix + "CLIENT_SECRET"]!,
                ReadSubjects(configuration[Prefix + "SUBJECTS"]!)),
        };
    }

    // Compose already knows the public domain that Caddy obtains a certificate for.
    // The host header on an incoming request never selects an OAuth issuer.
    private static Uri? SiteOrigin(string? site) =>
        !string.IsNullOrEmpty(site) && Uri.CheckHostName(site) == UriHostNameType.Dns
            ? new Uri($"https://{site}") : null;

    private static Uri HttpsAddress(string value, string variable)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var address) || address.Scheme != "https"
            || address.UserInfo.Length != 0 || address.Fragment.Length != 0 || address.Query.Length != 0)
        {
            throw new ArgumentException($"{Prefix}{variable} must be an HTTPS URL without user information, query or fragment.");
        }
        return address;
    }

    private static IReadOnlyDictionary<string, Guid> ReadSubjects(string value)
    {
        const string message = "PLANAFFE_MCP_SUBJECTS must be a JSON object mapping unique OAuth subjects to agent token IDs.";
        var bindings = new Dictionary<string, Guid>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException(message);
            }
            foreach (var entry in document.RootElement.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(entry.Name) || entry.Value.ValueKind != JsonValueKind.String
                    || !entry.Value.TryGetGuid(out var id) || id == Guid.Empty || !bindings.TryAdd(entry.Name, id))
                {
                    throw new ArgumentException(message);
                }
            }
        }
        catch (JsonException)
        {
            throw new ArgumentException(message);
        }
        return bindings;
    }
}
