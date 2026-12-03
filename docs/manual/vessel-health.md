---
title: Monitor vessel health
description: Observe power supplies, shaft feedback, sensor validity and communication before and during operation.
permalink: /manual/vessel-health/
---

A reliable model usually has a recognizable normal operating pattern. The voltage drops by a certain amount when the motors start, the shafts settle at their expected speeds, and the receiver channels remain steady at neutral. Learning that pattern during commissioning makes later fault finding considerably easier.

## Establish a workbench baseline

With propulsion made safe, inspect Hardware → Overview. Record the firmware identity, sensor status and measured message rates. Check the RC inputs at neutral and move one control at a time. Confirm that the reported PWM outputs agree with the applied routing and the intended neutral positions. If the model has RPM or voltage measurement points, verify their readings against an independent instrument where practical.

Save the confirmed parameter configuration and make a short note of the installation, including the battery type, voltage range allowed by the equipment, ESC neutral settings, sensor positions and firmware build. A comparison is only meaningful when you know what has changed since the baseline.

## Observe power under load

The controller, servo rail, CAN supply and propulsion battery may be powered from different circuits. A healthy controller supply does not establish that the servo rail is powered. Conversely, a propulsion battery may be connected while the controller is unpowered. The Energy page separates the four board-defined measurement points instead of treating them as one battery indicator.

Check readings both at rest and under a safely controlled load. A voltage that falls substantially only when a mechanism moves suggests a load-related issue. Check the rating of the regulator or BEC, connector condition, wiring and actual current consumption using suitable equipment. A voltage readout does not measure current or remaining capacity on its own.

{% capture callout %}
Disconnect propulsion power before inspecting wiring or touching rotating equipment. Never short a supply to test whether it is present. Use a meter and probes rated for the installation and avoid exposed live connections near water.
{% endcapture %}
{% include admonition.html type="danger" title="Electrical and mechanical safety" body=callout %}

## Compare shaft behaviour

On a twin-drive vessel, compare both measured RPM readings during similar commands. A difference may be normal because the shafts are loaded differently, but a new or persistent difference deserves investigation. A shaft sensor can report zero because the shaft is stopped or because pulses are absent. Check the magnet detection indicator separately. It is a sampled input level, not a count of revolutions.

If the governor is enabled, inspect target speed, measured speed and governor state before adjusting tuning. If it is inhibited, check its reported reason and follow the rearm procedure in [the RPM governor guide]({{ '/manual/rpm-governor/' | relative_url }}).

## Recognize sensor and communication faults

| Observation | First investigation |
| --- | --- |
| Several unrelated values stop updating | MAVLink link, stream rates and session state. |
| A single voltage shows unavailable | Whether the firmware supports that board measurement point. |
| A servo stops but the pulse changes | Servo supply, cable, linkage and actual electrical signal. |
| GPS has a fix but DP is unavailable | EKF validity, heading, supervisor reasons and ownership. |
| RPM reads zero while the shaft is visibly rotating | Shaft sensor, magnet alignment and independent measurement. |
| The controller repeatedly restarts under load | Power supply and wiring, then recorded status messages. |

If more than one symptom appeared at the same time, look for a common cause first. An overloaded regulator or a lost telemetry link can affect several displays without every individual sensor having failed.

## Before and after sailing

{% capture checks %}
- [ ] Check the actual battery condition and supplies against equipment requirements.
- [ ] Verify the manual controls and stop procedure.
- [ ] Check sensor and navigation readiness for the selected mode.
- [ ] Check the app link separately from the receiver link.
- [ ] Confirm that the model is mechanically free and waterproof.
{% endcapture %}
{% include checklist.html title="Before launching" body=checks %}

After the session, note any unexplained behaviour while it is still fresh in your memory. Record the time, mode, control input and relevant messages. If the controller supports logging or stored files, preserve useful evidence before updating firmware or resetting configuration. The next fault-finding session should start with that record rather than a guess.

## Related chapters

- [Hardware Overview]({{ '/app/hardware/' | relative_url }})
- [Energy]({{ '/app/hardware-energy/' | relative_url }})
- [RPM]({{ '/app/hardware-rpm/' | relative_url }})
- [Find a fault]({{ '/manual/faults/' | relative_url }})
- [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }})
