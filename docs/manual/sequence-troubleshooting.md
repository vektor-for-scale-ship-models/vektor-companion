---
title: Find a sequence fault
description: Trace a sequence from its stored programme through its trigger, output and physical equipment.
permalink: /manual/sequence-troubleshooting/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


When a scale feature does not work, it helps to separate the programme, the trigger, the output route and the physical mechanism. Each can fail independently. Changing several settings at once may hide the original cause and make the next fault harder to diagnose.

{% capture callout %}
Secure the model and isolate actuator power before investigating unexpected movement, a stalled servo, a jammed linkage or an unexplained start. Do not repeatedly start a mechanism that is obstructed. A software stop is not a substitute for electrical isolation.
{% endcapture %}
{% include admonition.html type="danger" title="Stop and make the mechanism safe" body=callout %}

## Establish a known configuration

Begin with the session header. Confirm that the connected firmware is supported and that the application is communicating with the intended controller. Look for Local changes, Device parameters changed, Invalid saved sequence or Parameter storage full. Use Refresh status to obtain a complete diagnostic frame. If the device document differs from your local draft, record the draft before Read device replaces it. Compare the device's actual stored sequence with your intended programme.

Then follow the signal path in order:

| Stage | What to verify |
| --- | --- |
| Programme | Correct lane, enabled, nonempty, valid block values and capacity |
| Playback | Module active, playback power on, correct clock, accepted start |
| Trigger | Correct applied route, fresh source, correct edge and interval |
| Lane output | Valid logical output and expected routed pulse |
| Physical output | Applied route, available connector and suitable mapping |
| Equipment | Suitable signal, supply, linkage clearance and actual movement |

## The sequence cannot be saved or started

| Symptom | Possible cause and action |
| --- | --- |
| Sequencer unavailable on this firmware | Check the interface/schema and controller build. Do not edit capability parameters to force recognition. |
| Draft exceeds capacity | Review the workspace size, enabled or configured lanes beyond the supported count, per-lane blocks and total block pool. Disabled lanes with blocks still consume capacity. |
| Invalid block type, duration or value | Check 100–60000 ms durations, servo values 1000–2000 µs and binary 0/1 values. Binary lanes cannot Ramp. |
| Invalid name | Use at most 12 printable ASCII characters. |
| Parameter save failed | Note the parameter name or transport error, then inspect controller readback. Earlier writes may have succeeded. |
| Locked, busy or stale revision | Read the rejection and check controller conditions. Allow any current operation to finish and refresh status before deliberately retrying. |
| Storage error or invalid saved sequence | Record the current parameters, review firmware compatibility and storage status. Do not assume a restart will repair an incomplete save. |

When an operation fails, the app may have already saved sequence parameters, activated the module or enabled playback power before receiving the rejection of a later step. Check each resulting state separately. Never repeatedly press Start to clear an unexplained error.

## Manual start works but the switch does not

This usually narrows the investigation to the trigger path. Open Routing and confirm that the actual applied source feeds the appropriate destination. Shared lanes use `SEQ.TRIGGER`; independent lanes use `SEQn.TRIGGER`. The source selected in the Sequencer can still represent a local routing draft. Apply only after reviewing the route and isolating actuators.

Next examine the actual receiver pulse in Hardware → RC Inputs. A switch may not reach the assumed 1000 or 2000 µs. Check whether each position is inside or outside the inclusive interval, and ensure the trigger is not set to Manual. Establish the inactive state before attempting an edge. A switch remaining inside the active interval does not repeatedly generate Rising edges. Check playback power as well as master activation.

If the source is another component rather than RC, verify the validity of that component's output. A missing source signal is not necessarily a logical Off. Input lost and Route changed are possible diagnostic reasons and deserve investigation before restoring operation.

## Playback runs but the equipment does not move

Inspect the lane's reported logical value and PWM field. A binary output should produce 0 or 1 logically and a routed pulse of 1000 or 2000 µs when valid. A Servo lane should produce the programmed pulse. If the values change as expected, follow the confirmed `SEQn.OUT` route to the physical PWM destination. Verify the board connector count and output mapping. Then inspect the actuator's supply, connector orientation, accessory input type and linkage under safe conditions.

Conversely, if the lane is Running but the output remains fixed, check whether the active block is a Wait, a Set or a Ramp with identical endpoints. A short shared lane may be holding its endpoint while a longer lane completes. The Hold diagnostic indicates a holding condition; it does not prove that the servo is physically holding its target.

## The playhead disappears or the values look frozen

Connected playback markers are based on complete firmware status frames. The app marks telemetry stale after five seconds without a valid frame. A dirty local draft or a revision mismatch suppresses the block highlight and elapsed-time playhead even when fresh device output is available. The edited timeline may differ from the programme being executed. Use the device readout, refresh status and compare revisions rather than assuming the disappearance indicates a stop.

`SEQ_HZ_TEL = 0` turns off periodic frames. Use **Refresh status** to request a frame. If periodic frames are enabled but missing, check communication quality and load. A complete frame includes every lane the controller supports, including unconfigured lanes. Dropped messages can prevent a complete update while playback continues.

## Timing or repeat is unexpected

Check the sum of all block durations, not just the ramps. Set and Wait blocks also consume time. For a shared group, the longest participating lane determines its cycle boundary. A shorter shared lane holds its endpoint until that boundary, and a once-only lane returns to idle after the first cycle. An independent lane repeats at its own duration. Check the Clock and Repeat settings in the actual saved document.

If a servo jumps at the beginning, between blocks or at completion, compare the idle value, Ramp From values and preceding block endpoints. The physical mapping or servo mechanics may contribute, but discontinuities in the programmed curve should be corrected first. Test stopping in the middle as well as at the end of playback.

## Record the fault before asking for help

{% capture checks %}
- Controller firmware identity and reported Sequencer capacity.
- Session status, local changes indicator and revision if available.
- Lane slot, clock, enabled state, idle value, blocks and trigger settings.
- Actual applied input and output routes, and raw receiver values if relevant.
- Fresh playback state, block number, logical output, PWM value and reason.
- Exact operation or error message and whether it followed a save, start, stop or restart.
- Whether the actuator was isolated and whether the physical command was independently checked.
{% endcapture %}
{% include checklist.html title="Useful fault report" body=checks %}

The [Sequencer workspace]({{ '/app/sequencer/' | relative_url }}) explains the editor, and [Storage and diagnostics]({{ '/app/sequencer-device/' | relative_url }}) lists parameters, status fields and command rejection reasons. For faults affecting the whole vessel, see [Find a fault]({{ '/manual/faults/' | relative_url }}).
