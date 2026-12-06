using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planaffe.Application.Ports;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class RunnerEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Runner_presence_and_work_are_scoped_to_the_owner_session_and_live_claim()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var instance = await AnInstance.BootstrappedAsync(postgres);
        using var owner = instance.ClientWith(AnInstance.BootstrapToken);
        using var other = instance.ClientWith(await instance.AddActiveUserAsync("reader"));
        var credentials = await owner.PostAsJsonAsync("/agents", new { name = "worker" }, ct);
        var secret = (await credentials.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("token").GetProperty("secret").GetString();
        using var agent = instance.ClientWith(secret);
        var id = Guid.NewGuid();
        var session = Guid.NewGuid();
        var runner = $"/me/runners/{id}";
        var run = $"{runner}/runs/{Guid.NewGuid()}";
        async Task<RunnerOverview> Overview(HttpClient client) => (await client.GetFromJsonAsync<RunnerOverview>(
            "/me/runners", new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }, ct))!;
        var connect = new { session, name = "build-01", driver = "codex", signal = "connect" };
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsJsonAsync(runner, connect, ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/me/runners", ct)).StatusCode);
        (await agent.PutAsJsonAsync(runner, connect, ct)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await agent.PutAsJsonAsync(runner, connect with { session = Guid.NewGuid() }, ct)).StatusCode);
        (await owner.PostAsJsonAsync("/projects", new { key = "ONE", name = "One" }, ct)).EnsureSuccessStatusCode();
        (await owner.PostAsJsonAsync("/issues", new { project = "ONE", issues = new[] { new { title = "Build" } } }, ct)).EnsureSuccessStatusCode();
        var start = new { session, issue = "ONE-1", outcome = "running" };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await agent.PutAsJsonAsync(run, start, ct)).StatusCode);
        (await agent.PostAsJsonAsync("/issues/ONE-1/claim", new { }, ct)).EnsureSuccessStatusCode();
        (await agent.PutAsJsonAsync(run, start, ct)).EnsureSuccessStatusCode();
        var overview = await Overview(owner);
        Assert.True(Assert.Single(overview.Runners).Busy);
        Assert.Equal("ONE-1", Assert.Single(overview.Runners).Issue);
        Assert.True(Assert.Single(overview.Runners).Online);
        Assert.Empty((await Overview(other)).Runners);
        await using var db = Migrated.ContextFor(instance.ConnectionString);
        await db.Database.ExecuteSqlInterpolatedAsync($"""update runner set "Seen" = now() - interval '1 minute' where "Id" = {id}""", ct);
        overview = await Overview(owner);
        Assert.False(Assert.Single(overview.Runners).Online);
        Assert.Equal("signal lost", Assert.Single(overview.Runs).Outcome);
        (await agent.PutAsJsonAsync(runner, connect with { signal = "heartbeat" }, ct)).EnsureSuccessStatusCode();
        (await agent.PutAsJsonAsync(run, new { session, outcome = "review", tokens = 150 }, ct)).EnsureSuccessStatusCode();
        (await agent.PutAsJsonAsync(runner, connect with { signal = "disconnect" }, ct)).EnsureSuccessStatusCode();
        overview = await Overview(owner);
        Assert.False(Assert.Single(overview.Runners).Online);
        Assert.Equal(150, Assert.Single(overview.Runs).Tokens);
        Assert.Equal("review", Assert.Single(overview.Runs).Outcome);
        Assert.Empty((await Overview(other)).Runs);
    }
}
