namespace Planaffe.Infrastructure.Persistence;

/// <summary>The authorization code and the family of tokens issued in exchange.</summary>
internal sealed class McpGrant
{
    public required byte[] CodeHash { get; init; }
    public required Guid AgentTokenId { get; init; }
    public required string ClientId { get; init; }
    public required string RedirectUri { get; init; }
    public required string Resource { get; init; }
    public required string Challenge { get; init; }

    // Before exchange the code expires after five minutes. Exchange sets the
    // absolute lifetime of the resulting token family. Refresh cannot extend it.
    public DateTimeOffset ExpiresAt { get; set; }
    public byte[]? AccessHash { get; set; }
    public DateTimeOffset? AccessExpiresAt { get; set; }
    public byte[]? RefreshHash { get; set; }
}

/// <summary>Retain each issued refresh-token hash until its grant expires to detect reuse.</summary>
internal sealed class McpRefreshToken
{
    public required byte[] Hash { get; init; }
    public required byte[] Grant { get; init; }
}
