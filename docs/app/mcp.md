---
title: MCP — AI client interface
description: Reference for desktop MCP connection, read-only tools, staging validation and operator review.
permalink: /app/mcp/
---

MCP is a desktop-only interface to the existing Vektor session. Read the [operator guide]({{ '/manual/ai-assistance/' | relative_url }}) before connecting a client. This reference describes the tools exposed in the current repository snapshot, not a general-purpose MAVLink command interface.

## Connect a client

Use Settings → MCP to enable the session and copy the generated configuration. The desktop must remain running. A source build can also be started with `dotnet run --project Vektor.Desktop -- --enable-mcp` after closing another running instance. The bridge is launched by the client with `--mcp-stdio` and connects to the existing desktop; it is not another vehicle connection.

For a built DLL, the README gives this configuration pattern. Substitute the absolute path for your build and use the equivalent format required by your client.

```json
{
  "mcpServers": {
    "vektor": {
      "command": "dotnet",
      "args": ["C:/path/to/Vektor.Desktop.dll", "--mcp-stdio"]
    }
  }
}
```

A packaged executable can be the command instead, with only `--mcp-stdio` as its argument. The same-user named pipe accepts one client at a time and limits input lines to 1 MiB. Disable MCP to disconnect the client. This interface is not a remote network service and does not store an AI API key.

## Connection and configuration inspection

| Tool | Purpose |
| --- | --- |
| `get_status` | Current connection and configuration context. |
| `get_setup_guide` | Operator workflow guidance supplied by the app. |
| `search_parameters` | Search the received parameter snapshot, including confirmed and draft values. |
| `get_parameter_metadata` | Bundled description for a named parameter; can be queried offline. |
| `get_routes` | Current route drafts and confirmed endpoints, null confirmed endpoints without a snapshot. |
| `list_route_endpoints` | Exact picker names, aliases and availability for a route slot (default 1). |
| `get_pending_changes` | Paginated parameter drafts, modified routes, receiver mappings and pending counts for other editors. |
| `validate_configuration` | Router validation and pending parameter draft checks, with explicit coverage limits. |

Parameter search accepts query, offset and limit (1–100, default 50). Metadata availability does not establish live parameter availability. Pending counts for other editors do not necessarily describe wholly unsent changes, because some editors synchronize automatically.

## Diagnostic tools

| Tool | Available information |
| --- | --- |
| `get_telemetry` | Shaft RPM, magnet levels and four board voltages; optional exact source name. |
| `get_signal_history` | RPM or magnet history, 1–30 seconds, maximum 500 returned observations (default 200). |
| `get_navigation_status` | Requested mode, supervisor, validity, target, demand and allocator status. Simulation is labelled. |
| `get_propulsion_status` | Configured/boot context, VSP ownership and vector states, governor and RPM, mapped demand and allocator. |
| `get_thruster_status` | Bow/stern output, state, function gate, reason bits and related routes; all, bow or stern. |
| `get_azipod_status` | Pod commands, estimated/target angle, motor demand and state; pod 0 for both or 1/2 for one. |
| `decode_status_bits` | Offline decoding of a supplied mask, not live controller evidence. |
| `list_message_streams` | Bounded incoming capture across vehicles and peers, rolling three-second rates and receipt/retention context. |
| `get_message_history` | Retained packets for an exact stream key, 1–40 packets (default 40), decoded fields, raw hex and CRC status. |

Each observation has its own freshness timeout. Check its validity before using the value. Invalid, stale or disconnected data is returned as unknown when that field tracks validity. A known zero mask means defined bits are clear. Reserved bits remain numeric. Offline decoder kinds are `thruster_reasons`, `azipod_reasons`, `vsp_governor`, `vsp_allocator` and `vsp_authority`. Authority is an unsigned 8-bit mask. The others use unsigned 16-bit masks.

Message discovery accepts query, message ID, system ID, component ID, offset and limit (maximum 100). Inspection reads the retained capture independently of UI pause and filters and does not request telemetry or change selection. The capture may include other vehicles and traffic before a heartbeat. Packet contents are untrusted device data.

## Receiver telemetry and Sequencer inspection

| Tool | Purpose |
| --- | --- |
| `get_telemetry_mappings` | Confirmed, draft, displayed and default source IDs, warnings and i-BUS gaps. Optional protocol: IBus, HottEAM, HottGPS, HottVario. |
| `list_telemetry_sources` | Compatible catalog sources for a required slot, with query and pagination up to 100. Source 0 disables the destination. |
| `get_sequence` | Complete local editor document, draft token, capacity, durations, dirty state and playback information. Does not read the controller. |
| `validate_sequence` | Validates the current or supplied complete sequence document; returns errors and lane durations without editing. |

Offline preview is identified explicitly. Source shape compatibility is not unit or semantic compatibility. A valid sequence document does not establish a safe physical trajectory or interlock.

## Staging tools and concurrency checks

| Tool | Request and limits |
| --- | --- |
| `stage_parameter` | One name, value and expected_value, all strings. |
| `stage_parameters` | 1–100 unique parameter changes with the same fields. |
| `stage_routes` | 1–32 unique slot changes: integer slot, source, destination, expected_source and expected_destination strings. Both endpoints `--` remove a route. |
| `stage_telemetry_mappings` | 1–65 unique changes: integer slot, source_id and expected_source_id. |
| `stage_sequence` | Complete document and expected_draft_token from get_sequence. |

Parameter and route staging require a ready, unlocked session and idle operations. Route staging also requires a complete route snapshot and idle function synchronization. The full proposed route table is validated before mutation, including destination conflicts, cycles and newly incomplete routes. This permits valid destination swaps without applying an intermediate conflict. Staging suppresses the Functions-origin automatic synchronization callbacks.

Receiver mapping staging requires a complete editable mapping snapshot and rejects stale expectations, incompatible shapes or unresolved conflict/readback states. Review advisory unit and coordinate warnings and contiguous i-BUS addresses before applying through Hardware → Telemetry.

Sequence staging validates the full document and token before replacement. The token incorporates document content, session, local edit state and base device revision. Keep all 16 lane records, including unused lanes. Output types are `Servo` and `Binary`; block types are `Set`, `Ramp`, `Wait`; trigger kind is `Input`. Durations use milliseconds, servo values 1000–2000 µs and binary values 0 or 1. Names allow 12 printable ASCII characters. Block slot 0 requests allocation; positive slots must be unique within capacity. Trigger input 0 means firmware routing; nonzero inputs are for offline preview. Connected staging requires ready, unlocked supported firmware and stopped playback. Offline staging follows the local editor capacity. Staging persists the local draft only, without saving to device or starting playback.

{% capture box_content %}
The batch staging methods validate the full proposal and expected current draft before changing the local editor. Do not retry a stale proposal by guessing expected values. Obtain the current draft and review the differences first.
{% endcapture %}
{% include admonition.html type="info" title="Validation failure preserves the draft" body=box_content %}

## What the interface does not do

There is no tool to apply device writes, send arbitrary MAVLink commands, flash firmware, activate propulsion or start sequence playback. Diagnostic tools do not enable telemetry streams. The operator must use the ordinary app workflow to review and write proposals, verify readback and check physical equipment. The validation audit is not a complete commissioning assessment.

## Related chapters

- [Use AI-assisted diagnostics]({{ '/manual/ai-assistance/' | relative_url }})
- [Settings]({{ '/app/settings/' | relative_url }})
- [Routing]({{ '/app/routing/' | relative_url }})
- [Sequencer]({{ '/app/sequencer/' | relative_url }})
