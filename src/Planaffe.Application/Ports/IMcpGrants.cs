namespace Planaffe.Application.Ports;

/// <summary>A delegated MCP connection, bound to a client's consent and an agent's current token.</summary>
public interface IMcpGrants
{
    Task<string?> IssueCodeAsync(Guid ownerId, Guid agentTokenId, string clientId, string redirectUri,
        string resource, string challenge, CancellationToken ct);

    Task<McpTokenPair?> ExchangeAsync(string code, string clientId, string? redirectUri,
        string resource, string verifier, CancellationToken ct);

    Task<McpTokenPair?> RefreshAsync(string refreshToken, string clientId, string resource, CancellationToken ct);

    Task<Caller?> AuthenticateAsync(string accessToken, string resource, CancellationToken ct);

    Task RevokeAsync(string token, string clientId, CancellationToken ct);
}

public sealed record McpTokenPair(string AccessToken, string RefreshToken, int ExpiresIn);
