using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class McpNativeLoginTests(PostgresFixture postgres)
{
    private const string Origin = "https://plan.example.test";
    private const string Redirect = "http://127.0.0.1:49100/callback";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_client_can_connect_with_only_the_instance_URL()
    {
        await using var instance = await AnInstance.ConfiguredAsync(postgres, new Dictionary<string, string?>
        {
            ["PLANAFFE_PUBLIC_URL"] = Origin,
        });
        using var browser = instance.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(Origin),
            AllowAutoRedirect = false,
        });
        using var app = instance.CreateClient();
        var resource = await app.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp", Ct);
        Assert.Equal(Origin, resource.GetProperty("authorization_servers")[0].GetString());
        var issuer = await app.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server", Ct);
        Assert.Equal(Origin, issuer.GetProperty("issuer").GetString());
        using var registration = await app.PostAsJsonAsync(issuer.GetProperty("registration_endpoint").GetString(), new
        {
            client_name = "Example MCP client",
            redirect_uris = new[] { Redirect },
            grant_types = new[] { "authorization_code", "refresh_token" },
            token_endpoint_auth_method = "none",
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var clientId = (await registration.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("client_id").GetString()!;
        string verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        string challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = clientId,
            ["response_type"] = "code",
            ["redirect_uri"] = Redirect,
            ["state"] = "client-state",
            ["scope"] = "planaffe:mcp",
            ["resource"] = resource.GetProperty("resource").GetString(),
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        };

        using var start = await browser.GetAsync(QueryHelpers.AddQueryString(issuer.GetProperty("authorization_endpoint").GetString()!, query), Ct);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.StartsWith("/oauth/approve?", start.Headers.Location?.OriginalString);
        using var login = await browser.PostAsJsonAsync("/session/bootstrap", new
        {
            token = AnInstance.BootstrapToken,
            password = "a temporary integration password",
        }, Ct);
        login.EnsureSuccessStatusCode();
        browser.DefaultRequestHeaders.Add("Origin", Origin);
        browser.DefaultRequestHeaders.Add("X-Planaffe-CSRF", "1");
        using var denial = await browser.PostAsJsonAsync(QueryHelpers.AddQueryString("/oauth/consent", query), new { approve = false }, Ct);
        denial.EnsureSuccessStatusCode();
        var deniedCallback = new Uri((await denial.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("redirect_uri").GetString()!);
        var denialFields = QueryHelpers.ParseQuery(deniedCallback.Query);
        Assert.Equal("access_denied", denialFields["error"].ToString());
        Assert.False(denialFields.ContainsKey("code"));

        using var consent = await browser.PostAsJsonAsync(QueryHelpers.AddQueryString("/oauth/consent", query), new { approve = true }, Ct);
        consent.EnsureSuccessStatusCode();
        var callback = new Uri((await consent.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("redirect_uri").GetString()!);
        Assert.Equal(Redirect, callback.GetLeftPart(UriPartial.Path));
        var callbackFields = QueryHelpers.ParseQuery(callback.Query);
        Assert.Equal("client-state", callbackFields["state"].ToString());
        Assert.Equal(Origin, callbackFields["iss"].ToString());

        using var exchange = await app.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = clientId,
            ["code"] = callbackFields["code"].ToString(),
            ["redirect_uri"] = Redirect,
            ["code_verifier"] = verifier,
        }), Ct);
        exchange.EnsureSuccessStatusCode();
        var pair = await exchange.Content.ReadFromJsonAsync<JsonElement>(Ct);
        using var refresh = await app.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = clientId,
            ["refresh_token"] = pair.GetProperty("refresh_token").GetString()!,
        }), Ct);
        refresh.EnsureSuccessStatusCode();
        var rotated = await refresh.Content.ReadFromJsonAsync<JsonElement>(Ct);
        string token = rotated.GetProperty("access_token").GetString()!;
        Assert.NotEqual(pair.GetProperty("access_token").GetString(), token);
        app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        app.DefaultRequestHeaders.Add("Accept", "application/json, text/event-stream");
        app.DefaultRequestHeaders.Add("MCP-Protocol-Version", "2025-11-25");
        using var me = await app.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "tools/call",
            @params = new { name = "read_me" },
        }, Ct);
        me.EnsureSuccessStatusCode();
        var result = (await me.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("result");
        var identity = JsonSerializer.Deserialize<JsonElement>(result.GetProperty("content")[0].GetProperty("text").GetString()!);
        Assert.Equal("agent", identity.GetProperty("kind").GetString());
        using var rest = await app.GetAsync("/me", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, rest.StatusCode);
        app.DefaultRequestHeaders.Authorization = null;

        using var revoked = await app.PostAsync("/oauth/revoke", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["token"] = token,
            ["client_id"] = clientId,
        }), Ct);
        revoked.EnsureSuccessStatusCode();
        app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var denied = await app.PostAsync("/mcp", null, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }
}
