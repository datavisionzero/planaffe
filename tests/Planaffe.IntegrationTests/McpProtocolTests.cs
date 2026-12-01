using System.Net;
using System.Net.Http.Json;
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
        Assert.False(response.Headers.Contains("Mcp-Session-Id"));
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

    private static HttpRequestMessage Request(string method, string version = Modern)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        request.Headers.Add("Accept", "application/json, text/event-stream");
        request.Headers.Add("Mcp-Method", method);
        request.Headers.Add("MCP-Protocol-Version", version);
        request.Content = new StringContent(JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = "1",
            method,
            @params = new
            {
                _meta = new Dictionary<string, object>
                {
                    ["io.modelcontextprotocol/protocolVersion"] = version,
                    ["io.modelcontextprotocol/clientCapabilities"] = new { },
                },
            },
        }), Encoding.UTF8, "application/json");
        return request;
    }

    private static Task<JsonElement> Read(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}
