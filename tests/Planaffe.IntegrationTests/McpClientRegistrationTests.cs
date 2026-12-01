using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Planaffe.Api.Http;
using Planaffe.Application.Ports;

namespace Planaffe.IntegrationTests;

public sealed class McpClientRegistrationTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _http = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<LoginThrottle>();
        builder.Services.AddSingleton<IMcpClients, ClientStore>();
        builder.Services.AddSingleton(new McpOAuthSettings { Resource = new Uri("https://plan.example.test/mcp"), Issuer = "https://plan.example.test" });
        builder.Services.AddMcpClientRegistry();
        _app = builder.Build();
        _app.MapMcpClientRegistration();
        await _app.StartAsync(Ct);
        _http = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _app.DisposeAsync();
    }

    [Theory]
    [InlineData("client_secret_basic")]
    [InlineData("client_secret_post")]
    public async Task Confidential_registration_returns_a_secret_once_and_binds_its_method(string method)
    {
        const string callback = "https://client.example.test/callback";
        using var response = await _http.PostAsJsonAsync("/oauth/register", new
        {
            client_name = "Example",
            redirect_uris = new[] { callback },
            token_endpoint_auth_method = method,
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var registration = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = registration.GetProperty("client_id").GetString()!;
        var secret = registration.GetProperty("client_secret").GetString()!;
        using var scope = _app.Services.CreateScope();
        var clients = scope.ServiceProvider.GetRequiredService<McpClientRegistry>();
        Assert.True(await clients.AuthenticateAsync(id, method, secret, Ct));
        Assert.False(await clients.AuthenticateAsync(id, "none", null, Ct));
        Assert.False(await clients.AuthenticateAsync(id, method, "a different secret", Ct));
        Assert.False(await clients.AuthenticateAsync(id, method == "client_secret_post" ? "client_secret_basic" : "client_secret_post", secret, Ct));
        Assert.Equal("Example", await clients.FindForRedirectAsync(id, callback, Ct));
        Assert.Null(await clients.FindForRedirectAsync(id, callback + "?added=1", Ct));
        Assert.Null(await clients.FindForRedirectAsync(id, "https://client.example.test:444/callback", Ct));
    }

    [Theory]
    [InlineData("http://non-loopback.example.test/callback")]
    [InlineData("http://localhost.example.test/callback")]
    [InlineData("https://user@client.example.test/callback")]
    [InlineData("https://client.example.test/callback#")]
    [InlineData("https://client.example.test/*")]
    public async Task Invalid_callbacks_are_refused_at_registration(string redirect)
    {
        using var response = await _http.PostAsJsonAsync("/oauth/register", new { redirect_uris = new[] { redirect } }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("invalid_redirect_uri", result.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Published_Claude_IDs_use_their_own_callbacks_and_only_the_loopback_port_can_vary()
    {
        using var scope = _app.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<McpClientRegistry>();
        const string desktop = "https://claude.ai/oauth/mcp-oauth-client-metadata";
        const string code = "https://claude.ai/oauth/claude-code-client-metadata";
        Assert.Equal("Claude", await registry.FindForRedirectAsync(desktop, "https://claude.ai/api/mcp/auth_callback", Ct));
        Assert.Null(await registry.FindForRedirectAsync(desktop, "https://claude.ai:444/api/mcp/auth_callback", Ct));
        Assert.Equal("Claude Code", await registry.FindForRedirectAsync(code, "http://localhost:49152/callback", Ct));
        Assert.Equal("Claude Code", await registry.FindForRedirectAsync(code, "http://127.0.0.1:49153/callback", Ct));
        Assert.Null(await registry.FindForRedirectAsync(code, "http://localhost:49152/other", Ct));
        Assert.Null(await registry.FindForRedirectAsync(code, "http://localhost:49152/callback?other=1", Ct));
        Assert.True(await registry.AuthenticateAsync(code, "none", null, Ct));
    }

    private sealed class ClientStore : IMcpClients
    {
        private readonly Dictionary<Guid, RegisteredMcpClient> _clients = [];

        public Task AddAsync(RegisteredMcpClient client, CancellationToken cancellationToken)
        {
            _clients.Add(client.Id, client);
            return Task.CompletedTask;
        }

        public Task<RegisteredMcpClient?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_clients.GetValueOrDefault(id));
    }
}
