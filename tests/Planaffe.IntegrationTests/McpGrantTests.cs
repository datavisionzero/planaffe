using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Planaffe.Domain.Identities;
using Planaffe.Infrastructure.Persistence;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class McpGrantTests(PostgresFixture postgres)
{
    private const string Resource = "https://plan.example.test/mcp";
    private const string Client = "test-client";
    private const string Callback = "https://client.example.test/callback";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Parallel_redemption_of_one_code_revokes_the_only_issued_token_family()
    {
        await using var db = await Migrated.SeededAsync(postgres);
        var token = Token.Issue(db.Agent, TokenSecret.Generate(), Migrated.Now);
        db.Context.Add(token);
        await db.Context.SaveChangesAsync(Ct);

        var store = new McpGrants(db.Context, TimeProvider.System);
        var verifier = DeviceCode.Issue();
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        Assert.Null(await store.IssueCodeAsync(Guid.NewGuid(), token.Id, Client, Callback, Resource, challenge, Ct));
        var code = Assert.IsType<string>(await store.IssueCodeAsync(db.User.Id, token.Id, Client, Callback, Resource, challenge, Ct));

        Assert.Null(await store.ExchangeAsync(code, "other-client", Callback, Resource, verifier, Ct));
        Assert.Null(await store.ExchangeAsync(code, Client, Callback + "/other", Resource, verifier, Ct));
        Assert.Null(await store.ExchangeAsync(code, Client, Callback, Resource + "/other", verifier, Ct));
        Assert.Null(await store.ExchangeAsync(code, Client, Callback, Resource, DeviceCode.Issue(), Ct));

        await using var concurrent = db.Reader();
        var other = new McpGrants(concurrent, TimeProvider.System);
        var pairs = await Task.WhenAll(store.ExchangeAsync(code, Client, Callback, Resource, verifier, Ct),
            other.ExchangeAsync(code, Client, Callback, Resource, verifier, Ct));
        var issued = Assert.Single(pairs, result => result is not null)!;
        Assert.Null(await store.AuthenticateAsync(issued.AccessToken, Resource, Ct));
        Assert.Null(await store.RefreshAsync(issued.RefreshToken, Client, Resource, Ct));
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_the_family_while_agent_rotation_blocks_another_grant()
    {
        await using var db = await Migrated.SeededAsync(postgres);
        var token = Token.Issue(db.Agent, TokenSecret.Generate(), Migrated.Now);
        db.Context.Add(token);
        await db.Context.SaveChangesAsync(Ct);
        var clock = new Clock();
        var store = new McpGrants(db.Context, clock);
        var verifier = DeviceCode.Issue();
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        var expired = await store.IssueCodeAsync(db.User.Id, token.Id, Client, Callback, Resource, challenge, Ct);
        clock.Now += TimeSpan.FromMinutes(5);
        Assert.Null(await store.ExchangeAsync(expired!, Client, Callback, Resource, verifier, Ct));

        var code = await store.IssueCodeAsync(db.User.Id, token.Id, Client, Callback, Resource, challenge, Ct);
        var first = await store.ExchangeAsync(code!, Client, null, Resource, verifier, Ct);
        Assert.NotNull(first);
        Assert.Null(await store.AuthenticateAsync(first.AccessToken, Resource + "/other", Ct));
        Assert.Equal(db.Agent.Id, (await store.AuthenticateAsync(first.AccessToken, Resource, Ct))!.Id);
        clock.Now += TimeSpan.FromHours(1);
        Assert.Null(await store.AuthenticateAsync(first.AccessToken, Resource, Ct));

        Assert.Null(await store.RefreshAsync(first.RefreshToken, "other-client", Resource, Ct));
        var second = await store.RefreshAsync(first.RefreshToken, Client, Resource, Ct);
        Assert.NotNull(second);
        Assert.NotNull(await store.AuthenticateAsync(second.AccessToken, Resource, Ct));
        Assert.Null(await store.RefreshAsync(first.RefreshToken, Client, Resource, Ct));
        Assert.Null(await store.AuthenticateAsync(second.AccessToken, Resource, Ct));

        var next = await store.IssueCodeAsync(db.User.Id, token.Id, Client, Callback, Resource, challenge, Ct);
        var connection = await store.ExchangeAsync(next!, Client, Callback, Resource, verifier, Ct);
        Assert.NotNull(connection);
        token.Revoke(clock.Now);
        await db.Context.SaveChangesAsync(Ct);
        Assert.Null(await store.AuthenticateAsync(connection.AccessToken, Resource, Ct));
        Assert.Null(await store.RefreshAsync(connection.RefreshToken, Client, Resource, Ct));
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Migrated.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
