using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class CycleEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Current_cycle_claim_and_finish_preserve_the_claim_and_freeze_the_status()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var instance = await AnInstance.BootstrappedAsync(postgres);
        using var client = instance.ClientWith(AnInstance.BootstrapToken);
        using var newProject = await client.PostAsJsonAsync("/projects", new { key = "PLAN", name = "Plan" }, ct);
        newProject.EnsureSuccessStatusCode();
        const string cycles = "/projects/PLAN/cycles";
        async Task<string> Plan(string name)
        {
            using var response = await client.PostAsJsonAsync(cycles, new { name, start_date = "2024-01-01", end_date = "2024-01-12" }, ct);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetString()!;
        }
        var first = await Plan("First");
        var second = await Plan("Second");
        using var created = await client.PostAsJsonAsync("/issues", new
        {
            project = "PLAN",
            issues = new object[] { new { title = "High priority outside cycle", priority = 4 }, new { title = "Carry forward", cycle = first } },
        }, ct);
        created.EnsureSuccessStatusCode();
        var noCycle = await client.GetFromJsonAsync<JsonElement>("/projects/PLAN/next?cycle=current", ct);
        Assert.Empty(noCycle.GetProperty("items").EnumerateArray());
        Assert.Contains("no active cycle", noCycle.GetProperty("message").GetString());
        (await client.PostAsync($"{cycles}/{first}/start", null, ct)).EnsureSuccessStatusCode();
        using var doubleStart = await client.PostAsync($"{cycles}/{second}/start", null, ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, doubleStart.StatusCode);
        var filtered = await client.GetFromJsonAsync<JsonElement>($"/issues?project=PLAN&cycle={first}", ct);
        Assert.Equal("PLAN-2", Assert.Single(filtered.GetProperty("items").EnumerateArray()).GetProperty("key").GetString());
        using var taken = await client.PostAsJsonAsync("/projects/PLAN/next", new { cycle = "current" }, ct);
        taken.EnsureSuccessStatusCode();
        var issue = (await taken.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("issue");
        Assert.Equal("PLAN-2", issue.GetProperty("key").GetString());

        using var denied = instance.ClientWith(await instance.AddActiveUserAsync("reader"));
        Assert.Equal(HttpStatusCode.NotFound, (await denied.GetAsync($"{cycles}/{first}", ct)).StatusCode);
        var decision = new { successor = second, start_successor = true, carry = new[] { "PLAN-2" }, unplan = Array.Empty<string>() };
        using var finished = await client.PostAsJsonAsync($"{cycles}/{first}/finish", decision, ct);
        Assert.True(finished.IsSuccessStatusCode, string.Join("\n", instance.Errors));
        var after = await client.GetFromJsonAsync<JsonElement>("/issues/PLAN-2", ct);
        Assert.Equal(second, after.GetProperty("cycle").GetString());
        Assert.Equal(issue.GetProperty("claim").GetRawText(), after.GetProperty("claim").GetRawText());
        (await client.PostAsJsonAsync("/issues/PLAN-2/close", new { status = "done", result = "Delivered" }, ct)).EnsureSuccessStatusCode();

        var frozen = await client.GetFromJsonAsync<JsonElement>($"{cycles}/{first}", ct);
        Assert.Equal("in_progress", Assert.Single(frozen.GetProperty("issues").EnumerateArray()).GetProperty("status").GetString());
        Assert.Equal("maintainer", frozen.GetProperty("cycle").GetProperty("finished_by").GetProperty("name").GetString());
        var active = await client.GetFromJsonAsync<JsonElement>($"{cycles}/{second}", ct);
        Assert.Equal("active", active.GetProperty("cycle").GetProperty("status").GetString());
        Assert.True(active.GetProperty("cycle").GetProperty("end_date_reached").GetBoolean());
        Assert.Equal(1, active.GetProperty("done").GetInt32());

        (await client.DeleteAsync("/issues/PLAN-2", ct)).EnsureSuccessStatusCode();
        async Task AssertRedacted()
        {
            var detail = await client.GetFromJsonAsync<JsonElement>($"{cycles}/{first}", ct);
            var hidden = Assert.Single(detail.GetProperty("issues").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, hidden.GetProperty("title").ValueKind);
            Assert.Equal(JsonValueKind.Null, hidden.GetProperty("key").ValueKind);
            Assert.Equal("in_progress", hidden.GetProperty("status").GetString());
            Assert.Equal(1, detail.GetProperty("open").GetInt32());
        }
        await AssertRedacted();
        await using var db = Migrated.ContextFor(instance.ConnectionString);
        await db.Issues.Where(i => i.Number == 2).ExecuteDeleteAsync(ct);
        await AssertRedacted();
    }
}
