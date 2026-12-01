using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Planaffe.Application.Ports;
using Planaffe.Domain.Identities;

namespace Planaffe.Infrastructure.Persistence;

public sealed class McpGrants(PlanaffeDbContext db, TimeProvider clock) : IMcpGrants
{
    private const string CodePrefix = "mcp_ac_";
    private const string AccessPrefix = "mcp_at_";
    private const string RefreshPrefix = "mcp_rt_";
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan FamilyLifetime = TimeSpan.FromDays(30);

    private DbSet<McpGrant> Grants => db.Set<McpGrant>();
    private DbSet<McpRefreshToken> RefreshTokens => db.Set<McpRefreshToken>();

    public async Task<string?> IssueCodeAsync(Guid ownerId, Guid agentTokenId, string clientId, string redirectUri,
        string resource, string challenge, CancellationToken ct)
    {
        if (challenge.Length != 43 || !challenge.All(IsBase64Url)
            || !await Agents().AnyAsync(row => row.Token.Id == agentTokenId && row.Agent.OwnerId == ownerId, ct))
            return null;

        var now = clock.GetUtcNow();
        await Grants.Where(g => g.ExpiresAt <= now).ExecuteDeleteAsync(ct);
        var code = NewSecret(CodePrefix);
        Grants.Add(new McpGrant
        {
            CodeHash = Hash(code),
            AgentTokenId = agentTokenId,
            ClientId = clientId,
            RedirectUri = redirectUri,
            Resource = resource,
            Challenge = challenge,
            ExpiresAt = now.AddMinutes(5),
        });
        await db.SaveChangesAsync(ct);
        return code;
    }

    public async Task<McpTokenPair?> ExchangeAsync(string code, string clientId, string? redirectUri,
        string resource, string verifier, CancellationToken ct)
    {
        if (!IsSecret(code, CodePrefix) || verifier.Length is < 43 or > 128
            || !verifier.All(c => IsBase64Url(c) || c is '.' or '~'))
            return null;

        var hash = Hash(code);
        var challenge = Base64Url.EncodeToString(Hash(verifier));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var grant = await LockAndReadAsync(hash, ct);
        if (grant is null || grant.ClientId != clientId || grant.Resource != resource
            || (redirectUri is not null && grant.RedirectUri != redirectUri) || grant.Challenge != challenge)
            return null;

        if (grant.AccessHash is not null)
        {
            // A second correct redemption invalidates the tokens issued for this code (RFC 6749 §4.1.2).
            await Grants.Where(g => g.CodeHash == hash).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            return null;
        }
        var now = clock.GetUtcNow();
        if (grant.ExpiresAt <= now || !await Agents().AnyAsync(row => row.Token.Id == grant.AgentTokenId, ct))
            return null;

        var pair = await WritePairAsync(hash, now, now + FamilyLifetime, ct);
        await tx.CommitAsync(ct);
        return pair;
    }

    public async Task<McpTokenPair?> RefreshAsync(string refreshToken, string clientId, string resource, CancellationToken ct)
    {
        if (!IsSecret(refreshToken, RefreshPrefix)) return null;
        var hash = Hash(refreshToken);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var family = await RefreshTokens.Where(r => r.Hash == hash).Select(r => r.Grant).SingleOrDefaultAsync(ct);
        if (family is null) return null;
        var grant = await LockAndReadAsync(family, ct);
        if (grant is null || grant.ClientId != clientId || grant.Resource != resource) return null;

        if (grant.RefreshHash is null || !CryptographicOperations.FixedTimeEquals(grant.RefreshHash, hash))
        {
            // A used refresh token still identifies the family. Revoke its currently usable pair (RFC 9700 §4.14).
            await Grants.Where(g => g.CodeHash == family).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            return null;
        }
        var now = clock.GetUtcNow();
        if (grant.ExpiresAt <= now || !await Agents().AnyAsync(row => row.Token.Id == grant.AgentTokenId, ct))
            return null;

        var pair = await WritePairAsync(family, now, grant.ExpiresAt, ct);
        await tx.CommitAsync(ct);
        return pair;
    }

    public async Task<Caller?> AuthenticateAsync(string accessToken, string resource, CancellationToken ct)
    {
        if (!IsSecret(accessToken, AccessPrefix)) return null;
        var hash = Hash(accessToken);
        var now = clock.GetUtcNow();
        var caller = await (from grant in Grants
                            where grant.AccessHash == hash && grant.AccessExpiresAt > now && grant.Resource == resource
                            join row in Agents() on grant.AgentTokenId equals row.Token.Id
                            select row).AsNoTracking().SingleOrDefaultAsync(ct);
        return caller is null ? null : Caller.Of(caller.Agent, caller.Token);
    }

    public async Task RevokeAsync(string token, string clientId, CancellationToken ct)
    {
        if (IsSecret(token, RefreshPrefix))
        {
            var hash = Hash(token);
            await Grants.Where(g => g.ClientId == clientId && RefreshTokens.Any(r => r.Hash == hash && r.Grant == g.CodeHash))
                .ExecuteDeleteAsync(ct);
        }
        else if (IsSecret(token, AccessPrefix))
        {
            var hash = Hash(token);
            await Grants.Where(g => g.AccessHash == hash && g.ClientId == clientId).ExecuteDeleteAsync(ct);
        }
    }

    private IQueryable<AgentToken> Agents() =>
        from token in db.Tokens
        where token.Kind == IdentityKind.Agent && token.RevokedAt == null
        join agent in db.Agents on token.IdentityId equals agent.Id
        join owner in db.Users on agent.OwnerId equals owner.Id
        where owner.State == UserState.Active
        select new AgentToken { Agent = agent, Token = token };

    private sealed class AgentToken
    {
        public required Agent Agent { get; init; }
        public required Token Token { get; init; }
    }

    private async Task<McpGrant?> LockAndReadAsync(byte[] hash, CancellationToken ct)
    {
        // A separate read after acquiring the lock observes a competing exchange's committed rotation.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT code_hash FROM mcp_grant WHERE code_hash = {hash} FOR UPDATE", ct);
        return await Grants.AsNoTracking().SingleOrDefaultAsync(g => g.CodeHash == hash, ct);
    }

    private async Task<McpTokenPair> WritePairAsync(byte[] family, DateTimeOffset now, DateTimeOffset expires, CancellationToken ct)
    {
        var access = NewSecret(AccessPrefix);
        var refresh = NewSecret(RefreshPrefix);
        var accessHash = Hash(access);
        var refreshHash = Hash(refresh);
        var accessExpiry = now + AccessLifetime < expires ? now + AccessLifetime : expires;

        await Grants.Where(g => g.CodeHash == family).ExecuteUpdateAsync(set => set
            .SetProperty(g => g.AccessHash, accessHash)
            .SetProperty(g => g.AccessExpiresAt, accessExpiry)
            .SetProperty(g => g.RefreshHash, refreshHash)
            .SetProperty(g => g.ExpiresAt, expires), ct);
        RefreshTokens.Add(new McpRefreshToken { Hash = refreshHash, Grant = family });
        await db.SaveChangesAsync(ct);
        return new(access, refresh, (int)(accessExpiry - now).TotalSeconds);
    }

    private static bool IsBase64Url(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
    private static bool IsSecret(string value, string prefix) =>
        value.Length == prefix.Length + 43 && value.StartsWith(prefix, StringComparison.Ordinal)
        && value.AsSpan(prefix.Length).IndexOfAnyExcept("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_") < 0;
    private static string NewSecret(string prefix) => prefix + Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    private static byte[] Hash(string value) => SHA256.HashData(Encoding.ASCII.GetBytes(value));
}
