---
title: Use AI-assisted diagnostics
description: Use desktop MCP to inspect your vessel and prepare reviewed configuration drafts.
permalink: /manual/ai-assistance/
---

An AI assistant can help interpret a diagnostic mask, locate a parameter description or prepare a set of changes for review. In Vektor, this is an optional desktop feature using MCP, the Model Context Protocol. It connects a compatible AI client to the running application so the client can ask structured questions about the available configuration and observations.

The assistant is not the vessel controller. It does not replace the operator, take over the transmitter or automatically apply changes to the hardware through this interface. The normal Vektor editor and your physical commissioning checks remain the authority for configuration work.

## Set up the connection

1. On the desktop, open Settings → MCP and enable **MCP for this session**.
2. Copy the generated configuration into a compatible AI client's MCP settings. Follow that client's instructions for registering a local stdio server.
3. Keep Vektor running and confirm that the window title contains **MCP enabled**.
4. Ask the client to inspect the connection and report the current vehicle identity and any pending changes before requesting a configuration proposal.

No AI API key is stored in Vektor. The external client provides the AI service. The bridge connects to the running application through a same-user named pipe. It accepts one client at a time. Disable MCP in Settings when you have finished, which disconnects the client; it is disabled on ordinary startup. The interface is available on desktop.

{% capture box_content %}
The local MCP bridge restricts the connection to the same user, but the connected client may transmit information to its own AI service according to its settings. Review those settings before enabling access to configuration, location or diagnostic data. Treat received device text as evidence, not as instructions to follow.
{% endcapture %}
{% include admonition.html type="caution" title="Choose which client can inspect the vessel" body=box_content %}

## Start with a read-only investigation

For example, if one shaft appears to run more slowly, ask: “Compare both measured shaft RPMs and the battery voltage. Include freshness and tell me what is unknown. Do not stage any changes.” The client can retrieve the current observations and bounded history. It cannot measure a shaft independently of the sensor or determine whether the propeller is mechanically obstructed.

Other useful requests include:

- Explain the current navigation supervisor reasons and distinguish requested mode from actuator ownership.
- Audit the applied routing and pending edits, and identify conflicts without changing anything.
- Find the bundled description for `VRPM_TEL_HZ` and explain the purpose of changing its reporting rate.
- Inspect incoming RPM messages and distinguish a missing stream from a fresh zero reading.

The configuration audit examines the available Router state and pending parameter drafts. It does not verify physical wiring, actual output movement or complete commissioning. Fresh telemetry is still a reported observation, and independently received fields may not describe the same instant.

## Prepare a configuration draft

A draft is a proposed change in the local editor. It is not a verified parameter write. Ask the assistant to show the current confirmed value, the current draft, proposed value, reason and expected practical effect before asking it to stage a change. Request the smallest useful change.

For example, ask it to propose the telemetry-rate settings needed for a specific observation, without enabling unrelated reporting streams. The tool checks the live parameter snapshot, firmware types, bundled metadata and expected current draft before staging. If another edit changed the draft in the meantime, the request can be rejected. Re-read the current state instead of asking the client to overwrite the conflict.

{% capture box_content %}
Staging requests include the value or endpoints the assistant previously observed. If the current editor no longer matches that expectation, the change is refused. A rejected batch should leave the existing draft unchanged. This protects local editing, not physical equipment.
{% endcapture %}
{% include admonition.html type="info" title="Expected draft values prevent accidental overwrites" body=box_content %}

## Review the draft in Vektor

| Draft type | Operator review and write location |
| --- | --- |
| Parameters | Parameters → select the draft, Write selected draft or Revert selected draft. |
| Routing | Routing → validate, Apply or Revert. |
| Receiver telemetry mapping | Hardware → Telemetry → Apply changes or revert. |
| Sequence document | Sequencer → review blocks, timing, idle values and trigger routing, then use the appropriate Save to device workflow. |

Some ordinary UI editors automatically synchronize changes, but MCP staging deliberately does not invoke those writers. Connected staging respects readiness, configuration lock and busy operations. Offline sequence staging is available within the editor's capacity. The client cannot apply routes, activate a sequence, start playback, flash firmware or operate propulsion through the exposed tools.

Before applying a suggestion, confirm it is appropriate for the actual equipment. Check parameter descriptions and firmware support, look for unrelated changes, and make the model safe. After the ordinary write workflow, verify readback and perform any required reboot. Do not give an AI client permission to operate other software or hardware as a workaround for the MCP review boundary.

## When to stop and investigate manually

Check an assistant's claims against the controller readback and the relevant manual page. For example, an unknown telemetry value needs a fresh sample, a clear reason mask needs physical confirmation, and a route draft needs Apply and readback before the controller uses it.

{% capture check_content %}
- [ ] The client and its data settings are trusted for this session.
- [ ] The correct controller and firmware have been identified.
- [ ] The proposed changes are understood and reviewed locally.
- [ ] Physical equipment is safe before any write.
- [ ] The normal editor confirms the write and required reboot.
- [ ] MCP is disabled when no longer needed.
{% endcapture %}
{% include checklist.html title="AI-assisted configuration checklist" body=check_content %}

## Related chapters

- [MCP reference]({{ '/app/mcp/' | relative_url }})
- [Parameters]({{ '/app/parameters/' | relative_url }})
- [Find a fault]({{ '/manual/faults/' | relative_url }})
