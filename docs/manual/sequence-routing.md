---
title: Connect sequences to your equipment
description: Assign lane outputs and routed triggers, and verify real receiver switch intervals.
permalink: /manual/sequence-routing/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


The Sequencer creates signals, but the Router determines where those signals go. A track named Hatch does not automatically control a hatch servo. It still needs a route to the appropriate physical output. A transmitter switch likewise does not start a programme merely because it was selected in the offline preview.

## Connect lane outputs

Every supported lane has a source called `SEQn.OUT`, where n is its hardware slot number. For example, lane 1 is `SEQ1.OUT`, even if you rename it Hatch. The following example uses two servo outputs and an RC-controlled lamp.

| Source | Destination | Intended equipment |
| --- | --- | --- |
| `SEQ1.OUT` | `PWM5` | Hatch servo |
| `SEQ2.OUT` | `PWM6` | Platform servo |
| `SEQ3.OUT` | `PWM7` | Compatible RC lamp switch |

These assignments are illustrative. Verify the actual physical port count, existing destinations and wiring before using them. A destination accepts only one producer; if PWM5 is already assigned to another source, decide whether to replace that route or use another available connector. Do not create a duplicate destination.

The firmware maps a Servo lane's logical value directly into the routed pulse range of 1000–2000 µs. An On/off lane emits logical 0 or 1, mapped to 1000 or 2000 µs. The subsequent PWM output mapping can change the pulse actually sent to the connector. `PWMn_MIN`, `PWMn_MAX` and `PWMn_INV` are separate from sequence settings. See [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}) for calibration.

{% capture callout %}
Make auxiliary machinery and propulsion safe before editing or applying routes. A new lane route can change the command received by connected equipment even when a sequence is not running. Keep actuator power isolated until the confirmed route and idle behaviour have been checked.
{% endcapture %}
{% include admonition.html type="danger" title="Review idle behaviour before connecting outputs" body=callout %}

## Choose a trigger

A shared group has one trigger destination, `SEQ.TRIGGER`. Independent lane 1 has `SEQ1.TRIGGER`, lane 2 has `SEQ2.TRIGGER`, and so on. The trigger is an input to the Sequencer, not the output of a lane. A Manual trigger setting means playback is requested from the transport controls rather than from a configured signal edge.

For a shared group, open the Sequencer's **Settings** and find Shared trigger. For an independent track, select the track and find Trigger under Playback. While connected, choose Rising or Falling, select the Route source and enter the Low and High bounds. Select **Set window** to commit the interval to the sequence draft. For an initial radio-operated example, you might route `RC7` to `SEQ.TRIGGER` and select Rising.

## Understand the active interval

Rising and Falling refer to entering and leaving the configured inclusive interval. They do not simply mean that the numerical pulse width increased or decreased. For a window of 1700–2100 µs, a signal that changes from 1500 to 1800 enters the window. A signal changing from 2200 to 1900 also enters it, even though its numerical value decreased.

| Previous pulse | New pulse | Interpretation |
| ---: | ---: | --- |
| 1500 | 1900 | Enters the interval; Rising edge |
| 1900 | 2000 | Remains inside; no new edge |
| 2000 | 1500 | Leaves the interval; Falling edge |
| 2200 | 1900 | Enters the interval; Rising edge |
| 1500 | 1600 | Remains outside; no new edge |

The metadata describes an inactive-state establishment requirement before triggering. Do not expect a signal already in the active interval at startup to behave like a freshly operated switch. Establish the inactive position and deliberately test the transition. A falling-edge trigger requests a start on leaving the interval; it is not a stop command. Repeat, once started, is governed by playback settings and stop/power controls, not simply by holding the switch in its active position.

{% capture callout %}
Read your actual transmitter values in Hardware → RC Inputs. Select a window that reliably contains the intended switch position and excludes the other positions, including normal pulse variation. The valid configuration range is 800–2200 µs, and Low must not exceed High. These bounds are not a recommendation to use the entire range. A window containing every switch position cannot provide a reliable edge between those positions.
{% endcapture %}
{% include admonition.html type="tip" title="Choose thresholds from measured receiver values" body=callout %}

## Two separate saves

The trigger picker edits the same routing draft as the Routing workspace. Selecting a source does not immediately apply the route. Output routes are also edited in Routing, not in the sequence timeline.

| Change | Where it is stored |
| --- | --- |
| Lane name, type, idle value, blocks, clock, repeat, boot start | Sequencer → Save to device |
| Trigger edge, Low, High | Sequencer → Save to device |
| Trigger source and lane output wiring | Routing → Apply |
| Physical output calibration | The corresponding PWM parameter settings |

While the equipment is isolated, open Routing, review both input and output connections, correct validation errors and Apply. Then return to Sequencer and Save to device. Inspect readback and status before activating playback. The order can matter on an existing live installation because either configuration may already be active; always isolate equipment first. Start and Playback power do not replace Router Apply. Removing a trigger in the sequence editor or changing its clock is not a substitute for clearing an unwanted route.

## Offline input simulation

When disconnected, the editor offers Preview inputs (16 virtual switches in the standard offline profiles). Select an Input number in the offline trigger picker, choose Rising or Falling, then toggle that virtual input while preview playback is enabled. This tests the configured virtual edge and shared or independent timing. It does not allocate a real Router endpoint or test the actual pulse interval. Reconfigure the connected trigger source and window after connecting, and review the draft before sending it.

## Advanced: chaining sequences

A Sequencer lane output can feed a routed trigger. The controller samples that feedback for a following control cycle. Each new matching edge can request another playback. Test each transition separately before chaining lanes and avoid routing a chain back into its own trigger.

{% capture checks %}
- Each required lane output is routed to its intended and available physical destination.
- Each routed trigger has one producer and the correct shared or independent destination.
- The actual receiver pulses are inside or outside the active interval as intended.
- Routing changes are applied and sequence settings are saved separately.
- No unwanted old trigger routes remain after changing clock modes or disabling a trigger.
- Idle and active commands have been verified with equipment safely isolated.
{% endcapture %}
{% include checklist.html title="Sequence wiring verification" body=checks %}

Continue with [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }}) for the connected playback workflow. The [Routing reference]({{ '/app/routing/' | relative_url }}) explains validation and route application in detail.
