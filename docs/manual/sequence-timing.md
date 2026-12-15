---
title: Coordinate several movements
description: Understand shared clocks, independent tracks, repeat timing and safe idle conditions.
permalink: /manual/sequence-timing/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


A sequence becomes more useful when several mechanisms must move in a particular order. A common time reference lets a door open before a platform moves, while independent playback allows a separate feature to operate without disturbing the rest of the display. The distinction between shared and independent clocks determines what starts together and how repeat timing is calculated.

## Shared clock and independent clock

| Clock | Start condition | Repeat period |
| --- | --- | --- |
| Shared clock | Start shared or the shared trigger starts participating shared lanes | The longest participating lane's original duration |
| Independent clock | Start lane or that lane's own trigger | That lane's own duration |

A participating lane must be enabled and contain blocks. Shared lanes have no individual trigger setting; they use the shared trigger in Sequencer Settings. Independent lanes have their own trigger and individual Start lane / Stop lane controls. Changing a lane from independent to shared clears its individual trigger configuration in the sequence draft, but does not automatically remove an old trigger route from the Router. Review the wiring separately.

## Example: doors and a deployment platform

Suppose a model has two servos controlling hangar doors and a third moving a small platform. A fourth output controls a warning lamp through a compatible RC switch. To keep the example manageable, all four tracks use Shared clock, Manual trigger, and repeat and boot start are off.

The following times are an illustration of coordination, not proven mechanical clearance. Establish each movement's real travel time and safe endpoints before using the example with equipment.

| Time | Door A | Door B | Platform | Warning lamp |
| --- | --- | --- | --- | --- |
| 0–2 s | Open | Open | Wait at idle | On |
| 2–3 s | Hold open | Hold open | Wait at idle | On |
| 3–5 s | Hold open | Hold open | Extend | On |
| 5–8 s | Hold open | Hold open | Hold extended | On |
| 8–10 s | Hold open | Hold open | Retract | On |
| 10–11 s | Hold open | Hold open | Wait retracted | On |
| 11–13 s | Close | Close | Hold retracted | On |
| After 13 s | Idle closed | Idle closed | Idle retracted | Idle Off |

Translate this table into blocks. Each door uses a 2-second Ramp, a 9-second Wait and a 2-second Ramp. The platform uses a 3-second Wait, a 2-second Ramp, a 3-second Wait, a 2-second Ramp and a 3-second Wait. The lamp uses a 13-second Set output to On with an idle value of Off. The programme requires four lanes and twelve blocks in total (three per door, five for the platform and one for the lamp). It fits the standard four-lane capacity, assuming no other lanes use the same pool.

Door A and Door B do not need identical logical endpoints. Mechanisms installed as mirror images may need different output mapping. Work on each servo separately and confirm which commands actually correspond to open and closed before attempting shared playback.

{% capture callout %}
The extra second before deployment and before closing is only a time allowance. If a servo moves more slowly because of low voltage or a mechanical obstruction, the programme continues according to its clock. A real interlock must be independent of that assumption. Do not use timed coordination alone where a collision or falling load could cause harm or damage.
{% endcapture %}
{% include admonition.html type="caution" title="Allow time, but do not assume clearance" body=callout %}

## What repeat means

An independent lane with a 4-second programme and Repeat enabled starts its next cycle every four seconds until stopped. A shared group with a 4-second lane and a 7-second lane uses a 7-second cycle. The short lane holds its endpoint from second 4 to second 7; it does not start again at second 4.

At the common boundary, shared lanes with Repeat enabled wrap to the beginning. Lanes with Repeat disabled complete after the first group cycle and return to idle. The group retains the original longest duration even if its longest lane has Repeat off. If no participating lane repeats, the shared group completes at that boundary.

| Time | Shared lane A (4 s, repeat) | Shared lane B (7 s, once) |
| --- | --- | --- |
| 0–4 s | First cycle | First cycle |
| 4–7 s | Holds endpoint | Continues programme |
| 7–11 s | Second cycle | Complete / idle |
| 11–14 s | Holds endpoint | Complete / idle |
| 14 s | Third cycle begins | Remains idle |

This behaviour makes coordinated effects predictable. It is not a guarantee of seamless movement: if the first Ramp's From value differs from the last command, the repeating lane can jump at the wrap. Plan a continuous path where necessary.

{% capture callout %}
For a flashing lamp that should keep its own rhythm, use an independent lane containing two Set blocks: On for the intended on-time and Off for the intended off-time. Enable Repeat only once the switching hardware has been verified. This lets its rhythm remain independent of a longer shared deployment programme.
{% endcapture %}
{% include admonition.html type="tip" title="Use independent playback for separate effects" body=callout %}

## Idle, completion and interruption

Idle value is a programmed output value, not an instruction to cut electrical power. For a servo it may hold a position. For a binary lane it selects Off or On, translated into a routed pulse. The local preview returns to idle after completion or stopping. Firmware can also report an invalid output when playback or routing is unavailable. Do not infer the physical state from the presence or absence of a command.

Consider the deployment example if stopped halfway through: returning all lanes to idle might attempt to close the doors while the platform is still extended. A safe design must account for interrupted playback and power restoration as well as a normal complete cycle. Do not attach this type of mechanism until you have a separate means of preventing interference. An alternative for a harmless display may be to select an idle condition that leaves adequate clearance and plan a separate supervised reset procedure.

## Verify timing offline

Preview the shared group, expand the output curves and check the programmed values at each transition. Use Fit to see the full programme. Then try independent effects separately, with repeat off initially. Repeat testing should include the boundary between cycles, the point where a once-only lane completes and the response to Stop all. This helps identify errors in the programme before moving hardware.

See the [Sequencer reference]({{ '/app/sequencer/' | relative_url }}) for editor controls and [Connect sequences to your equipment]({{ '/manual/sequence-routing/' | relative_url }}) for the Router assignments.
