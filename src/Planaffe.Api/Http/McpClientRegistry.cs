using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Planaffe.Application.Ports;

namespace Planaffe.Api.Http;

/// <summary>Registered OAuth clients and their permitted callbacks on this instance.</summary>
public sealed class McpClientRegistry(IMcpClients clients)
{
    // Public client metadata published by Anthropic. These two pre-registered IDs
    // are exact names. A URL supplied by an unknown client is never fetched.
    private const string ClaudeDesktop = "https://claude.ai/oauth/mcp-oauth-client-metadata";
    private const string ClaudeCode = "https://claude.ai/oauth/claude-code-client-metadata";

    private async Task<RegisteredMcpClient?> FindAsync(string id, CancellationToken ct) => id switch
    {
        ClaudeDesktop => new(Guid.Empty, "Claude", ["https://claude.ai/api/mcp/auth_callback"], "none", null),
        ClaudeCode => new(Guid.Empty, "Claude Code", ["http://localhost/callback", "http://127.0.0.1/callback"], "none", null),
        _ when Guid.TryParseExact(id, "D", out var guid) && guid.ToString("D") == id => await clients.FindAsync(guid, ct),
        _ => null,
    };

    public async Task<string?> FindForRedirectAsync(string clientId, string redirectUri, CancellationToken ct)
    {
        if (!IsValidRedirect(redirectUri)) return null;
        var client = await FindAsync(clientId, ct);
        if (client is null) return null;
        var loopback = WithoutLoopbackPort(redirectUri);
        return client.RedirectUris.Any(registered =>
            registered == redirectUri || loopback is not null && WithoutLoopbackPort(registered) == loopback)
            ? client.Name : null;
    }

    public async Task<bool> AuthenticateAsync(string clientId, string method, string? clientSecret, CancellationToken ct)
    {
        var client = await FindAsync(clientId, ct);
        if (client?.AuthenticationMethod != method) return false;
        if (method == "none") return clientSecret is null;
        return clientSecret is { Length: > 0 and <= 256 } && client.SecretHash is { } stored
            && CryptographicOperations.FixedTimeEquals(stored, Hash(clientSecret));
    }

    internal async Task<(string ClientId, string? Secret)> RegisterAsync(
        string name, string[] redirects, string method, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var secret = method == "none" ? null : WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await clients.AddAsync(new(id, name, redirects, method, secret is null ? null : Hash(secret)), ct);
        return (id.ToString("D"), secret);
    }

    private static byte[] Hash(string secret) => SHA256.HashData(Encoding.UTF8.GetBytes(secret));

    internal static bool IsValidRedirect(string redirect)
    {
        if (redirect.Length is 0 or > 2048 || redirect.Any(c => c < 0x21 || c > 0x7e || c is '#' or '\\' or '*'))
            return false;
        if (!Uri.TryCreate(redirect, UriKind.Absolute, out var uri) || !uri.IsWellFormedOriginalString()
            || uri.UserInfo.Length != 0 || uri.Host.Length == 0) return false;
        // An empty userinfo such as https://@host/ is also an authority with credentials.
        var authorityStart = redirect.IndexOf("://", StringComparison.Ordinal) + 3;
        var end = redirect.IndexOfAny(['/', '?'], authorityStart);
        if (redirect[authorityStart..(end < 0 ? redirect.Length : end)].Contains('@')) return false;
        return uri.Scheme == "https" || WithoutLoopbackPort(redirect) is not null;
    }

    // RFC 8252 allows a new ephemeral port on a loopback callback. Drop only
    // that port from the original string so path, case, query and escaping
    // still require an exact match.
    private static string? WithoutLoopbackPort(string redirect)
    {
        const string prefix = "http://";
        if (!redirect.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var end = redirect.IndexOfAny(['/', '?'], prefix.Length);
        if (end < 0) end = redirect.Length;
        var authority = redirect[prefix.Length..end];
        foreach (var host in new[] { "127.0.0.1", "[::1]", "localhost" })
        {
            if (authority == host || authority.StartsWith(host + ":", StringComparison.Ordinal)
                && ushort.TryParse(authority.AsSpan(host.Length + 1), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
                return prefix + host + redirect[end..];
        }
        return null;
    }
}
