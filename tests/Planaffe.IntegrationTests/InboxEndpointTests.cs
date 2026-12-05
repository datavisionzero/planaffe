using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Planaffe.Application.Acts;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class InboxEndpointTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions Wire = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    [Fact]
    public async Task Assignments_and_questions_reach_their_recipient_and_require_current_project_access()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var instance = await AnInstance.BootstrappedAsync(postgres);
        using var owner = instance.ClientWith(AnInstance.BootstrapToken);
        using var recipient = instance.ClientWith(await instance.AddActiveUserAsync("reader"));
        var user = (await recipient.GetFromJsonAsync<JsonElement>("/me", ct)).GetProperty("id").GetGuid();
        using var agentCreated = await owner.PostAsJsonAsync("/agents", new { name = "worker" }, ct);
        var credentials = await agentCreated.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var agent = instance.ClientWith(credentials.GetProperty("token").GetProperty("secret").GetString());
        foreach (var project in new[] { "ONE", "TWO" })
        {
            (await owner.PostAsJsonAsync("/projects", new { key = project, name = project }, ct)).EnsureSuccessStatusCode();
            (await owner.PutAsync($"/projects/{project}/users/{user}", null, ct)).EnsureSuccessStatusCode();
            (await owner.PostAsJsonAsync("/issues", new { project, issues = new[] { new { title = project, assignee = project == "ONE" ? "reader" : null } } }, ct)).EnsureSuccessStatusCode();
        }
        (await owner.PatchAsJsonAsync("/issues/TWO-1", new { assignee = "reader" }, ct)).EnsureSuccessStatusCode();
        (await owner.PatchAsJsonAsync("/issues/TWO-1", new { assignee = "reader" }, ct)).EnsureSuccessStatusCode();
        var workspace = await owner.PostAsJsonAsync("/workspaces", new { name = "Inbox projects" }, ct);
        var workspaceId = (await workspace.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        (await owner.PatchAsJsonAsync("/projects/TWO", new { workspace_id = workspaceId }, ct)).EnsureSuccessStatusCode();

        using var created = await agent.PostAsJsonAsync("/issues/ONE-1/questions", new { question = "Which build?" }, ct);
        var question = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        (await owner.PostAsJsonAsync($"/questions/{question}/answer", new { answer = "The nightly build." }, ct)).EnsureSuccessStatusCode();
        var inbox = await recipient.GetFromJsonAsync<InboxPage>("/me/inbox", Wire, ct);
        Assert.Equal(3, inbox!.Items.Count);
        var scoped = await recipient.GetFromJsonAsync<InboxPage>($"/me/inbox?workspace={workspaceId}", Wire, ct);
        Assert.Equal("TWO", Assert.Single(scoped!.Items).Project);
        var asked = Assert.Single(inbox.Items, row => row.QuestionId == question);
        Assert.True(asked.Answered);
        Assert.False(asked.Read);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/me/inbox", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsync($"/me/inbox/{asked.Id}/read", null, ct)).StatusCode);
        (await recipient.PutAsync($"/me/inbox/{asked.Id}/read", null, ct)).EnsureSuccessStatusCode();
        (await recipient.PutAsync($"/me/inbox/{asked.Id}/read", null, ct)).EnsureSuccessStatusCode();
        var selected = await recipient.GetFromJsonAsync<InboxPage>("/me/inbox?project=ONE&limit=1", Wire, ct);
        Assert.NotNull(selected!.NextCursor);
        await ProjectEndpointTests.Problem(await recipient.GetAsync($"/me/inbox?project=TWO&cursor={selected.NextCursor}", ct), HttpStatusCode.BadRequest, "cursor-invalid");
        Assert.True(selected.HasMore);
        Assert.Equal(2, selected.Total);
        var older = await recipient.GetFromJsonAsync<InboxPage>($"/me/inbox?project=ONE&limit=1&cursor={selected.NextCursor}", Wire, ct);
        Assert.NotEqual(Assert.Single(selected.Items).Id, Assert.Single(older!.Items).Id);
        Assert.True(selected.Items.Concat(older.Items).Single(i => i.Id == asked.Id).Read);

        (await owner.PatchAsJsonAsync("/issues/ONE-1", new { assignee = (string?)null }, ct)).EnsureSuccessStatusCode();
        (await agent.PostAsJsonAsync("/issues/ONE-1/questions", new { question = "Owner question" }, ct)).EnsureSuccessStatusCode();
        var ownEntry = Assert.Single((await owner.GetFromJsonAsync<InboxPage>("/me/inbox", Wire, ct))!.Items);
        Assert.Equal("Owner question", ownEntry.Question);
        (await owner.PutAsync($"/me/inbox/{ownEntry.Id}/read", null, ct)).EnsureSuccessStatusCode();
        var open = await owner.GetFromJsonAsync<JsonElement>($"/questions/{ownEntry.QuestionId}", ct);
        Assert.Equal(JsonValueKind.Null, open.GetProperty("answer").ValueKind);

        (await owner.DeleteAsync($"/projects/ONE/users/{user}", ct)).EnsureSuccessStatusCode();
        Assert.Equal("TWO", Assert.Single((await recipient.GetFromJsonAsync<InboxPage>("/me/inbox", Wire, ct))!.Items).Project);
        Assert.Equal(HttpStatusCode.NotFound, (await recipient.PutAsync($"/me/inbox/{asked.Id}/read", null, ct)).StatusCode);
    }
}
