#if VEKTOR_DESKTOP_HOST
using System.Text;
using System.Text.Json;

namespace Vektor.Desktop.Services.Mcp;

/// <summary>A small, dependency-free MCP stdio subset: lifecycle, ping and tools.</summary>
internal sealed class McpProtocol(Func<string, JsonElement, Task<object>> invoke)
{
    private bool _initialized;
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private const string ProtocolVersion = "2025-06-18";

    internal async Task<string?> HandleAsync(string line)
    {
        JsonElement? id = null;
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("jsonrpc", out var version) || version.ValueKind != JsonValueKind.String || version.GetString() != "2.0" ||
                !root.TryGetProperty("method", out var method) || method.ValueKind != JsonValueKind.String)
                return Error(null, -32600, "Invalid JSON-RPC request.");
            if (root.TryGetProperty("id", out var requestId))
            {
                if (requestId.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
                    return Error(null, -32600, "Invalid request ID.");
                id = requestId.Clone();
            }
            // Notifications never produce responses, including unknown notifications.
            if (id is null) return null;
            var name = method.GetString();
            if (name == "initialize")
            {
                _initialized = true;
                return Result(id, new
                {
                    protocolVersion = ProtocolVersion,
                    capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "vektor-control", version = AppInfo.Version },
                    instructions = "Inspect setup and stage parameter, route, receiver telemetry or sequence drafts in the running Vektor UI. " +
                        "Staging never writes to the controller. Review and apply in Parameters, Router, Hardware > Telemetry or Sequencer. " +
                        "Report stale/disconnected state; never infer motion or readiness from cached values."
                });
            }
            if (name == "ping") return Result(id, new { });
            if (!_initialized) return Error(id, -32000, "Initialize the MCP session first.");
            if (name == "tools/list") return Result(id, new { tools = McpTools.Definitions });
            if (name != "tools/call") return Error(id, -32601, "Method not found.");
            if (!root.TryGetProperty("params", out var parameters) || parameters.ValueKind != JsonValueKind.Object ||
                !parameters.TryGetProperty("name", out var toolName) || toolName.ValueKind != JsonValueKind.String)
                return Error(id, -32602, "tools/call requires a tool name.");
            var tool = toolName.GetString()!;
            if (!McpTools.Names.Contains(tool)) return Error(id, -32602, "Unknown tool.");
            var arguments = parameters.TryGetProperty("arguments", out var supplied) ? supplied.Clone() : JsonSerializer.SerializeToElement(new { });
            try
            {
                if (arguments.ValueKind != JsonValueKind.Object) throw new ArgumentException("Arguments must be an object.");
                var value = await invoke(tool, arguments);
                return Result(id, new { content = new[] { new { type = "text", text = JsonSerializer.Serialize(value, Json) } }, isError = false });
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                return Result(id, new { content = new[] { new { type = "text", text = error.Message } }, isError = true });
            }
        }
        catch (JsonException) { return Error(null, -32700, "Invalid JSON."); }
        catch (Exception error)
        {
            await Console.Error.WriteLineAsync($"MCP request failed: {error.GetType().Name}");
            return Error(id, -32603, "Internal error.");
        }
    }

    private static string Result(JsonElement? id, object result) => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }, Json);
    private static string Error(JsonElement? id, int code, string message) => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code, message } }, Json);

    // Bound untrusted local input before allocating an arbitrarily large line.
    internal static async Task<string?> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        var character = new char[1];
        while (await reader.ReadAsync(character.AsMemory(), cancellationToken) != 0)
        {
            if (character[0] == '\n') return text.ToString().TrimEnd('\r');
            if (text.Length >= 1024 * 1024) throw new IOException("MCP message exceeds 1 MiB.");
            text.Append(character[0]);
        }
        return text.Length == 0 ? null : text.ToString();
    }
}
#endif
