using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Planaffe.Api.Http;

namespace Planaffe.IntegrationTests;

/// <summary>Exercises the two wire revisions independently of the OAuth provider.</summary>
public sealed class McpProtocolTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private const string Modern = "2026-07-28";
    private const string Legacy = "2025-11-25";

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorizationBuilder().AddPolicy(McpOAuth.Policy, p => p.RequireAssertion(_ => true));
        _app = builder.Build();
        _app.UseMcpOrigin(new Uri("https://plan.example.org/mcp"));
        _app.MapMcp(true);
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Discovery_works_without_a_handshake()
    {
        using var request = Request("server/discover");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await Read(response);
        Assert.Equal("1", body.GetProperty("id").GetString());
        var result = body.GetProperty("result");
        Assert.Equal("complete", result.GetProperty("resultType").GetString());
        Assert.Contains(Modern, result.GetProperty("supportedVersions").EnumerateArray().Select(v => v.GetString()));
        Assert.True(result.GetProperty("capabilities").TryGetProperty("tools", out _));
        var capabilities = result.GetProperty("capabilities");
        Assert.True(capabilities.TryGetProperty("resources", out _));
        Assert.True(capabilities.GetProperty("extensions").TryGetProperty("io.modelcontextprotocol/skills", out _));
        Assert.False(response.Headers.Contains("Mcp-Session-Id"));
    }

    [Fact]
    public async Task Every_listed_skill_has_a_verifiable_manifest_and_readable_resource()
    {
        async Task<JsonElement> Call(string method, string? uri = null)
        {
            using var request = Request(method, uri: uri);
            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            var result = (await Read(response)).GetProperty("result");
            Assert.Equal("complete", result.GetProperty("resultType").GetString());
            Assert.True(result.GetProperty("ttlMs").GetInt32() >= 0);
            return result;
        }

        var resources = (await Call("resources/list")).GetProperty("resources").EnumerateArray()
            .Select(r => r.GetProperty("uri").GetString()).ToHashSet();
        var skills = (await Call("skills/list")).GetProperty("skills");
        Assert.Equal(6, skills.GetArrayLength());
        foreach (var entry in skills.EnumerateArray())
        {
            var uri = entry.GetProperty("uri").GetString()!;
            Assert.True(resources.Remove(uri));
            Assert.True(JsonElement.DeepEquals(entry, (await Call("skills/get", uri)).GetProperty("skill")));
            var content = Assert.Single((await Call("resources/read", uri)).GetProperty("contents").EnumerateArray());
            Assert.Equal(uri, content.GetProperty("uri").GetString());
            var text = content.GetProperty("text").GetString()!;
            var bytes = Encoding.UTF8.GetBytes(text);
            var file = Assert.Single(entry.GetProperty("resources").EnumerateArray());
            Assert.Equal(uri, file.GetProperty("uri").GetString());
            Assert.Equal(bytes.Length, file.GetProperty("size").GetInt32());
            Assert.Equal("sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)), file.GetProperty("digest").GetString());
            Assert.Contains("name: " + entry.GetProperty("frontmatter").GetProperty("name").GetString(), text);
            Assert.Contains("description: " + entry.GetProperty("frontmatter").GetProperty("description").GetString(), text);
            Assert.Contains("read_me", text);
            Assert.DoesNotContain("`pa ", text);
        }
        Assert.Empty(resources);
    }

    [Theory]
    [InlineData("skills/get")]
    [InlineData("resources/read")]
    public async Task Only_shipped_skill_URIs_can_be_read(string method)
    {
        using var request = Request(method, uri: "skill://unknown/SKILL.md");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(-32602, (await Read(response)).GetProperty("error").GetProperty("code").GetInt32());
    }

    [Theory]
    [InlineData("Mcp-Method", "tools/list", -32020)]
    [InlineData("MCP-Protocol-Version", Legacy, -32020)]
    [InlineData("MCP-Protocol-Version", null, -32020)]
    public async Task Modern_headers_and_body_must_agree(string header, string? value, int error)
    {
        using var request = Request("server/discover");
        request.Headers.Remove(header);
        if (value is not null) request.Headers.Add(header, value);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(error, (await Read(response)).GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task An_unsupported_version_returns_supported_versions()
    {
        using var request = Request("server/discover", "unknown");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        var error = (await Read(response)).GetProperty("error");
        Assert.Equal(-32022, error.GetProperty("code").GetInt32());
        Assert.Equal(Modern, error.GetProperty("data").GetProperty("supported")[0].GetString());
    }

    [Fact]
    public async Task A_foreign_origin_is_refused()
    {
        using var request = Request("ping");
        request.Headers.Add("Origin", "https://other.example.org");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_legacy_client_can_initialize_and_notify()
    {
        using var request = Request("initialize");
        request.Headers.Remove("Mcp-Method");
        request.Headers.Remove("MCP-Protocol-Version");
        request.Content = JsonContent.Create(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new { protocolVersion = Legacy, clientInfo = new { name = "test", version = "1" }, capabilities = new { } },
        });
        using var initialized = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        var result = (await Read(initialized)).GetProperty("result");
        Assert.Equal(Legacy, result.GetProperty("protocolVersion").GetString());
        Assert.False(result.TryGetProperty("resultType", out _));

        using var notification = Request("notifications/initialized", Legacy);
        notification.Content = JsonContent.Create(new { jsonrpc = "2.0", method = "notifications/initialized" });
        using var accepted = await _client.SendAsync(notification, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Empty(await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static HttpRequestMessage Request(string method, string version = Modern, string? uri = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        request.Headers.Add("Accept", "application/json, text/event-stream");
        request.Headers.Add("Mcp-Method", method);
        request.Headers.Add("MCP-Protocol-Version", version);
        var parameters = new Dictionary<string, object>
        {
            ["_meta"] = new Dictionary<string, object>
            {
                ["io.modelcontextprotocol/protocolVersion"] = version,
                ["io.modelcontextprotocol/clientInfo"] = new { name = "test", version = "1" },
                ["io.modelcontextprotocol/clientCapabilities"] = new { },
            },
        };
        if (uri is not null) parameters["uri"] = uri;
        if (method == "resources/read") request.Headers.Add("Mcp-Name", uri);
        request.Content = new StringContent(JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = "1",
            method,
            @params = parameters,
        }), Encoding.UTF8, "application/json");
        return request;
    }

    private static Task<JsonElement> Read(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}
