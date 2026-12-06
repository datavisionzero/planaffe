using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using Planaffe.Application.Ports;
using Planaffe.Domain;

namespace Planaffe.Api.Http;

/// <summary>
/// A tool names one operation on this instance. Its arguments come from the same
/// contract as the CLI. Its delegate runs in-process, with the authenticated
/// agent, the same scoped services, project guard and idempotency store.
/// </summary>
public sealed class McpTools
{
    // Review additions individually. A new endpoint, especially one that issues
    // credentials or manages access, never becomes a tool by being registered.
    private const string Operations = """
        ReadVersion ReadInstanceTitle ReadMe ReportAgentMetadata
        ListProjects ReadProject ListWorkspaces ListProjectGroups ReadStanding PreviewNext TakeNext ListNeedsYou
        ListCycles ReadCycle CreateCycle AssignCycle StartCycle FinishCycle
        ListLabels CreateLabel ChangeLabel DeleteLabel RestoreLabel
        CreateIssues ListIssues ReadIssue ChangeIssue ChangeIssues DeleteIssue DeleteIssues RestoreIssue
        AddIssueLabel RemoveIssueLabel AddBlocker RemoveBlocker ClaimIssue ReleaseIssue CloseIssue ReviewIssue ReopenIssue
        CommentOnIssue EditComment DeleteComment AskQuestion ListQuestions ReadQuestion AnswerQuestion ReadHistory
        CreateEpic ListEpics ReadEpic ChangeEpic DeleteEpic CloseEpic ReopenEpic RestoreEpic
        ListReleases ReadRelease ChangeRelease PublishRelease RetractRelease AddIssueToRelease RemoveIssueFromRelease
        ListSpaces ReadSpace SearchPages ListPages CreatePage ReadPage ChangePage MovePage DeletePage RestorePage
        """;

    private readonly Dictionary<string, Tool> tools = new(StringComparer.Ordinal);

    public McpTools(EndpointDataSource source, IServiceProvider services)
    {
        using var stream = typeof(McpTools).Assembly.GetManifestResourceStream("planaffe.openapi.json")
            ?? throw new InvalidOperationException("The planaffe HTTP contract is missing.");
        var contract = JsonNode.Parse(stream)!;
        var schemas = contract["components"]!["schemas"]!.AsObject();
        var allowed = Operations.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var endpoints = source.Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName is { } name && allowed.Contains(name))
            .ToDictionary(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName, StringComparer.Ordinal);

        foreach (var (path, methods) in contract["paths"]!.AsObject())
        {
            foreach (var (method, operation) in methods!.AsObject())
            {
                var id = (string)operation!["operationId"]!;
                if (!allowed.Remove(id)) continue;

                var name = JsonNamingPolicy.SnakeCaseLower.ConvertName(id);
                var endpoint = endpoints[id];
                var pipeline = new ApplicationBuilder(services);
                pipeline.UseMiddleware<ProjectScopeMiddleware>();
                pipeline.UsePlanaffeIdempotency();
                pipeline.UseAuthorization();
                pipeline.Run(endpoint.RequestDelegate!);
                tools.Add(name, new Tool(id, name, method.ToUpperInvariant(), path, operation, schemas, endpoint, pipeline.Build()));
            }
        }

        if (allowed.Count > 0) throw new InvalidOperationException($"Missing MCP operations: {string.Join(", ", allowed)}.");
    }

    public JsonArray List() => new(tools.Values.OrderBy(t => t.Name, StringComparer.Ordinal)
        .Select(t => t.Description.DeepClone()).ToArray());

    public bool Contains(string name) => tools.ContainsKey(name);

    public async Task<JsonObject> CallAsync(HttpContext http, string name, JsonElement arguments)
    {
        var tool = tools[name];
        if (http.Features.Get<Caller>() is not { IsAgent: true } agent || http.User.Identity?.IsAuthenticated != true)
            return Result("An authenticated agent is required.", true);

        var context = new DefaultHttpContext
        {
            RequestServices = http.RequestServices,
            RequestAborted = http.RequestAborted,
            User = http.User,
        };
        context.SetEndpoint(tool.Endpoint);
        context.Features.Set(agent);
        await using var output = new MemoryStream();
        context.Response.Body = output;

        try
        {
            using var input = tool.Bind(context, arguments);
            await tool.Invoke(context);
        }
        catch (Refusal refusal)
        {
            await Problems.WriteAsync(context, refusal);
        }
        catch (Exception exception) when (exception is BadHttpRequestException or JsonException)
        {
            await Problems.WriteAsync(context, Refusal.Validation("arguments", "The arguments do not match the tool's input schema."));
        }

        var text = output.Length == 0 ? $"HTTP {context.Response.StatusCode}" : Encoding.UTF8.GetString(output.ToArray());
        var result = Result(text, context.Response.StatusCode >= 400);
        if (context.Response.Headers.ETag is { Count: > 0 } etag)
            result["content"]!.AsArray().Add(new JsonObject { ["type"] = "text", ["text"] = $"ETag: {etag}" });
        return result;
    }

    private static JsonObject Result(string text, bool error) => new()
    {
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
        ["isError"] = error,
    };

    private sealed record Parameter(string Location, string WireName, JsonNode Schema, bool Required);

    private sealed class Tool
    {
        private readonly string method;
        private readonly string template;
        private readonly Dictionary<string, Parameter> parameters = new(StringComparer.Ordinal);
        private readonly bool hasBody;

        public string Name { get; }
        public JsonObject Description { get; }
        public RouteEndpoint Endpoint { get; }
        public RequestDelegate Invoke { get; }

        public Tool(string id, string name, string method, string template, JsonNode operation, JsonObject schemas,
            RouteEndpoint endpoint, RequestDelegate invoke)
        {
            Name = name;
            Endpoint = endpoint;
            Invoke = invoke;
            this.method = method;
            this.template = template;

            foreach (var raw in operation["parameters"]?.AsArray() ?? [])
            {
                var wireName = (string)raw!["name"]!;
                var key = JsonNamingPolicy.SnakeCaseLower.ConvertName(wireName.Replace('-', '_'));
                var schema = Expand(raw["schema"]!, schemas);
                if (raw["description"] is { } description) schema["description"] = description.DeepClone();
                parameters.Add(key, new((string)raw["in"]!, wireName, schema, (bool?)raw["required"] == true));
            }

            // These handlers read repeated query values or preconditions directly.
            if (id is "PreviewNext" or "ListEpics")
                parameters.Add("label", new("query", "label", new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                }, false));
            if (id is "ChangeIssue" or "ChangeEpic" or "ChangePage")
                AddHeader("if_match", "If-Match", "The updated_at value from the last read. A concurrent change refuses the write.");
            if (method != "GET")
                AddHeader("idempotency_key", IdempotencyMiddleware.Header, "A unique key for this write. Reuse it with the same arguments when retrying.");

            if (operation["requestBody"]?["content"]?["application/json"]?["schema"] is { } body)
            {
                hasBody = true;
                var shape = Expand(body, schemas);
                foreach (var (field, schema) in shape["properties"]!.AsObject())
                {
                    var key = parameters.ContainsKey(field) ? "new_" + field : field;
                    parameters.Add(key, new("body", field, schema!, shape["required"]?.AsArray().Any(n => (string?)n == field) == true));
                }
            }

            var properties = new JsonObject();
            var required = new JsonArray();
            foreach (var (key, parameter) in parameters)
            {
                properties.Add(key, parameter.Schema.DeepClone());
                if (parameter.Required) required.Add(key);
            }
            var inputSchema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["additionalProperties"] = false };
            if (required.Count > 0) inputSchema["required"] = required;
            Description = new JsonObject
            {
                ["name"] = name,
                ["description"] = (string?)operation["summary"] ?? id switch
                {
                    "ListCycles" => "List the cycles in a project.",
                    "ReadCycle" => "Read a project cycle and its issues.",
                    "CreateCycle" => "Plan a cycle with a name and a date range.",
                    "AssignCycle" => "Assign issues to a cycle or unplan them with a null cycle.",
                    "StartCycle" => "Start a planned cycle.",
                    "FinishCycle" => "Finish a cycle, carrying or unplanning every unfinished issue.",
                    _ => "List the visible workspaces.",
                },
                ["inputSchema"] = inputSchema,
                ["annotations"] = new JsonObject { ["readOnlyHint"] = method == "GET", ["openWorldHint"] = false },
            };
        }

        private void AddHeader(string key, string header, string description) =>
            parameters.Add(key, new("header", header, new JsonObject { ["type"] = "string", ["description"] = description }, false));

        public MemoryStream? Bind(HttpContext http, JsonElement args)
        {
            if (args.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Object))
                throw Refusal.Validation("arguments", "Tool arguments must be an object.");

            var supplied = new HashSet<string>(StringComparer.Ordinal);
            var body = new JsonObject();
            var query = new List<KeyValuePair<string, StringValues>>();
            var path = template;
            if (args.ValueKind == JsonValueKind.Object)
            {
                foreach (var arg in args.EnumerateObject())
                {
                    if (!supplied.Add(arg.Name) || !parameters.TryGetValue(arg.Name, out var param))
                        throw Refusal.Validation(arg.Name, "Unknown or repeated tool argument.");
                    Validate(arg.Name, arg.Value, param.Schema);
                    switch (param.Location)
                    {
                        case "body":
                            body.Add(param.WireName, JsonNode.Parse(arg.Value.GetRawText()));
                            break;
                        case "path":
                            var value = arg.Value.GetString()!;
                            http.Request.RouteValues[param.WireName] = value;
                            path = path.Replace("{" + param.WireName + "}", Uri.EscapeDataString(value), StringComparison.Ordinal);
                            break;
                        case "query":
                            var values = arg.Value.ValueKind == JsonValueKind.Array
                                ? new StringValues(arg.Value.EnumerateArray().Select(Scalar).ToArray())
                                : new StringValues(Scalar(arg.Value));
                            query.Add(new(param.WireName, values));
                            break;
                        case "header":
                            http.Request.Headers[param.WireName] = arg.Value.GetString();
                            break;
                    }
                }
            }

            foreach (var (key, parameter) in parameters)
                if (parameter.Required && !supplied.Contains(key)) throw Refusal.Validation(key, "This argument is required.");

            http.Request.Method = method;
            http.Request.Path = path;
            http.Request.QueryString = QueryString.Create(query);
            if (!hasBody) return null;
            var input = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(body));
            http.Features.Set<IHttpRequestBodyDetectionFeature>(new BodyDetection());
            http.Request.ContentType = "application/json";
            http.Request.ContentLength = input.Length;
            http.Request.Body = input;
            return input;
        }

        private static string Scalar(JsonElement value) =>
            value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
    }

    private sealed class BodyDetection : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    // OpenAPI points into a shared components section. A tool input schema is
    // standalone. Constructor-bound nullable request records list even optional
    // fields as required in that document. Preserve PATCH omission semantics.
    private static JsonNode Expand(JsonNode node, JsonObject schemas)
    {
        if (node is JsonArray array) return new JsonArray(array.Select(n => Expand(n!, schemas)).ToArray());
        if (node is not JsonObject obj) return node.DeepClone();
        if (obj["$ref"] is { } reference)
        {
            var name = ((string)reference!).Split('/')[^1];
            var shape = Expand(schemas[name]!, schemas);
            if (name is "ChangeLabelRequest" or "ChangePageRequest")
            {
                // Both use custom JSON converters. Their wire fields are opaque
                // to the OpenAPI generator.
                var fields = name == "ChangeLabelRequest" ? new[] { "name", "group", "description" } : ["slug", "title", "body"];
                var properties = new JsonObject();
                foreach (var field in fields)
                    properties.Add(field, new JsonObject { ["type"] = new JsonArray("string", "null") });
                shape = new JsonObject { ["type"] = "object", ["properties"] = properties };
            }
            if (shape["properties"] is not null)
            {
                shape["additionalProperties"] = false;
                string[] required = name switch
                {
                    "CreateCycleRequest" => ["name", "start_date", "end_date"],
                    "AssignCycleRequest" => ["cycle", "issues"],
                    "FinishCycleRequest" => ["carry", "unplan"],
                    "CreateIssuesRequest" => ["project", "issues"],
                    "NewIssue" => ["title"],
                    "ChangeIssuesRequest" => ["keys", "changes"],
                    "DeleteIssuesRequest" => ["keys"],
                    "CloseRequest" => ["status"],
                    "CommentRequest" => ["body"],
                    "AskRequest" => ["question"],
                    "AnswerRequest" => ["answer"],
                    "CreateEpicRequest" => ["project", "title"],
                    "CreateLabelRequest" or "PublishReleaseRequest" => ["name"],
                    "CreatePageBody" => ["slug", "title"],
                    "MovePageBody" or "RestorePageBody" => ["path"],
                    _ => [],
                };
                if (required.Length > 0) shape["required"] = JsonSerializer.SerializeToNode(required);
            }
            return shape;
        }

        var expanded = new JsonObject();
        foreach (var (key, value) in obj)
            if (key != "required") expanded.Add(key, value is null ? null : Expand(value, schemas));
        return expanded;
    }

    private static void Validate(string name, JsonElement value, JsonNode schema)
    {
        if (schema["oneOf"] is JsonArray alternatives)
        {
            var choice = alternatives.Single(s => ((string?)s!["type"] == "null") == (value.ValueKind == JsonValueKind.Null));
            Validate(name, value, choice!);
            return;
        }

        var type = value.ValueKind switch
        {
            JsonValueKind.Object => "object",
            JsonValueKind.Array => "array",
            JsonValueKind.String => "string",
            JsonValueKind.Number => "integer",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            _ => "null",
        };
        var allowed = schema["type"] is JsonArray types
            ? types.Any(t => (string?)t == type)
            : (string?)schema["type"] == type;
        if (!allowed || type == "integer" && !value.TryGetInt32(out _))
            throw Refusal.Validation(name, "The argument has the wrong type.");
        if (schema["enum"] is JsonArray choices && !choices.Any(c => (string?)c == value.GetString()))
            throw Refusal.Validation(name, "The value is outside the allowed set.");

        if (type == "array" && schema["items"] is { } item)
            foreach (var child in value.EnumerateArray()) Validate(name, child, item);

        if (type != "object" || schema["properties"] is not JsonObject properties) return;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
        {
            if (!seen.Add(property.Name) || properties[property.Name] is not { } field)
                throw Refusal.Validation(property.Name, "Unknown or repeated field.");
            Validate(property.Name, property.Value, field);
        }
        if (schema["required"] is JsonArray required)
            foreach (var key in required)
                if (!seen.Contains((string)key!)) throw Refusal.Validation((string)key!, "This field is required.");
    }
}
