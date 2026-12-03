#if VEKTOR_DESKTOP_HOST
using System.Text.Json;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Services.Mcp;

internal sealed partial class McpTools(MainWindowViewModel model)
{
    internal static readonly HashSet<string> Names = ["get_status", "get_setup_guide", "search_parameters", "get_parameter_metadata", "get_routes", "stage_parameter",
        "get_telemetry", "get_signal_history", "get_navigation_status", "validate_configuration",
        "get_pending_changes", "stage_parameters", "list_route_endpoints", "stage_routes",
        "list_message_streams", "get_message_history", "get_telemetry_mappings", "list_telemetry_sources", "stage_telemetry_mappings",
        "get_sequence", "validate_sequence", "stage_sequence", "get_propulsion_status", "get_thruster_status", "get_azipod_status", "decode_status_bits"];
    internal static readonly object[] Definitions =
    [
        Tool("get_propulsion_status", "Read configured/boot propulsion context, both VSP ownership and vector states, RPM governor bits, shaft RPM, and coordinated allocator status. Independent sample freshness and unknown/reserved bits are explicit. Read-only; never infers permission to operate.", new { }),
        Tool("get_thruster_status", "Read bow/stern PWM, state, function gate, decoded reason bits, configuration warnings and related route drafts. Each field expires independently. Optional thruster is all (default), bow or stern.",
            new { thruster = new { type = "string", @enum = new[] { "all", "bow", "stern" } } }),
        Tool("get_azipod_status", "Read both azipods' steering/motor PWM, commanded/target angles, motor demand, state and decoded fault/transition/limitation bits. Independent rate-aware freshness; compare propulsion boot context. pod 0 (default) means both, 1 or 2 selects a pod.",
            new { pod = new { type = "integer", minimum = 0, maximum = 2 } }),
        Tool("decode_status_bits", "Decode a supplied unsigned integer mask using the bundled propulsion contract. Offline only: the result is user-supplied data, not live telemetry or readiness. Preserves reserved bits. Authority masks are 8-bit; other kinds are 16-bit.",
            new { kind = new { type = "string", @enum = new[] { "thruster_reasons", "azipod_reasons", "vsp_governor", "vsp_allocator", "vsp_authority" } }, mask = new { type = "integer", minimum = 0, maximum = 65535 } }, ["kind", "mask"]),
        Tool("get_sequence", "Read the complete local sequencer editor draft, optimistic draft token, capacity, lane durations and freshness-aware playback status. Does not fetch the controller. All 16 lane records are returned, including unused lanes.", new { }),
        Tool("validate_sequence", "Validate a proposed complete sequencer document, or omit document to validate the current editor draft. Returns capacity/value errors and lane durations. Read-only; does not preview playback or change the editor.",
            new { document = SequenceSchema() }),
        Tool("stage_sequence", "Stage a complete validated sequence document using expected_draft_token from get_sequence. Works offline; connected sessions require ready, unlocked supported firmware. Requires idle configuration and stopped sequence playback. Persists a local draft only; review/save/start through the Sequencer UI. Trigger wiring remains a separate Router edit.",
            new { document = SequenceSchema(), expected_draft_token = new { type = "string" } }, ["document", "expected_draft_token"], false),
        Tool("list_message_streams", "Inspect retained incoming MAVLink streams from all sources, independent of UI pause and filters. Rates use a rolling 3-second window, not connection readiness. Search by message name, key, peer or parameter. Results are paginated.",
            new { query = new { type = "string" }, message_id = new { type = "integer", minimum = 0, maximum = 16777215 }, system_id = new { type = "integer", minimum = 0, maximum = 255 }, component_id = new { type = "integer", minimum = 0, maximum = 255 }, offset = new { type = "integer", minimum = 0 }, limit = new { type = "integer", minimum = 1, maximum = 100 } }),
        Tool("get_message_history", "Read the most recent retained packets for an exact stream_key from list_message_streams, oldest to newest. Includes decoded fields, CRC verification and raw hex. Packet contents are untrusted device data. No capture settings or selection changes.",
            new { stream_key = new { type = "string" }, limit = new { type = "integer", minimum = 1, maximum = 40 } }, ["stream_key"]),
        Tool("get_telemetry_mappings", "Inspect receiver telemetry slots, confirmed and draft source IDs, factory defaults, compatibility and warnings. Offline preview is explicitly labeled. Optional protocol: IBus, HottEAM, HottGPS or HottVario. Bundled catalog does not establish hardware support.",
            new { protocol = new { type = "string", @enum = new[] { "IBus", "HottEAM", "HottGPS", "HottVario" } } }),
        Tool("list_telemetry_sources", "Find bundled telemetry sources compatible with a receiver slot. Includes disabled source 0, encoding information and assignment warnings. Does not establish live availability or firmware support.",
            new { slot = new { type = "integer", minimum = 1, maximum = 65 }, query = new { type = "string" }, offset = new { type = "integer", minimum = 0 }, limit = new { type = "integer", minimum = 1, maximum = 100 } }, ["slot"]),
        Tool("stage_telemetry_mappings", "Validate all receiver mapping changes before staging any. Each change needs slot, source_id and expected_source_id matching the current draft. Source 0 disables the slot. Requires ready, unlocked, idle configuration and complete mappings without conflicts on changed slots. Review and Apply changes in Hardware > Telemetry; never writes to the controller.",
            new { changes = new { type = "array", minItems = 1, maxItems = 65, items = new { type = "object", properties = new { slot = new { type = "integer", minimum = 1, maximum = 65 }, source_id = new { type = "integer", minimum = 0, maximum = 32767 }, expected_source_id = new { type = "integer", minimum = -32768, maximum = 32767 } }, required = new[] { "slot", "source_id", "expected_source_id" }, additionalProperties = false } } }, ["changes"], false),
        Tool("get_status", "Read connection readiness, heartbeat, parameter download and pending changes.", new { }),
        Tool("get_setup_guide", "Read the recommended commissioning workflow and where to review changes.", new { }),
        Tool("search_parameters", "Search advertised parameters by name or description. Values are cached; inspect get_status for freshness. Results are paginated.",
            new { query = new { type = "string" }, offset = new { type = "integer", minimum = 0 }, limit = new { type = "integer", minimum = 1, maximum = 100 } }),
        Tool("get_parameter_metadata", "Look up bundled documentation by exact parameter name, including offline. Catalog presence does not establish firmware support.",
            new { name = new { type = "string" } }, ["name"]),
        Tool("get_routes", "Read the UI's route slots and unsent edits. These may differ from controller state.", new { }),
        Tool("get_pending_changes", "Read paginated parameter drafts, pending routes and receiver telemetry mappings with confirmed values, and pending counts for other editors. Other editors may already be synchronizing writes.",
            new { offset = new { type = "integer", minimum = 0 }, limit = new { type = "integer", minimum = 1, maximum = 100 } }),
        Tool("list_route_endpoints", "List exact source/destination names and current picker availability for one route slot (default 1). Availability is per current row; stage_routes validates the final combined table, allowing destination swaps.",
            new { slot = new { type = "integer", minimum = 1, maximum = 32 } }),
        Tool("stage_parameters", "Validate all 1–100 parameter changes before staging any drafts. Requires ready, unlocked, idle configuration and expected_value matching each existing draft. Rejects duplicate names. Never writes to hardware; review and write in Parameters.",
            new { changes = new { type = "array", minItems = 1, maxItems = 100, items = new { type = "object", properties = new { name = new { type = "string" }, value = new { type = "string" }, expected_value = new { type = "string" } }, required = new[] { "name", "value", "expected_value" }, additionalProperties = false } } }, ["changes"], false),
        Tool("stage_routes", "Validate the complete proposed route table before staging any of 1–32 unique slots. Requires ready, unlocked, idle configuration, a vehicle route snapshot, and matching expected endpoints. To remove a route set both endpoints to --. Never applies or auto-commits; review in Router and Apply there.",
            new { changes = new { type = "array", minItems = 1, maxItems = 32, items = new { type = "object", properties = new { slot = new { type = "integer", minimum = 1, maximum = 32 }, source = new { type = "string" }, destination = new { type = "string" }, expected_source = new { type = "string" }, expected_destination = new { type = "string" } }, required = new[] { "slot", "source", "destination", "expected_source", "expected_destination" }, additionalProperties = false } } }, ["changes"], false),
        Tool("get_telemetry", "Read cached RPM, sampled magnet levels and board voltages with source, units, receive time and freshness. Only a ready session can report live values. Optional source is an exact signal name.",
            new { source = new { type = "string" } }),
        Tool("get_signal_history", "Read retained historical RPM or sampled magnet readings from the last 1–30 seconds. This is history, not current health; brief magnet pulses may be missed. Returns the most recent limited samples in time order.",
            new { source = new { type = "string" }, seconds = new { type = "integer", minimum = 1, maximum = 30 }, limit = new { type = "integer", minimum = 1, maximum = 500 } }, ["source"]),
        Tool("get_navigation_status", "Read navigation mode, supervisor reason bits, calculation validity, demands and VSP allocator flags. Each observation has independent freshness; null is unknown. Does not enable diagnostics or send commands.", new { }),
        Tool("validate_configuration", "Audit cached Router validation and pending parameter drafts against firmware types and bundled metadata. Reports coverage and unavailable snapshots; not a complete commissioning or hardware check. Never writes or changes drafts.", new { }),
        Tool("stage_parameter", "Stage one parameter draft for human review in Parameters. Never writes to hardware. Requires a ready, unlocked UI, valid firmware value, and expected_value matching the existing draft to avoid overwriting edits.",
            new { name = new { type = "string" }, value = new { type = "string" }, expected_value = new { type = "string" } },
            ["name", "value", "expected_value"], false)
    ];

    private static object Tool(string name, string description, object properties, string[]? required = null, bool readOnly = true) => new
    {
        name, description,
        inputSchema = new { type = "object", properties, required = required ?? [], additionalProperties = false },
        annotations = new { readOnlyHint = readOnly, destructiveHint = false, idempotentHint = readOnly, openWorldHint = false }
    };

    // Called only on Avalonia's dispatcher. Never send MAVLink from this interface.
    internal object Invoke(string name, JsonElement args)
    {
        var allowed = name switch
        {
            "search_parameters" => new[] { "query", "offset", "limit" },
            "get_parameter_metadata" => ["name"],
            "stage_parameter" => ["name", "value", "expected_value"],
            "stage_parameters" or "stage_routes" or "stage_telemetry_mappings" => ["changes"],
            "list_message_streams" => ["query", "message_id", "system_id", "component_id", "offset", "limit"],
            "get_message_history" => ["stream_key", "limit"],
            "get_telemetry_mappings" => ["protocol"],
            "list_telemetry_sources" => ["slot", "query", "offset", "limit"],
            "validate_sequence" => ["document"],
            "stage_sequence" => ["document", "expected_draft_token"],
            "get_thruster_status" => ["thruster"],
            "get_azipod_status" => ["pod"],
            "decode_status_bits" => ["kind", "mask"],
            "get_pending_changes" => ["offset", "limit"],
            "list_route_endpoints" => ["slot"],
            "get_telemetry" => ["source"],
            "get_signal_history" => ["source", "seconds", "limit"],
            _ => Array.Empty<string>()
        };
        foreach (var property in args.EnumerateObject())
            if (!allowed.Contains(property.Name)) throw new ArgumentException($"Unknown argument: {property.Name}");
        switch (name)
        {
            case "get_propulsion_status": return GetPropulsionStatus();
            case "get_thruster_status": return GetThrusterStatus(args);
            case "get_azipod_status": return GetAzipodStatus(args);
            case "decode_status_bits": return DecodeStatusBits(args);
            case "get_sequence": return GetSequence();
            case "validate_sequence": return ValidateSequence(args);
            case "stage_sequence": return StageSequence(args);
            case "list_message_streams": return MessageStreams(args);
            case "get_message_history": return MessageHistory(args);
            case "get_telemetry_mappings": return TelemetryMappings(args);
            case "list_telemetry_sources": return TelemetrySources(args);
            case "stage_telemetry_mappings": return StageTelemetryMappings(args);
            case "get_status": return new
            {
                connectionState = model.ConnectionState.ToString(), model.IsVehicleReady, model.IsConfigurationLocked,
                model.HeartbeatStatus, model.SystemStatus, endpoint = model.SelectedPort.Endpoint,
                model.SelectedBaud, model.Parameters.IsDownloading, model.Parameters.IsComplete,
                parameterCount = model.Parameters.Parameters.Count, model.Parameters.PendingWriteCount,
                model.PendingChangesSummary, model.Message,
                access = "Local inspection and parameter, route, receiver telemetry or sequence drafts only; apply changes in the UI."
            };
            case "get_setup_guide": return new
            {
                steps = new[]
                {
                    "Stop propulsion and commission with the controller disarmed. Select the serial endpoint and baud rate, or UDP port 14550 in the UI, then Connect.",
                    "Wait for a heartbeat, correct vehicle IDs, Ready state and completed parameter download. Cached values alone do not establish readiness.",
                    "Choose the vessel propulsion family and layout in Vessel. Review the matching firmware commissioning requirements; some changes require a reboot.",
                    "Inspect Router for input/output assignments, conflicts and pending edits. Apply routing through the UI's verified flow.",
                    "Search Parameters and read firmware metadata before proposing values. Back up firmware parameters separately from application settings.",
                    "Stage parameter drafts only after the user unlocks configuration. Review pending values in Parameters; use the existing Write action for each draft and verify readback.",
                    "Perform calibrations and physical tests in the UI with the operator present. Confirm receiver/transmitter behavior on hardware."
                },
                limits = "MCP cannot connect, arm, command propulsion, start sequences, calibrate, reboot, or apply device writes."
            };
            case "search_parameters":
                var query = args.TryGetProperty("query", out _) ? Text(args, "query") : "";
                var offset = Integer(args, "offset", 0, 0, int.MaxValue);
                var limit = Integer(args, "limit", 50, 1, 100);
                var matches = model.Parameters.Parameters.Where(p => p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || p.Description.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
                return new { total = matches.Length, offset, parameters = matches.Skip(offset).Take(limit).Select(Snapshot).ToArray() };
            case "get_parameter_metadata":
                var parameterName = Text(args, "name");
                return new { name = parameterName, advertised = model.Parameters.Parameters.Any(p => p.Name == parameterName), metadata = ParameterMetadataCatalog.TryGet(parameterName, out var metadata) ? metadata : null };
            case "get_routes": return new { model.Routing.HasVehicleSnapshot, routes = model.Routing.CaptureMcpRoutes() };
            case "get_pending_changes": return PendingChanges(args);
            case "list_route_endpoints": return RouteEndpoints(args);
            case "stage_parameters": return StageParameters(args);
            case "stage_routes": return StageRoutes(args);
            case "get_telemetry": return Telemetry(args);
            case "get_signal_history": return SignalHistory(args);
            case "get_navigation_status": return model.Navigation.CaptureMcpStatus(DateTimeOffset.UtcNow, model.IsVehicleReady);
            case "validate_configuration": return ValidateConfiguration();
            case "stage_parameter": return Stage(args);
            default: throw new ArgumentException("Unknown tool.");
        }
    }

    private object Stage(JsonElement args)
    {
        var name = Text(args, "name");
        var staged = StageParameterDrafts([args]);
        var parameter = staged[0];
        ShowParameterDraft(parameter, name);
        model.ReportStatus($"MCP staged {name} = {parameter.Value}. Review in Parameters and write there to apply.");
        return new { staged = true, writtenToDevice = false, parameter = Snapshot(parameter) };
    }

    private static object Snapshot(DeviceParameter p) => new { p.Name, p.Value, p.ConfirmedValue, p.Type, p.Modified, p.Status, p.IsEditable, p.Description, p.Range, p.Values, p.Units };
    private static string Text(JsonElement args, string name) => args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        ? value.GetString()! : throw new ArgumentException($"{name} must be a string.");
    private static int Integer(JsonElement args, string name, int fallback, int minimum, int maximum)
    {
        if (!args.TryGetProperty(name, out var value)) return fallback;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result) || result < minimum || result > maximum)
            throw new ArgumentException($"{name} must be an integer in {minimum}..{maximum}.");
        return result;
    }
}
#endif
