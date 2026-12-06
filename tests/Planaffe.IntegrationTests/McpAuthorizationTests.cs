using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class McpAuthorizationTests(PostgresFixture postgres)
{
    private const string Origin = "https://plan.example.test";
    private const string Resource = Origin + "/mcp";
    private const string Issuer = "https://issuer.example.test/realms/planaffe";
    private const string IntrospectionUrl = Issuer + "/introspect";
    private const string Subject = "subject-for-the-agent-owner";
    private const string Scope = "planaffe:mcp";
    private const string Version = "2026-07-28";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Discovery_and_the_challenge_identify_the_same_resource_and_issuer()
    {
        await using var instance = await AnInstance.ConfiguredAsync(postgres, Settings(Guid.NewGuid()));
        using var client = instance.CreateClient();
        var metadata = await client.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp", Ct);
        Assert.Equal(Resource, metadata.GetProperty("resource").GetString());
        Assert.Equal(Issuer, Assert.Single(metadata.GetProperty("authorization_servers").EnumerateArray()).GetString());
        Assert.Contains(metadata.GetProperty("scopes_supported").EnumerateArray(), s => s.GetString() == Scope);

        using var response = await Rpc(client);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.Contains($"resource_metadata=\"{Origin}/.well-known/oauth-protected-resource/mcp\"", challenge.Parameter);
        Assert.Contains($"scope=\"{Scope}\"", challenge.Parameter);

        using var admin = instance.ClientWith(AnInstance.BootstrapToken);
        using var localToken = await Rpc(admin);
        Assert.Equal(HttpStatusCode.Unauthorized, localToken.StatusCode);
    }

    [Fact]
    public async Task Only_a_current_resource_bound_access_token_with_the_required_scope_can_call_MCP()
    {
        var introspection = new Introspection();
        await using var instance = await AnInstance.ConfiguredAsync(postgres, Settings(Guid.NewGuid()));
        await using var server = instance.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddHttpClient("Planaffe.Mcp.Introspection").ConfigurePrimaryHttpMessageHandler(() => introspection)));
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "oauth-access");
        foreach (var (claim, value) in new (string, object?)[]
        {
            ("active", false), ("sub", "different"), ("iss", "https://other.example.test"),
            ("aud", new[] { "https://other.example.test/mcp" }), ("exp", 1),
            ("nbf", DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeSeconds()), ("token_type", "refresh_token"),
        })
        {
            introspection.Claims = ValidClaims();
            introspection.Claims[claim] = value;
            using var invalid = await Rpc(client);
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        }
        Assert.Equal(7, introspection.Calls);
    }

    [Fact]
    public async Task An_OAuth_connection_writes_as_its_agent_and_loses_access_on_revocation()
    {
        await using var bootstrap = await AnInstance.BootstrappedAsync(postgres);
        using var admin = bootstrap.ClientWith(AnInstance.BootstrapToken);
        using var owner = bootstrap.ClientWith(await bootstrap.AddActiveUserAsync("reader"));
        using var agentResponse = await owner.PostAsJsonAsync("/agents", new { name = "test-agent" }, Ct);
        var agent = await agentResponse.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var agentId = agent.GetProperty("id").GetGuid();
        var ownerId = agent.GetProperty("owner").GetProperty("id").GetGuid();
        var tokenId = agent.GetProperty("token").GetProperty("id").GetGuid();

        await admin.PostAsJsonAsync("/projects", new { key = "ONE", name = "Allowed" }, Ct);
        await admin.PostAsJsonAsync("/projects", new { key = "TWO", name = "Hidden" }, Ct);
        using var grant = await admin.PutAsync($"/projects/ONE/users/{ownerId}", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);
        await owner.PostAsJsonAsync("/spaces", new { name = "private", title = "Private", closed_to_agents = true }, Ct);

        var introspection = new Introspection();
        await using var instance = new AnInstance(bootstrap.ConnectionString, null, null, Settings(tokenId));
        await using var server = instance.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddHttpClient("Planaffe.Mcp.Introspection").ConfigurePrimaryHttpMessageHandler(() => introspection)));
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "oauth-access");
        using var list = await Rpc(client, "list_projects", new { });
        Assert.True(list.IsSuccessStatusCode, string.Join("\n", instance.Errors));
        var projects = await ToolText(list);
        Assert.Contains("ONE", projects, StringComparison.Ordinal);
        Assert.DoesNotContain("TWO", projects, StringComparison.Ordinal);
        using var spaces = await Rpc(client, "list_spaces", new { });
        Assert.DoesNotContain("private", await ToolText(spaces), StringComparison.Ordinal);

        using var hidden = await Rpc(client, "read_project", new { key = "TWO" });
        var refusal = (await hidden.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("result");
        Assert.True(refusal.GetProperty("isError").GetBoolean());
        Assert.Contains("/problems/not-found", refusal.GetProperty("content")[0].GetProperty("text").GetString());

        var create = new { project = "ONE", issues = new[] { new { title = "From MCP" } }, idempotency_key = Guid.NewGuid().ToString() };
        using var first = await Rpc(client, "create_issues", create);
        using var replay = await Rpc(client, "create_issues", create);
        Assert.True(JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(await ToolText(first)),
            JsonSerializer.Deserialize<JsonElement>(await ToolText(replay))));
        var issues = await owner.GetFromJsonAsync<JsonElement>("/issues?project=ONE", Ct);
        Assert.Equal(1, issues.GetProperty("total").GetInt32());
        var created = await owner.GetFromJsonAsync<JsonElement>("/issues/ONE-1", Ct);
        Assert.Equal(agentId, created.GetProperty("author").GetProperty("id").GetGuid());

        using var cycle = await Rpc(client, "create_cycle", new { key = "ONE", name = "First", start_date = "2026-01-01", end_date = "2026-01-14" });
        var id = JsonSerializer.Deserialize<JsonElement>(await ToolText(cycle)).GetProperty("id").GetGuid();
        using var cycles = await Rpc(client, "list_cycles", new { key = "ONE" });
        Assert.Contains(id.ToString(), await ToolText(cycles));
        using var inaccessible = await Rpc(client, "list_cycles", new { key = "TWO" });
        Assert.True((await inaccessible.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("result").GetProperty("isError").GetBoolean());
        using var assign = await Rpc(client, "assign_cycle", new { key = "ONE", cycle = id, issues = new[] { "ONE-1" } });
        await ToolText(assign);
        using var start = await Rpc(client, "start_cycle", new { key = "ONE", id });
        await ToolText(start);
        using var finish = await Rpc(client, "finish_cycle", new { key = "ONE", id, carry = Array.Empty<string>(), unplan = new[] { "ONE-1" } });
        await ToolText(finish);
        using var detail = await Rpc(client, "read_cycle", new { key = "ONE", id });
        Assert.Equal("finished", JsonSerializer.Deserialize<JsonElement>(await ToolText(detail)).GetProperty("cycle").GetProperty("status").GetString());

        await PlanAndDeliverThroughTools(client);

        introspection.Claims["scope"] = "elsewhere";
        using var scope = await Rpc(client);
        Assert.Equal(HttpStatusCode.Forbidden, scope.StatusCode);
        Assert.Contains("insufficient_scope", Assert.Single(scope.Headers.WwwAuthenticate).Parameter);
        introspection.Claims = ValidClaims();

        using var disable = await admin.PostAsync($"/users/{ownerId}/deactivate", null, Ct);
        disable.EnsureSuccessStatusCode();
        using var disabled = await Rpc(client);
        Assert.Equal(HttpStatusCode.Unauthorized, disabled.StatusCode);
        using var reactivate = await admin.PostAsync($"/users/{ownerId}/reactivate", null, Ct);
        reactivate.EnsureSuccessStatusCode();
        using var rotate = await owner.PostAsync($"/agents/{agentId}/token", null, Ct);
        rotate.EnsureSuccessStatusCode();
        using var revoked = await Rpc(client);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    // Exercise the tracker side of planning, answering and the three delivery
    // selections over the same authorized connection, without a CLI process.
    private static async Task PlanAndDeliverThroughTools(HttpClient client)
    {
        async Task<JsonElement> Call(string tool, object args)
        {
            using var response = await Rpc(client, tool, args);
            return JsonSerializer.Deserialize<JsonElement>(await ToolText(response));
        }

        var epic = (await Call("create_epic", new { project = "ONE", title = "Delivery" })).GetProperty("key").GetString();
        await Call("create_issues", new
        {
            project = "ONE",
            issues = new object[] { new { title = "Part of epic", ready = true, epic }, new { title = "Standalone", ready = true } },
        });
        var asked = await Call("ask_question", new { key = "ONE-2", question = "Which format?" });
        var id = asked.GetProperty("id").GetGuid();
        await Call("answer_question", new { id, answer = "Markdown" });
        Assert.Equal("Markdown", (await Call("read_question", new { id })).GetProperty("answer").GetString());

        async Task Deliver(object selection, string expected)
        {
            var taken = (await Call("take_next", selection)).GetProperty("issue");
            Assert.Equal(expected, taken.GetProperty("key").GetString());
            await Call("read_issue", new { key = expected });
            await Call("close_issue", new { key = expected, status = "done", result = "Checked." });
        }

        await Deliver(new { key = "ONE", epic, idempotency_key = Guid.NewGuid().ToString() }, "ONE-2");
        Assert.Equal("closed", (await Call("close_epic", new { key = epic })).GetProperty("status").GetString());
        await Deliver(new { key = "ONE", epic = "none", ready = true, idempotency_key = Guid.NewGuid().ToString() }, "ONE-3");
        await Deliver(new { key = "ONE", idempotency_key = Guid.NewGuid().ToString() }, "ONE-1");
        Assert.Equal(JsonValueKind.Null, (await Call("take_next", new { key = "ONE" })).GetProperty("issue").ValueKind);
    }

    private static Dictionary<string, string?> Settings(Guid tokenId) => new()
    {
        ["PLANAFFE_PUBLIC_URL"] = Origin,
        ["PLANAFFE_MCP_ISSUER"] = Issuer,
        ["PLANAFFE_MCP_INTROSPECTION_URL"] = IntrospectionUrl,
        ["PLANAFFE_MCP_CLIENT_ID"] = "resource.client",
        ["PLANAFFE_MCP_CLIENT_SECRET"] = "test secret",
        ["PLANAFFE_MCP_SUBJECTS"] = JsonSerializer.Serialize(new Dictionary<string, Guid> { [Subject] = tokenId }),
    };

    private static Dictionary<string, object?> ValidClaims() => new()
    {
        ["active"] = true,
        ["token_type"] = "Bearer",
        ["iss"] = Issuer,
        ["exp"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds(),
        ["sub"] = Subject,
        ["aud"] = new[] { Resource },
        ["scope"] = Scope,
    };

    private sealed class Introspection : HttpMessageHandler
    {
        public Dictionary<string, object?> Claims { get; set; } = ValidClaims();
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(IntrospectionUrl, request.RequestUri?.AbsoluteUri);
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            var basic = Encoding.UTF8.GetString(Convert.FromBase64String(request.Headers.Authorization!.Parameter!));
            var credentials = basic.Split(':', 2);
            Assert.Equal("resource.client", WebUtility.UrlDecode(credentials[0]));
            Assert.Equal("test secret", WebUtility.UrlDecode(credentials[1]));
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal("oauth-access", form["token"].ToString());
            Assert.Equal("access_token", form["token_type_hint"].ToString());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Claims) };
        }
    }

    private static async Task<HttpResponseMessage> Rpc(HttpClient client, string? tool = null, object? arguments = null)
    {
        var method = tool is null ? "server/discover" : "tools/call";
        var parameters = new Dictionary<string, object?>
        {
            ["_meta"] = new Dictionary<string, object>
            {
                ["io.modelcontextprotocol/protocolVersion"] = Version,
                ["io.modelcontextprotocol/clientInfo"] = new { name = "authorization-tests", version = "1" },
                ["io.modelcontextprotocol/clientCapabilities"] = new { },
            },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        if (tool is not null)
        {
            request.Headers.Add("Mcp-Name", tool);
            parameters["name"] = tool;
            parameters["arguments"] = arguments;
        }
        request.Headers.Add("Mcp-Method", method);
        request.Headers.Add("MCP-Protocol-Version", Version);
        request.Headers.Add("Accept", "application/json, text/event-stream");
        request.Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = parameters });
        return await client.SendAsync(request, Ct);
    }

    private static async Task<string> ToolText(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.True(response.IsSuccessStatusCode && json.TryGetProperty("result", out _), json.ToString());
        var result = json.GetProperty("result");
        Assert.False(result.TryGetProperty("isError", out var error) && error.GetBoolean(), result.ToString());
        return result.GetProperty("content")[0].GetProperty("text").GetString()!;
    }
}
