---
title: Regulate shaft RPM
description: Understand VSP motor passthrough, shaft feedback, startup and closed-loop regulation.
permalink: /manual/rpm-governor/
---

A VSP rotor is normally intended to turn while its blade pitch changes the thrust. A motor command alone does not determine the shaft speed: load and supply voltage can change the speed even if the commanded pulse remains constant. A governor uses a speed measurement to adjust the motor output in response to that difference.

## Open loop and closed loop

With the governor disabled, the routed RPM_IN command is passed through to the drive's RPM output according to the documented passthrough behaviour. The motor and ESC determine the speed resulting from that command. This is open-loop operation because the controller does not use a speed measurement to correct its output.

With the governor enabled, the routed command requests a shaft RPM target. The governor compares measured RPM with that target and changes the throttle pulse gradually. This is closed-loop operation. Each VSP has its own routed demand and status, but both use the same tuning parameters. Choose targets and limits that suit both physical shafts.

{% capture callout %}
RPM means revolutions per minute. A target of 600 RPM requests ten revolutions per second. It does not prescribe a particular ESC pulse or motor power. The governor adjusts the pulse within its permitted operating behaviour to approach the requested speed.
{% endcapture %}
{% include admonition.html type="info" title="RPM is not throttle percentage" body=callout %}

## Before enabling the governor

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

Check that the intended RPM sensors correspond to the correct shafts. Hardware → RPM reports two board inputs, with measured shaft speed and sampled magnet-detection states. A reported zero RPM means no measured rotation, including the possibility of no detected pulses. A missing or stale value is unknown. A sampled magnet-detection state is neither an interrupt count nor proof of a functioning speed sensor.

Confirm the sensor response under safe physical conditions and that speed readings are plausible for each shaft. Establish the correct ESC stop pulse and safe operating range before using closed-loop control. Ensure both RPM_IN routes are valid and each RPM_OUT is connected to its intended ESC. The retired VRPM_CH parameter is not the current control assignment mechanism.

## How the command becomes a target

With `VRPM_ENABLE = 1`, each drive uses its routed `RPM_IN` signal as follows.

| RPM_IN | Requested operation |
| --- | --- |
| 1480 µs or below | Stop; logical motor command 1000 µs |
| 1481–1500 µs | Low RPM target |
| 1500–2000 µs | Interpolate between low and high targets |

For example, a low target of 300 RPM and a high target of 600 RPM would request about 450 RPM at 1750 µs. These are demonstration values only, not recommendations for your drive. The actual targets must suit both shafts and the installed mechanical and electrical equipment. A zero low target leaves the configuration unconfigured.

## Configure the shared tuning

In Propulsion → Main Drives, open VSP 1 or VSP 2. The **RPM governor settings · both VSPs** group edits the same shared parameters on either tab. Keep the governor disabled and propulsion isolated while preparing the configuration.

Set the low and high RPM targets so the low value is positive and the high value is at least as large. Set an RPM deadband around the target. For instance, a target of 450 RPM and a deadband of 5 RPM define a tolerance of 445–455 RPM in which the governor holds its output pulse. A deadband that is too narrow may make the governor chase measurement fluctuations; a larger one accepts more variation.

The fast and slow throttle slew rates are in microseconds per second, not RPM per second. They determine how quickly the controller changes the electrical command. The approach distance is an RPM error at which the slow rate applies. The documented control increases the rate towards the fast rate as the error grows and reduces it towards zero near the deadband. Fast must be at least slow, and the approach distance must exceed the deadband.

Set the startup pulse with regard to the installed ESC and drive. Vektor2 1.1.2 applies this pulse immediately while waiting for the first shaft reading. Set the startup timeout between 0.1 and 60 seconds where supported; its default is 10 seconds. Final PWM mapping still applies.

## Startup and fault recovery

A stationary rotor cannot initially supply useful speed feedback. When a valid demand requests RPM hold, Vektor2 1.1.2 applies the fixed startup pulse while waiting for the shaft reading. Once feedback is available, the governor regulates speed with its slew limits. If no reading arrives within the configured startup timeout, it stops and inhibits further motion until the demand returns to 1480 µs or below. Older firmware may use a startup ramp and fixed ten-second timeout. Feedback loss during regulation also causes a fault stop.

{% capture callout %}
If the governor remains in Starting or enters Fault stop, investigate whether the rotor is actually turning, whether the sensor is reporting valid feedback, whether the routes are correct and whether the stop and startup pulses match the ESC. Repeatedly rearming without correcting the cause can stress the equipment.
{% endcapture %}
{% include admonition.html type="caution" title="Do not raise the startup limit to hide a sensor problem" body=callout %}

After verifying the configuration and arranging a supervised test, enable the governor. Lower both RPM_IN demands to the stop region, then request a low safe speed one shaft at a time. Monitor target, measured speed and governor state. Change demand gradually and allow the speed to settle. Return to stop and verify physical stopping. If a fault occurs, isolate the equipment if necessary, correct the cause and lower the affected RPM_IN to the stop region before requesting motion again.

## Interpret the status

| Reported summary | Meaning |
| --- | --- |
| Manual throttle · passthrough | Governor disabled |
| Stopped | No active hold or a missing/invalid routed demand, depending on the detailed reason |
| Starting · waiting for shaft RPM | Startup has not yet established feedback |
| Controlling shaft RPM | Firmware reports active governor output control |
| Fault stop | Inhibited; resolve the fault and lower RPM_IN to rearm |
| Governor status unavailable | No usable current mask; not evidence of a fault-free drive |

The governor telemetry rate also controls shaft RPM and magnet-detection reporting. Zero disables transmission, not necessarily governor evaluation. Governor status expires after three seconds in the app. A live measurement and status should be considered separately.

## Verify and refine the settings

{% capture checks %}
- Both shaft sensors report plausible speed when the relevant shaft turns.
- The stop region physically stops each motor.
- Low and high targets are appropriate to both shafts and correctly ordered.
- Startup completes without persistent waiting or unexpected motion.
- Each shaft approaches and maintains its target within a suitable tolerance.
- Returning RPM_IN to the stop region stops the drive.
- A fault is understood and corrected before rearming.
{% endcapture %}
{% include checklist.html title="Governor verification" body=checks %}

If speed oscillates, review feedback quality, load variation, mechanical friction and the slew/deadband combination. Change one setting at a time and record the result. If the target cannot be reached, inspect available motor capacity and the physical installation rather than assuming a higher target or slew will solve the problem. The governor cannot create additional motor power.

## Related chapters

[RPM governor application reference]({{ '/app/propulsion-rpm/' | relative_url }}) · [Set up Voith Schneider drives]({{ '/manual/vsp/' | relative_url }}) · [Physical outputs]({{ '/manual/physical-outputs/' | relative_url }})
