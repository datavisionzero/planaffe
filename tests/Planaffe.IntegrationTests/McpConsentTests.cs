using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;

namespace Planaffe.IntegrationTests;

[Collection(nameof(PostgresCollection))]
public sealed class McpConsentTests(PostgresFixture postgres)
{
    private const string Origin = "https://plan.example.test";
    private const string Callback = "https://client.example.test/callback";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_authorization_error_returns_only_to_a_registered_callback_with_state_and_issuer()
    {
        await using var instance = await StartAsync();
        using var browser = instance.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var query = await RegisterAsync(browser);
        using var invalid = await browser.GetAsync("/oauth/authorize" + query.Replace("S256", "plain"), Ct);
        Assert.Equal(HttpStatusCode.Redirect, invalid.StatusCode);
        var target = invalid.Headers.Location!;
        Assert.Equal(Callback, target.GetLeftPart(UriPartial.Path));
        var error = QueryHelpers.ParseQuery(target.Query);
        Assert.Equal("invalid_request", error["error"].ToString());
        Assert.Equal("consent-check", error["state"].ToString());
        Assert.Equal(Origin, error["iss"].ToString());

        using var unregistered = await browser.GetAsync("/oauth/authorize" + query.Replace("client.example.test", "other.example.test"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, unregistered.StatusCode);
        Assert.Null(unregistered.Headers.Location);
    }

    [Fact]
    public async Task Consent_requires_a_browser_session_csrf_and_ownership_even_for_an_administrator()
    {
        await using var instance = await StartAsync();
        using var browser = instance.CreateClient();
        var query = await RegisterAsync(browser);
        using var other = instance.ClientWith(await instance.AddActiveUserAsync("an owner"));
        using var created = await other.PostAsJsonAsync("/agents", new { name = "other agent" }, Ct);
        var agentId = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        using var bearer = await other.PostAsJsonAsync("/oauth/consent" + query, new { approve = true, agent_id = agentId }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, bearer.StatusCode);

        using var session = await browser.PostAsJsonAsync("/session/bootstrap",
            new { token = AnInstance.BootstrapToken, password = "a long first password" }, Ct);
        browser.DefaultRequestHeaders.Add("Cookie", session.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
        using var noCsrf = await browser.PostAsJsonAsync("/oauth/consent" + query, new { approve = true }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);

        var details = await browser.GetFromJsonAsync<JsonElement>("/oauth/consent" + query, Ct);
        Assert.Empty(details.GetProperty("agents").EnumerateArray());
        browser.DefaultRequestHeaders.Add("X-Planaffe-CSRF", "1");
        browser.DefaultRequestHeaders.Add("Origin", Origin);
        using var refused = await browser.PostAsJsonAsync("/oauth/consent" + query, new { approve = true, agent_id = agentId }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.False((await refused.Content.ReadFromJsonAsync<JsonElement>(Ct)).TryGetProperty("redirect_uri", out _));
    }

    private Task<AnInstance> StartAsync() =>
        AnInstance.ConfiguredAsync(postgres, new Dictionary<string, string?> { ["PLANAFFE_PUBLIC_URL"] = Origin });

    private static async Task<string> RegisterAsync(HttpClient client)
    {
        using var reply = await client.PostAsJsonAsync("/oauth/register", new
        {
            client_name = "Consent test",
            redirect_uris = new[] { Callback },
            token_endpoint_auth_method = "none",
        }, Ct);
        reply.EnsureSuccessStatusCode();
        var registration = await reply.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return QueryHelpers.AddQueryString("", new Dictionary<string, string?>
        {
            ["client_id"] = registration.GetProperty("client_id").GetString(),
            ["redirect_uri"] = Callback,
            ["response_type"] = "code",
            ["code_challenge"] = new string('A', 43),
            ["code_challenge_method"] = "S256",
            ["state"] = "consent-check",
        });
    }
}
