---
title: Routing
description: Reference for the route table, graph, endpoint families, validation and verified route application.
permalink: /app/routing/
---

The **Routing** workspace manages the connections between the different parts of the Vektor control system. Its central role is the main difference from common ArduPilot configuration workflows. Instead of only assigning predefined functions to output channels, you can explicitly connect radio channels, component inputs, calculated outputs, functions and supported sequencer endpoints.

For a practical introduction, see [Choose what each control does]({{ '/manual/routing/' | relative_url }}). This reference explains the workspace in detail.

## Workspace availability

The route Table and Graph are populated after the connected controller has supplied its complete parameter snapshot. Commissioning guidance can be available before then. If the workspace is waiting for vehicle routing, connect and allow synchronization to finish. A configuration lock, another configuration operation or an unavailable session can prevent editing or applying changes.

The app keeps the last accepted device configuration separately from the editable route table. Ordinary edits affect the local draft. Both visual representations update together, but neither proves that the edited route is active on the controller.

{% capture note %}
There is a specific exception for assigning an input from the Functions workspace. That workflow can automatically synchronize a function's input route. Ordinary changes made directly in Routing still use Apply Changes. See [Functions]({{ '/app/functions/' | relative_url }}) for details.
{% endcapture %}
{% include admonition.html type="note" title="Two editing workflows" body=note %}

## Table

The Table is a precise list of the 32 firmware route slots. Depending on the Router presentation preferences, empty slots may be hidden. Select **+ Add route** to reserve a free slot when this presentation is active.

| Column | Meaning |
| --- | --- |
| RT | Stable slot number from 1 to 32. It corresponds to the number in the route parameter pair. |
| Source | Endpoint providing the signal. Choose from the available sources. |
| Arrow | Direction of the connection, from source to destination. |
| Destination | Endpoint that receives the signal. An unavailable choice may indicate an existing assignment or an incompatible component connection. |
| Status | Structural validation and synchronization information. Inspect the tooltip or status detail when a row is marked as problematic. |

A complete route contains two selected endpoints. Setting both to `--` clears the route without changing the numbers of other slots. A newly added empty row is a draft reservation. A modified row missing an endpoint is incomplete and must be completed or cleared before applying the configuration.

The slot count is a capacity limit, not a count of physical outputs. A component-mediated signal path often uses several slots, because each component input and output connection is separate.

### Identifying inputs by movement

{% capture warning %}
Changing a transmitter control to identify an input can affect equipment through the currently applied routes. Keep propulsion and mechanisms safely isolated during identification and routing edits.
{% endcapture %}
{% include admonition.html type="caution" title="Identifying a channel can command equipment" body=warning %}

In Advanced mode, the source drop-down can identify RC movement from current telemetry. Open the source selector, then move one transmitter control at a time. The movement must be sufficiently distinct from that of the other candidate channels. The selection can be ambiguous if the transmitter mixes several channels or if telemetry is missing. Confirm the selected RC channel against the Hardware input monitor instead of relying solely on automatic identification.



## Graph

The Graph presents the same route slots as connections between component blocks. A block groups related inputs and outputs. A pin is a particular endpoint on a block, not necessarily a physical electrical connector.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-routing-graph.png' | relative_url }}"><img src="{{ '/assets/images/live-routing-graph.png' | relative_url }}" alt="Routing graph showing RC inputs, VSP components and PWM outputs joined by route lines" width="1480" height="870" loading="lazy"></a>
  <figcaption>The graph shows routes read from one bench controller. Follow the connected pins from source to destination to trace a signal.</figcaption>
</figure>

| Gesture or control | Action |
| --- | --- |
| Mouse wheel | Zoom the graph. |
| Right-drag | Pan the graph. |
| Drag a node | Arrange the presentation to make connections easier to follow. |
| Drag between compatible pins | Create a connection from a source to a destination. |
| Disconnect a connection | Remove its corresponding route from the draft. |
| Auto arrange | Restore an automatically arranged node layout. |

Graph connections use free route slots. They must connect a source to a destination, and cannot use a destination that already has a producer. The same validation rules apply to the graph and the table. If a desired connection is not possible, inspect the table for incomplete slots, unavailable endpoints or existing assignments.

Moving a node, zooming or using Auto arrange does not affect the control system. These actions change only the graph presentation. Creating or disconnecting an actual connection changes the route draft.

The graph can show live values when enabled in the Router preferences. An input pin represents the destination of a route and an output pin represents a possible source. A graph may contain both active and dormant connections. Follow the endpoint labels and inspect the route status before drawing conclusions about the operating signal path.

## Endpoint reference

Endpoint names describe the role of the signal, not the numerical parameter encoding. The following families are represented in the route catalog. The controller's capabilities, running propulsion layout and supported sequencer lane count determine which endpoints are available or operational.

| Family | Sources | Destinations |
| --- | --- | --- |
| Receiver | `RC1`–`RC18` | None |
| PWM | None | `PWM1`–`PWM32` |
| VSP 1 and 2 | `VSP1.OUT1`, `VSP1.OUT2`, `VSP1.RPM_OUT` (and VSP2 equivalents) | `VSP1.IN1`, `VSP1.IN2`, `VSP1.RPM_IN` (and VSP2 equivalents) |
| Bow thruster | `THRBOW.OUT` | `THRBOW.IN` |
| Stern thruster | `THRSTN.OUT` | `THRSTN.IN` |
| Azipods 1 and 2 | `AZI1.AZ_OUT`, `AZI1.MOT_OUT` (and AZI2 equivalents) | `AZI1.X_IN`, `AZI1.Y_IN` (and AZI2 equivalents) |
| Functions | None | `FUNC1.IN`–`FUNC10.IN` |
| Sequencer | `SEQn.OUT` | `SEQn.TRIGGER`, `SEQ.TRIGGER` (shared) |

`RPM_IN` and `RPM_OUT` are the drive's command connections, not the physical RPM sensor measurement. Their names describe the purpose of the control signals. Likewise, an azipod's `AZ_OUT` is a steering command and `MOT_OUT` a motor command. The displayed value does not measure actual actuator travel.

The Sequencer endpoint range supports up to 16 lanes in the parameter catalog. The actual firmware build can offer fewer lanes. Use the lane count reported by the connected device. The shared trigger is a separate destination from each independent lane trigger.

{% capture advanced %}
Every route is stored in two parameters: `RTn_SRC` and `RTn_DST`, where n is 1–32. Both use integer endpoint codes. Zero disables the corresponding end of the route. The numeric namespaces are separate: the same number can mean a different endpoint depending on whether it is a source or destination.

| Code | Source meaning | Destination meaning |
| --- | --- | --- |
| 0 | Disabled | Disabled |
| 1–18 | RC1–RC18 | PWM1–PWM18 |
| 19–32 | Not assigned in this source family | PWM19–PWM32 |
| 101/102/103 | VSP1 rods 1/2, RPM_OUT | VSP1 axes 1/2, RPM_IN |
| 111/112/113 | VSP2 rods 1/2, RPM_OUT | VSP2 axes 1/2, RPM_IN |
| 121 / 131 | Bow / stern thruster OUT | Bow / stern thruster IN |
| 141/142 | AZI1 steering / motor | AZI1 X / Y |
| 151/152 | AZI2 steering / motor | AZI2 X / Y |
| 201–210 | Not assigned | Function inputs 1–10 |
| 301–316 | Sequencer lane outputs | Not assigned |
| 401–416 | Not assigned | Sequencer lane triggers |
| 417 | Not assigned | Shared sequencer trigger |

The table is based on the bundled `RT1_SRC` and `RT1_DST` descriptions and the application endpoint encoders. Prefer the Router UI to writing these codes manually. Editing raw parameters independently can bypass the route editor's structural checks and create incomplete or conflicting routes.
{% endcapture %}
{% include details.html title="Advanced: firmware parameter and endpoint encoding" body=advanced %}

## Validation rules

The application validates the complete draft, rather than only the row most recently edited. That matters when a new route conflicts with an existing assignment or closes a loop through several components.

### One producer per destination

An ordinary source can feed several destinations using separate slots. Each destination can receive only one producer. For example, RC5 may supply PWM7 and PWM8, but RC5 and RC6 cannot both supply PWM7. A route is not a mixer or a priority selector.

### Component feedback and cycles

An ordinary logic component cannot route its own output back to its input. The validator also rejects indirect component cycles, such as a connection from component A to B and another from B back to A when those endpoints form a logic-component feedback path.

Sequencer trigger feedback is a specific exception to the ordinary same-component rule: the implementation samples sequencer trigger feedback for a following control cycle and excludes trigger inputs from its component-cycle graph. This is not permission to assume arbitrary feedback is safe. Configure sequencer triggers according to the supported playback behaviour and verify them separately.

### Azipod restrictions

With supported azipod actuators, an AZI steering or motor output must connect directly to a PWM destination. Each actuator source may have only one PWM assignment, and the pod needs both steering and motor routes. An incomplete pair can be stored but is marked dormant. The active propulsion family and layout also influence whether those connections are operational.

### Status reference

| Status | Interpretation |
| --- | --- |
| Empty | Both endpoints are unset. |
| Draft | A reserved or partially chosen local route. |
| Incomplete | One endpoint is missing. Modified incomplete rows block Apply. |
| Invalid | The endpoint is unavailable or the connection violates an endpoint rule. |
| Conflict | A destination has multiple producers, or a restricted azipod actuator source has duplicate PWM assignments. |
| Cycle | The route participates in an unsupported logic-component cycle. |
| Active | Structurally valid route. The row can still be a pending local change. |
| Dormant | A stored connection is not currently operational for the reported family, actuator support or required paired routes. |
| Valid | A structurally valid azipod connection whose running propulsion state has not yet been confirmed. |

A modified indicator is independent of the status. For example, an Active row can still be a modified draft. The header summarizes validation errors and the number of routes. A valid summary can include inactive slots already stored on the controller. It does not certify receiver health, physical PWM availability, motor operation or navigation authority.

## Apply, reload and revert

| Control | Effect |
| --- | --- |
| Apply Changes | Opens a review of modified route slots, then writes after confirmation. Requires a valid draft and an available editing session. |
| Reload | Requests the controller's route configuration again. Review pending changes first. |
| Revert | Discards local route edits and restores the last accepted device values. It cannot undo changes already written. |
| Auto arrange | Resets graph presentation only. |

{% capture warning %}
Before applying changes, isolate propulsion and make all affected mechanisms safe. A route being removed or temporarily detached can alter actuator behaviour. Do not use the Router as an emergency stop or assume the destination becomes electrically neutral during a write.
{% endcapture %}
{% include admonition.html type="danger" title="Safe conditions for applying routes" body=warning %}

The review shows the route number, **Current vehicle** from the last verified snapshot and **Pending** from the editable table. Check every changed slot, including removals and assignments moved by a commissioning preset. Cancel the review if anything is unclear. Confirm with **Apply changes** only after checking the whole set.

### How the write is performed

The application clears the edited destination parameters first. It then writes the edited source values and restores the intended destinations. This ordering avoids a temporary duplicate destination when two valid assignments are exchanged. Finally it reads the route parameters again and verifies the requested values.

If a step fails, the app attempts to read back the actual route table. Some writes may already have succeeded. If recovery readback also fails, the state is unconfirmed. Keep outputs safe and reconnect or reload before making further changes. Do not assume the previous configuration was restored automatically.

Unlike the Functions-origin input assignment workflow, ordinary Router Apply does not automatically disable and re-enable a function while changing its route. Its gate is the Router's structural validation. Disable affected functions deliberately before rewiring them and verify their configuration afterwards.

## Live values and physical output hints

Live values come from the telemetry registry, not from simulating the draft on the controller. When a route is modified, a reading can still represent the current vehicle configuration. Missing, invalid or expired data must not be interpreted as a zero command. Check the source and destination readings independently and wait for fresh data after applying changes.

The graph's physical PWM summary is based on an explicit controller declaration when available. It can identify a contiguous physical output range; without a declaration the physical count is unknown. A logical endpoint or a calibration parameter does not guarantee a connector. See [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}).

## Troubleshooting

| Problem | Recommended action |
| --- | --- |
| Table and graph are absent | Wait for complete parameter synchronization with a supported controller. |
| Add route is unavailable | Check the editing lock, connection state and whether all slots are occupied or reserved. |
| Destination is unavailable | Inspect other rows for its existing producer. Check component and firmware availability. |
| Apply Changes is disabled | Resolve invalid, conflicting, cyclic or modified incomplete routes. Check pending changes, session and editing state. |
| A route is dormant | Inspect the running propulsion family, supported actuator interface and required paired routes. |
| Apply reports a mismatch or failure | Read back the actual table before retrying. Inspect partial changes and history. |
| The graph looks correct but equipment does not move | Follow the applied signal path from RC through the component and PWM calibration to the real wiring and power supply. |

Related chapters: [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}), [Functions]({{ '/app/functions/' | relative_url }}), [Parameters]({{ '/app/parameters/' | relative_url }}) and [Vessel]({{ '/app/vessel/' | relative_url }}).

For a practical guide to lane outputs, trigger windows and the separate sequence Save and Router Apply workflows, see [Connect sequences to your equipment]({{ '/manual/sequence-routing/' | relative_url }}).
