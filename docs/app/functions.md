---
title: Functions
description: Configure firmware-backed action slots, routed inputs, trigger modes and navigation selectors.
permalink: /app/functions/
---

The **Functions** workspace configures built-in controller actions that respond to routed signals. It is designed for commands such as requesting roll stabilization or heading assistance, rather than for assigning a physical PWM output or creating a timed sequence.

Read [Triggered functions]({{ '/manual/triggered-functions/' | relative_url }}) for a practical configuration procedure and examples.

## Capability and layout

The workspace contains ten slots, F1–F10. Each slot has a corresponding input endpoint, `FUNC1.IN` through `FUNC10.IN`, in the Router. The firmware configuration belongs to the connected controller. It is not a set of independent offline vessel profiles.

The app enables firmware editing when it has received `VFN_TEL_HZ` and all five configuration fields for every VFN slot. An incomplete snapshot or a controller without the VFN parameter group makes this interface unavailable. The presence of these parameters confirms the interface shape, not the availability of every action on every firmware revision.

The slot list shows the name, assigned source and synchronization status. Select a slot to edit its function, trigger settings and input assignment. Custom names are local presentation labels, not additional firmware actions. The graph presentation preference can display the functions together or as separate blocks.

## Fields and parameters

The example parameter names in the table refer to F1. The same fields are numbered for all ten slots.

| Field | Firmware parameter | Purpose |
| --- | --- | --- |
| Enabled | `VFN1_ENABLE` | Enables evaluation of the configured slot. A disabled assigned slot contributes no request. |
| Function | `VFN1_TYPE` | Selects the built-in action. Type 0 means Unused. |
| Custom name | None | Local label, up to 32 characters in the editor. |
| Trigger mode | `VFN1_MODE` | 0 = Active while in range (Level), 1 = Toggle on entry for ordinary actions. |
| Input channel | `RTn_SRC` / `RTn_DST` | Source of the route to this function. F1 uses destination code 201, F10 uses 210. |
| From / Free to Heading | `VFN1_LOW` | Inclusive lower activation limit for ordinary actions, or lower NavMode transition centre. |
| To / Heading to DP | `VFN1_HIGH` | Inclusive upper activation limit for ordinary actions, or upper NavMode transition centre. |

The metadata defaults for an ordinary slot are disabled, unused action, Level mode, lower bound 1700 µs and upper bound 2000 µs. The allowed pulse range is 800–2200 µs. The application requires an ordered interval and valid action and mode values. These defaults describe the bundled metadata, not necessarily the configuration stored on your vehicle.

A slot's enabled state and selected action are separate. A disabled assigned action remains configured, but contributes no request. Use Unused to remove the action assignment. Check the input route separately if you also want to free its route slot.

## Available actions

| App choice | Type code | Meaning and prerequisites |
| --- | --- | --- |
| Unused (no action) | 0 | No built-in action assigned. |
| Roll stabilization (VRS) | 1 | Requests roll stabilization. `VRS_ENABLE` is a separate firmware master enable. |
| Heading Hold Enable | 2 | Requests heading assistance. Also enable `VNAV_ENABLE` and `VNAV_HDG_ENABLE`. Use the DP workspace and drive status to check whether the drives have accepted automatic control. |
| NavMode (3-position) | 7 | Requests Free on low, Heading Hold in the middle and Full DP on high. Requires one RC route and Level mode. Verify the three requests in DP with propulsion isolated. |
| Legacy navigation selector | 5 or 6 | Retired actions shown if already stored. Set both to **Unused** before configuring type 7. |

{% capture compatibility %}
Codes 3 and 4 are bow- and stern-thruster enable actions in the parameter catalog. The Functions editor rejects new assignments of either code. If a thruster reports a blocked function gate, check for one of these assignments in the controller's existing parameters.
{% endcapture %}
{% include admonition.html type="compatibility" title="Parameter catalog versus supported editor choices" body=compatibility %}

The application exposes no arbitrary auxiliary-output or sequence action in this editor. Use the relevant Router destination or Sequencer trigger instead.

## Input assignment and the Router

Select **Assign input in Router** to assign an input to the selected function. The assignment uses a real numbered route. The app looks for the existing route to that function or reserves a genuinely empty slot. It does not replace an unrelated propulsion route to make space. If all slots are occupied, review the entire route table before removing an assignment.

For normal functions, an available routed signal supplies the input. For NavMode, the supported assignment is exactly one RC source (`RC1`–`RC18`). The app checks the actual route table before enabling a function, and requires one unambiguous producer. It checks other navigation selector assignments before accepting NavMode configuration or enablement.

{% capture warning %}
Function settings synchronize automatically, including input assignments initiated through the Functions workflow. Do not assume that changes are only local until you press a general Apply button. Keep equipment safe while selecting actions, editing thresholds and changing the input route.
{% endcapture %}
{% include admonition.html type="caution" title="Functions uses automatic synchronization" body=warning %}

Ordinary edits made directly in Routing are different. They remain pending until Router Apply, including edits to function destinations. They do not automatically coordinate the affected function's enabled state. Disable the affected action deliberately before direct rewiring. The status Pending in Router indicates that a staged route still needs attention there.

## Trigger settings

For standard actions, **From** and **To** define an inclusive interval. Level requests the action while the input matches the interval. Toggle on entry changes the toggle state when the input enters the interval. Toggle state is not stored persistently. With the equipment isolated, check the action state after loss and restoration of the routed input.

Use measured values to select the interval. For example, a switch reporting approximately 1000 and 2000 µs could use an activation range of 1700–2100 µs for its upper position. A boundary should not be placed directly on a normal switch reading. The lower and upper positions should be separated reliably from the boundaries.

### NavMode thresholds

Selecting NavMode in the editor initializes the slot disabled, with Level mode and transition centres of 1300 and 1700 µs. These example thresholds are appropriate for the illustrative 1000/1500/2000 µs switch, not every transmitter. Check the actual low, middle and high values first.

| Region | Interpretation |
| --- | --- |
| Below LOW − 50 | Free |
| LOW − 50 through LOW + 49 | Retain previous selection |
| LOW + 50 through HIGH − 51 | Heading Hold |
| HIGH − 50 through HIGH + 49 | Retain previous selection |
| HIGH + 50 and above | Full DP |

This table applies to valid input pulses within the 800–2200 µs input domain. The lower threshold must be at least 851 µs, the upper at most 2150 µs, and their separation at least 101 µs. The app's Switch thresholds presentation displays the resulting valid regions. NavMode must use Level, exactly one RC input and no other assigned navigation selector, even if the other selector is disabled. The bundled metadata specifies that RC loss and errors select Free.

{% capture note %}
The switch preview shows which threshold region contains the current pulse. In a guard band, read **Requested mode** in DP to see the last selection. Use **Reported state** and **Reasons** to check how the controller responded.
{% endcapture %}
{% include admonition.html type="note" title="Switch preview versus effective navigation state" body=note %}

## Synchronization and recovery

Changes to slot configuration queue for automatic typed parameter writes. Numeric thresholds allow a short editing quiet period before synchronization so a changing value need not be written for every intermediate edit. There is no separate Functions Apply workflow for these firmware settings.

For a behaviour-changing edit, the application reads the previous state, disables the slot before changing its action, mode or thresholds, verifies the changed fields, and restores the requested enabled state only after the required checks pass. An enable-only change uses a narrower write path. Enabling checks the confirmed route and applicable action constraints.

A Functions-origin input assignment uses a related sequence: preflight the route and function state, temporarily disable the function, write and verify the real route, then restore its enabled state only if the input remains suitable and the previous enabled state should be restored. Removing an input leaves the function disabled when this workflow performs the removal.

| Synchronization state | Meaning |
| --- | --- |
| Synced | The configuration is confirmed against the controller. |
| Pending… | A change is waiting to synchronize. |
| Checking vehicle… | The app checks device values before modifying them. |
| Temporarily disabling… | The function is being disabled before a change. |
| Applying… | Parameter writes are in progress. |
| Verifying… | Device readback is being compared with the requested values. |
| Re-enabling… | The requested enabled state is being restored after checks. |
| Pending in Router… | An ordinary Router draft affects the slot and must be applied or reverted there. |
| Write failed | The operation did not complete successfully. Read the detail and inspect the actual configuration. |
| Unavailable | Capability or session is missing. |

{% capture recovery %}
The app attempts a fail-off disable after an interrupted behaviour-changing write and reads back the resulting configuration. A communication failure can prevent even that disable from being confirmed. Do not assume the function is off because the write failed. Keep actuators safe, refresh the device state when required, and retry only as a deliberate new edit after understanding the confirmed configuration.
{% endcapture %}
{% include admonition.html type="danger" title="A failed write is not a confirmed disabled state" body=recovery %}

## Firmware status and telemetry

The slot shows the latest controller-reported input pulse, status, flags and errors. If the route is pending, the pulse may be a preview of the staged source. Apply the route and check **Status** to verify the controller's action request.

| Status indication | Meaning |
| --- | --- |
| Firmware request ON (next cycle) | Firmware reports a request for the action, not proof of physical movement. |
| Input in range (no request) | The input matched an ordinary activation interval, but no request is reported. |
| Input outside range (firmware) | Firmware reports no range match. This does not by itself establish the state of a toggled action. |
| No valid routed input | Firmware has no valid input for the slot. |
| Heading Hold or Full DP requested | NavMode reports a navigation request, not the effective navigation mode. |
| No Heading Hold or DP request | NavMode reports neither of these requests. |
| No fresh firmware telemetry | The status cannot currently be established. |

The flags display whether a route is present, the input is valid and the firmware reports the slot armed. Here armed is a function status flag, not a general confirmation of vessel or propulsion arming. Check the actual request and gate separately.

`VFN_TEL_HZ` controls the VFN diagnostic stream, including effective master-gated action enables. The catalog defines a rate of 0–10 Hz with a default of 1 Hz. Zero disables the stream, and the metadata states that no stream is sent until a function is configured. This parameter is independent of the control loop. Under the app's automatic Functions telemetry policy, the configured default rate is requested while the workspace is active and zero when leaving it. See [Settings]({{ '/app/settings/' | relative_url }}) for that policy.

The current editor treats slot status as fresh for less than four seconds after reception. A missing or expired value should not be read as a negative result. At an unavailable or disabled telemetry rate, a function can still be configured and the firmware can still evaluate it.

{% capture advanced %}
The app decodes named-value diagnostics `VFNn_IN`, `VFNn_ST` and `VFNn_ERR`. IN is the input pulse. ST contains firmware status flags, including route present (bit 1), input valid (bit 2), range match (bit 3), request (bit 4) and armed (bit 5). ERR is a mask in which several errors can be present at the same time.

| Error bit | Decimal value | Meaning |
| --- | --- | --- |
| 0 | 1 | Configuration |
| 1 | 2 | Unrouted |
| 2 | 4 | Route conflict |
| 3 | 8 | Input invalid or lost |
| 4 | 16 | Loop timing |

For example, a mask of 10 (hexadecimal 0x0A) combines the unrouted and input-invalid flags. It is not a single numbered fault code. Investigate both indications, and use fresh data before interpreting the status.
{% endcapture %}
{% include details.html title="Advanced: named-value telemetry and error bits" body=advanced %}

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Functions unavailable | Complete firmware parameter download, compatible VFN interface and editing session. |
| Input unassigned | Check `FUNCn.IN` in Routing, route capacity and assignment synchronization. |
| Cannot enable | Confirm exactly one applied input route, supported action and valid thresholds. For NavMode also check RC source and other selector slots. |
| Range never matches | Compare raw input pulses with the confirmed interval. Check transmitter mixes and channel reversal. |
| Request present but feature not effective | Check firmware master gates, feature prerequisites and navigation readiness where applicable. |
| No fresh status | Check telemetry rate, automatic telemetry policy, link freshness and whether a function is configured. |
| Write failed or state changed externally | Inspect readback details and refresh parameters if required before making another edit. |

Related chapters: [Triggered functions]({{ '/manual/triggered-functions/' | relative_url }}), [Routing]({{ '/app/routing/' | relative_url }}), [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}) and [Hold a heading or position]({{ '/manual/navigation/' | relative_url }}).
