using Factory.Domains;
using System.Text.Json;

namespace Factory.Business;

// Stateless MCP over HTTP. The transport is authenticated by the API middleware.
public sealed class McpGateway(Copilot copilot)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Dictionary<string, string[]> Arguments = new()
    {
        ["project_evaluation_criteria"] = ["kind", "offset", "criterionOffset"],
        ["project_manager_decisions"] = ["runId", "round", "offset", "actionOffset", "reviewOffset"],
        ["ai_routing"] = ["task", "integrationId", "offset", "roleOffset"],
        ["read_artifact"] = ["path"], ["search_project"] = ["query"], ["feature_details"] = ["id"],
        ["compare_version"] = ["revision"], ["version_review"] = ["from", "to", "path", "offset"],
        ["context_budget"] = ["query"], ["semantic_search"] = ["query", "includeSuite"]
    };

    private static object Description(CopilotTool tool)
    {
        if (tool.Id == "ai_usage_insights")
            return new { name = tool.Id, description = tool.Description, inputSchema = Copilot.ToolSchema(tool),
                annotations = new { readOnlyHint = true, destructiveHint = false } };
        var properties = new Dictionary<string, object>();
        var required = new List<string>();
        if (tool.Scope is "project" or "quality")
        {
            properties["projectId"] = new { type = "string", format = "uuid", description = "Project context" };
            required.Add("projectId");
        }
        foreach (var arg in Arguments.GetValueOrDefault(tool.Id) ?? [])
        {
            properties[arg] = new { type = arg is "revision" or "from" or "to" or "offset" or "roleOffset" or "criterionOffset" or "round" or "actionOffset" or "reviewOffset" ? "integer" : arg == "includeSuite" ? "boolean" : "string" };
            if (tool.Id == "version_review" ? arg == "from" :
                tool.Id != "context_budget" && tool.Id != "ai_routing" && tool.Id != "project_evaluation_criteria" && tool.Id != "project_manager_decisions" && arg != "includeSuite") required.Add(arg);
        }
        return new { name = tool.Id, description = tool.Description,
            inputSchema = new { type = "object", properties, required, additionalProperties = false },
            annotations = new { readOnlyHint = true, destructiveHint = false } };
    }

    public async Task<(object? Body, int Status)> Handle(JsonElement request, CancellationToken ct)
    {
        object Error(object? id, int code, string message) => new { jsonrpc = "2.0", id, error = new { code, message } };
        if (request.ValueKind != JsonValueKind.Object || !request.TryGetProperty("jsonrpc", out var version) ||
            version.ValueKind != JsonValueKind.String || version.GetString() != "2.0" || !request.TryGetProperty("method", out var method) || method.ValueKind != JsonValueKind.String)
            return (Error(null, -32600, "Invalid request."), 400);
        var hasId = request.TryGetProperty("id", out var rawId);
        object? id = hasId ? rawId.Clone() : null;
        if (!hasId) return (null, 202);
        object Reply(object result) => new { jsonrpc = "2.0", id, result };
        var parameters = request.TryGetProperty("params", out var p) ? p : default;
        switch (method.GetString())
        {
            case "initialize":
                return (Reply(new { protocolVersion = "2025-03-26", capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "software-factory", version = "1.0" } }), 200);
            case "ping": return (Reply(new { }), 200);
            case "tools/list":
                return (Reply(new { tools = (await copilot.ReadTools(ct)).Select(Description).ToArray() }), 200);
            case "tools/call":
                if (parameters.ValueKind != JsonValueKind.Object || !parameters.TryGetProperty("name", out var name) ||
                    name.ValueKind != JsonValueKind.String)
                    return (Error(id, -32602, "A tool name is required."), 200);
                var args = parameters.TryGetProperty("arguments", out var a) ? a : JsonSerializer.SerializeToElement(new { }, Json);
                if (args.ValueKind != JsonValueKind.Object) return (Error(id, -32602, "Invalid arguments."), 200);
                Guid? project = null;
                if (args.TryGetProperty("projectId", out var projectId))
                {
                    if (projectId.ValueKind != JsonValueKind.String || !Guid.TryParse(projectId.GetString(), out var parsed))
                        return (Error(id, -32602, "Invalid projectId."), 200);
                    project = parsed;
                    // Project scope belongs to the transport and is not a tool argument.
                    if (args.EnumerateObject().Select(p => p.Name).Distinct().Count() != args.EnumerateObject().Count())
                        return (Error(id, -32602, "Duplicate arguments."), 200);
                    args = JsonSerializer.SerializeToElement(args.EnumerateObject().Where(p => p.Name != "projectId")
                        .ToDictionary(p => p.Name, p => p.Value), Json);
                }
                try
                {
                    var text = await copilot.ReadTool(name.GetString()!, project, args, ct);
                    return (Reply(new { content = new[] { new { type = "text", text } }, isError = false }), 200);
                }
                catch (Exception ex) when (ex is DomainException or KeyNotFoundException)
                {
                    return (Reply(new { content = new[] { new { type = "text", text = ex.Message } }, isError = true }), 200);
                }
            default: return (Error(id, -32601, "Method not found."), 200);
        }
    }
}
