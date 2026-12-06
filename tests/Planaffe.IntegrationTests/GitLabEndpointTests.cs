using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class GitLabEndpointTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Repository = "https://gitlab.example.test/team/web";

    [Fact]
    public async Task Repository_events_update_links_once_without_transitioning_issues()
    {
        await using var instance = await AnInstance.BootstrappedAsync(postgres);
        using var member = instance.ClientWith(AnInstance.BootstrapToken);
        using var sender = instance.ClientWith(null);
        foreach (var key in new[] { "PLAN", "ELSE" })
        {
            (await member.PostAsJsonAsync("/projects", new { key, name = key }, Ct)).EnsureSuccessStatusCode();
            (await member.PostAsJsonAsync("/issues", new { project = key, issues = new[] { new { title = "First" }, new { title = "Second" } } }, Ct)).EnsureSuccessStatusCode();
        }
        var created = await member.PostAsJsonAsync("/projects/PLAN/gitlab", new { repository = Repository }, Ct);
        created.EnsureSuccessStatusCode();
        var connection = await created.Content.ReadFromJsonAsync<JsonElement>(Ct);
        string? secret = connection.GetProperty("secret").GetString();
        var id = connection.GetProperty("id").GetGuid();
        var hooks = await member.GetFromJsonAsync<JsonElement>("/projects/PLAN/gitlab", Ct);
        Assert.False(hooks[0].TryGetProperty("secret", out _));
        using var stranger = instance.ClientWith(await instance.AddActiveUserAsync("reader"));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync("/projects/PLAN/gitlab", Ct)).StatusCode);

        async Task<HttpStatusCode> Send(string state, int minute, string repo = Repository, bool mention = true, long number = 87)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/hooks/gitlab/{id}");
            if (secret is not null) request.Headers.Add("X-Gitlab-Token", secret);
            request.Headers.Add("X-Gitlab-Event", "Merge Request Hook");
            request.Content = JsonContent.Create(new
            {
                object_kind = "merge_request",
                project = new { web_url = repo },
                object_attributes = new
                {
                    iid = number,
                    state,
                    title = "Fix scrolling",
                    source_branch = mention ? "fix/plan-1-scroll" : "fix/scroll",
                    description = mention ? "Refs PLAN-2 and ELSE-1" : "",
                    target_branch = "main",
                    updated_at = $"2026-10-12 08:{minute:00}:00 UTC",
                },
            });
            using var response = await sender.SendAsync(request, Ct);
            return response.StatusCode;
        }
        var saved = secret;
        secret = null;
        Assert.Equal(HttpStatusCode.Unauthorized, await Send("opened", 0));
        secret = saved;
        Assert.Equal(HttpStatusCode.BadRequest, await Send("opened", 0, "https://gitlab.example.test/other/web"));
        Assert.Equal(HttpStatusCode.NoContent, await Send("opened", 1));
        var first = await member.GetFromJsonAsync<JsonElement>("/issues/PLAN-1", Ct);
        Assert.Equal("open", first.GetProperty("merge_requests")[0].GetProperty("state").GetString());
        var twins = await Task.WhenAll(Send("merged", 2, mention: false), Send("merged", 2, mention: false));
        Assert.All(twins, status => Assert.Equal(HttpStatusCode.NoContent, status));
        Assert.Equal(HttpStatusCode.NoContent, await Send("opened", 1));
        Assert.Equal(HttpStatusCode.NoContent, await Send("closed", 3, number: 88));
        // Older GitLab versions timestamp updates to the second.
        Assert.Equal(HttpStatusCode.NoContent, await Send("opened", 3, number: 88));
        foreach (var key in new[] { "PLAN-1", "PLAN-2" })
        {
            var issue = await member.GetFromJsonAsync<JsonElement>($"/issues/{key}", Ct);
            Assert.Equal("todo", issue.GetProperty("status").GetString());
            var links = issue.GetProperty("merge_requests");
            Assert.Equal(2, links.GetArrayLength());
            Assert.Equal("closed", links[0].GetProperty("state").GetString());
            Assert.Equal("merged", links[1].GetProperty("state").GetString());
            Assert.Equal($"{Repository}/-/merge_requests/87", links[1].GetProperty("url").GetString());
            var history = await member.GetFromJsonAsync<JsonElement>($"/issues/{key}/history", Ct);
            Assert.Equal(3, history.EnumerateArray().Count(e => e.GetProperty("field").GetString() == "merge_request"));
        }
        var other = await member.GetFromJsonAsync<JsonElement>("/issues/ELSE-1", Ct);
        Assert.Equal(0, other.GetProperty("merge_requests").GetArrayLength());
        (await member.DeleteAsync($"/projects/PLAN/gitlab/{id}", Ct)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, await Send("opened", 4));
        var after = await member.GetFromJsonAsync<JsonElement>("/issues/PLAN-1", Ct);
        Assert.Equal(2, after.GetProperty("merge_requests").GetArrayLength());
    }
}
