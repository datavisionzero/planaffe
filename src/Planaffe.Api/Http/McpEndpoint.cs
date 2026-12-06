using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Planaffe.Api.Hosting;

namespace Planaffe.Api.Http;

/// <summary>The stateless Streamable HTTP binding. Protocol keys keep their wire spelling.</summary>
public static class McpEndpoint
{
    private const string Modern = "2026-07-28";
    private const string Legacy = "2025-11-25";
    private const string Prefix = "io.modelcontextprotocol/";
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static bool IsMcp(PathString path) =>
        string.Equals(path.Value?.TrimEnd('/'), "/mcp", StringComparison.OrdinalIgnoreCase);

    public static void UseMcpOrigin(this WebApplication app, Uri resource)
    {
        var origin = resource.GetLeftPart(UriPartial.Authority);
        app.Use(async (http, next) =>
        {
            if (IsMcp(http.Request.Path) && http.Request.Headers.TryGetValue("Origin", out var value)
                && (value.Count != 1 || !string.Equals(origin, value[0], StringComparison.OrdinalIgnoreCase)))
            {
                http.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await next(http);
        });
    }

    public static void MapMcp(this WebApplication app, bool enabled)
    {
        // Catch all methods here so the SPA fallback cannot claim GET /mcp.
        if (!enabled)
        {
            app.Map("/mcp", () => Results.NotFound()).AllowAnonymous().ExcludeFromDescription();
            return;
        }
        app.Map("/mcp", async (HttpContext http) =>
        {
            if (!HttpMethods.IsPost(http.Request.Method))
            {
                http.Response.Headers.Allow = "POST";
                return Results.StatusCode(StatusCodes.Status405MethodNotAllowed);
            }
            return await HandleAsync(http);
        }).RequireAuthorization(McpOAuth.Policy).ExcludeFromDescription();
    }

    private static async Task<IResult> HandleAsync(HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!http.Request.HasJsonContentType()) return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        var accepted = http.Request.GetTypedHeaders().Accept;
        if (!new[] { "application/json", "text/event-stream" }.All(type =>
            accepted?.Any(a => a.MediaType.Equals(type, StringComparison.OrdinalIgnoreCase) && a.Quality != 0) == true))
        {
            return Results.StatusCode(StatusCodes.Status406NotAcceptable);
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(http.Request.Body,
                new JsonDocumentOptions { AllowDuplicateProperties = false }, http.RequestAborted);
        }
        catch (JsonException)
        {
            return Error(default, -32700, "Invalid JSON.");
        }

        using (document)
        {
            try
            {
                return await DispatchAsync(http, document.RootElement);
            }
            catch (Exception ex) when (!http.RequestAborted.IsCancellationRequested)
            {
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Planaffe.Mcp")
                    .LogError(ex, "Failed to process an MCP request.");
                return Error(Field(document.RootElement, "id"), -32603, "Internal error.", 500);
            }
        }
    }

    private static async Task<IResult> DispatchAsync(HttpContext http, JsonElement message)
    {
        var id = Field(message, "id");
        var method = String(message, "method");
        if (String(message, "jsonrpc") != "2.0" || string.IsNullOrEmpty(method)
            || id.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.String)
                && !(id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out _)))
        {
            return Error(default, -32600, "Expected one JSON-RPC 2.0 request or notification.");
        }

        var parameters = Field(message, "params");
        if (parameters.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Object))
            return Error(id, -32602, "Expected params to be an object.");

        var headers = http.Request.Headers;
        var version = headers["MCP-Protocol-Version"].ToString();
        var meta = Field(parameters, "_meta");
        var requested = String(meta, Prefix + "protocolVersion");
        var legacy = requested is null && (version == Legacy || method == "initialize" && version == "");
        if (legacy && headers.ContainsKey("Mcp-Method") && !Matches(headers, "Mcp-Method", method))
            return Error(id, -32020, "Mcp-Method must match the request.");
        if (!legacy)
        {
            if (version.Length == 0 || !Matches(headers, "Mcp-Method", method)
                || requested is not null && version != requested)
                return Error(id, -32020, "Missing or inconsistent MCP request headers.");
            if (version != Modern)
                return Error(id, -32022, "Unsupported protocol version.", data: new { supported = new[] { Modern, Legacy }, requested = version });
            if (requested is null || Field(meta, Prefix + "clientCapabilities").ValueKind != JsonValueKind.Object)
                return Error(id, -32602, "Protocol version and client capabilities are required in params._meta.");
        }

        if (id.ValueKind == JsonValueKind.Undefined)
            return method.StartsWith("notifications/", StringComparison.Ordinal)
                ? Results.StatusCode(StatusCodes.Status202Accepted)
                : Error(id, -32600, "This method requires a request id.");

        var name = String(parameters, method is "resources/read" or "skills/get" ? "uri" : "name");
        if ((!legacy || headers.ContainsKey("Mcp-Name")) && method is ("tools/call" or "resources/read" or "prompts/get")
            && (name is null || !MatchesName(headers, name)))
            return Error(id, -32020, "Mcp-Name must match the name or URI in the request.");

        var serverInfo = new JsonObject { ["name"] = "planaffe", ["version"] = InstanceVersion.Value };
        JsonObject result;
        switch (method)
        {
            case "initialize" when legacy:
                if (String(parameters, "protocolVersion") is null
                    || Field(parameters, "capabilities").ValueKind != JsonValueKind.Object
                    || Field(parameters, "clientInfo").ValueKind != JsonValueKind.Object)
                    return Error(id, -32602, "Expected protocolVersion, capabilities and clientInfo.");
                result = new() { ["protocolVersion"] = Legacy, ["capabilities"] = Capabilities(legacy: true), ["serverInfo"] = serverInfo };
                break;
            case "server/discover" when !legacy:
                result = new()
                {
                    ["supportedVersions"] = new JsonArray(Modern, Legacy),
                    ["capabilities"] = Capabilities(legacy: false),
                    ["_meta"] = new JsonObject { [Prefix + "serverInfo"] = serverInfo },
                };
                break;
            case "skills/list" when !legacy:
            case "resources/list":
            case "resources/templates/list":
                if (Field(parameters, "cursor").ValueKind != JsonValueKind.Undefined)
                    return Error(id, -32602, "The resource and skill catalogs have one page.");
                result = method switch
                {
                    "skills/list" => new() { ["skills"] = new JsonArray(McpSkill.Catalog.Values.Select(s => s.Entry()).ToArray()) },
                    "resources/list" => new() { ["resources"] = new JsonArray(McpSkill.Catalog.Values.Select(s => s.Resource()).ToArray()) },
                    _ => new() { ["resourceTemplates"] = new JsonArray() },
                };
                break;
            case "skills/get" when !legacy:
            case "resources/read":
                if (name is null || !McpSkill.Catalog.TryGetValue(name, out var skill))
                    return Error(id, -32602, "Unknown skill URI.");
                result = method == "skills/get"
                    ? new() { ["skill"] = skill.Entry() }
                    : new() { ["contents"] = new JsonArray(skill.Content()) };
                break;
            case "tools/list":
                if (Field(parameters, "cursor").ValueKind != JsonValueKind.Undefined)
                    return Error(id, -32602, "The tool list has one page.");
                result = new() { ["tools"] = http.RequestServices.GetRequiredService<McpTools>().List() };
                break;
            case "tools/call":
                var tools = http.RequestServices.GetRequiredService<McpTools>();
                if (name is null || !tools.Contains(name)) return Error(id, -32602, "Unknown tool.");
                var arguments = Field(parameters, "arguments");
                if (arguments.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined))
                    return Error(id, -32602, "Expected arguments to be an object.");
                result = await tools.CallAsync(http, name, arguments);
                break;
            case "ping":
                result = new();
                break;
            default:
                return Error(id, -32601, "Method not found.", legacy ? 200 : 404);
        }

        if (!legacy)
        {
            result["resultType"] = "complete";
            if (method is "server/discover" or "tools/list" or "skills/list" or "skills/get"
                or "resources/list" or "resources/read" or "resources/templates/list")
            {
                result["ttlMs"] = 60000;
                result["cacheScope"] = "private";
            }
        }
        return Results.Json(new { jsonrpc = "2.0", id = id.Clone(), result }, Wire);
    }

    private static JsonObject Capabilities(bool legacy)
    {
        var capabilities = new JsonObject { ["tools"] = new JsonObject(), ["resources"] = new JsonObject() };
        if (!legacy) capabilities["extensions"] = new JsonObject { [McpSkill.Extension] = new JsonObject() };
        return capabilities;
    }

    private static bool Matches(IHeaderDictionary headers, string key, string value) =>
        headers.TryGetValue(key, out var actual) && actual.Count == 1 && actual[0] == value;

    private static bool MatchesName(IHeaderDictionary headers, string name)
    {
        if (!headers.TryGetValue("Mcp-Name", out var values) || values.Count != 1 || values[0] is not { } value)
            return false;
        if (!value.StartsWith("=?base64?", StringComparison.Ordinal)) return value == name;
        if (!value.EndsWith("?=", StringComparison.Ordinal) || value.Length < 11) return false;
        try
        {
            return Utf8.GetString(Convert.FromBase64String(value[9..^2])) == name;
        }
        catch (Exception exception) when (exception is FormatException or DecoderFallbackException)
        {
            return false;
        }
    }

    private static JsonElement Field(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var field) ? field : default;

    private static string? String(JsonElement element, string key) =>
        Field(element, key) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static IResult Error(JsonElement id, int code, string message, int status = 400, object? data = null)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message };
        if (data is not null) error["data"] = JsonSerializer.SerializeToNode(data, Wire);
        var response = new JsonObject { ["jsonrpc"] = "2.0", ["error"] = error };
        if (id.ValueKind != JsonValueKind.Undefined) response["id"] = JsonValue.Create(id.Clone());
        return Results.Json(response, Wire, statusCode: status);
    }
}
