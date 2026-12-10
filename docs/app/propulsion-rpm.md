---
title: Propulsion — RPM governor
description: Reference for the shared governor settings, independent shaft states and feedback diagnostics.
permalink: /app/propulsion-rpm/
---

The **RPM governor settings · both VSPs** group appears on VSP 1 and VSP 2 within Main Drives. Both tabs edit the same `VRPM_` parameters through the typed verified-write mechanism. Each drive has an independent `RPM_IN` route, `RPM_OUT` route, shaft feedback and status mask. The retired VRPM_CH parameter is not exposed or written by the current governor editor.

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

## Settings reference

| Parameter | Default in bundled catalog | Meaning and practical effect |
| --- | --- | --- |
| `VRPM_ENABLE` | 0 | 0 = Passthrough; 1 = Governor. Each VSP uses its routed RPM_IN in both modes. In governor mode, 1480 µs and below commands motor off at 1000 µs. At 1500 µs the target is RPM_LOW and at 2000 µs it is RPM_HIGH. |
| `VRPM_RPM_LOW` | 0 RPM | Shaft RPM target at 1500 µs. Set a positive value within the operating range of both shafts. Zero leaves the target range unconfigured. Catalog range: 0 to 60000 RPM. |
| `VRPM_RPM_HIGH` | 0 RPM | Shaft RPM target at 2000 µs. Set a value at least as high as RPM_LOW. Catalog range: 0 to 60000 RPM. |
| `VRPM_DB` | 2 RPM | RPM tolerance above and below the target. Each governor holds its output pulse within this tolerance. Catalog range: 0 to 1000 RPM. |
| `VRPM_SLEW_FAST` | 30 µs/s | Throttle pulse change in microseconds per second during regulation at RPM errors twice NEAR_RPM or larger. Must be at least SLEW_SLOW. Catalog range: 1 to 100. |
| `VRPM_SLEW_SLOW` | 10 µs/s | Throttle pulse change in microseconds per second at NEAR_RPM error. The rate decreases linearly to zero at the edge of the deadband. Catalog range: 1 to 100. |
| `VRPM_NEAR_RPM` | 50 RPM | Absolute RPM error at which the slow slew rate applies. Must be greater than DB. The rate increases linearly to SLEW_FAST at twice this error. Catalog range: 1 to 60000 RPM. |
| `VRPM_START_MAX` | 1200 µs | Fixed startup pulse applied immediately while waiting for the first shaft RPM reading. Timeout stops the drive until RPM_IN is lowered to 1480 µs or below. Catalog range: 1001 to 1500 µs. |
| `VRPM_START_TMO` | 10 s | Maximum startup wait without RPM feedback, 0.1–60 s. Available when advertised by firmware. |
| `VRPM_TEL_HZ` | 0 Hz | Rate for shaft RPM, magnet detection and VSP governor status. Zero disables transmission. Catalog range: 0 to 50 Hz. |

The current validator requires a positive low target and high at least as large as low for configured regulation, fast slew at least slow, approach distance greater than deadband, and an integer startup limit of 1001–1500 µs. Zero targets are the unconfigured state. Parameter values must be discovered on the controller; default zero does not create a working governor. The bounds above describe software settings, not physical shaft ratings.

## RPM demand and motor startup

When disabled, RPM_IN is the passthrough control. When enabled, input at or below 1480 µs stops the motor at logical 1000 µs; 1481–1500 selects RPM_LOW; 1500–2000 interpolates between RPM_LOW and RPM_HIGH. The final physical PWM mapping is separate. Vektor2 1.1.2 immediately applies START_MAX and holds it while waiting for speed feedback for up to START_TMO seconds (default 10). Feedback hands over to slew-limited regulation. Timeout or feedback loss while regulating causes a fault stop and requires lowering RPM_IN to 1480 µs or below to rearm. Older firmware may use a startup ramp and fixed timeout; unavailable timeout controls remain disabled. Missing routing or an unavailable sensor also stops the drive.

{% capture advanced %}
The deadband defines a region around target speed where the throttle pulse is held. At absolute error NEAR_RPM, the slow rate applies. Between the deadband edge and NEAR_RPM the rate decreases towards zero as the error shrinks; between NEAR_RPM and twice that distance the rate increases linearly towards SLEW_FAST. Beyond twice NEAR_RPM the fast rate applies. These are throttle pulse changes per second, not changes in target RPM or guaranteed shaft acceleration.
{% endcapture %}
{% include details.html title="Advanced: how the slew changes with RPM error" body=advanced %}

## Status summary

Each tab shows the state of the corresponding governor using `VRPM1_STAT` or `VRPM2_STAT`. The app chooses a summary in the following priority order, so a summary is not a complete account of all active bits.

| Priority | Summary condition |
| --- | --- |
| 1 | No fresh usable mask: Governor status unavailable |
| 2 | Bit 0 clear: Manual throttle · passthrough |
| 3 | Bit 8 clear: Stopped · governor settings invalid |
| 4 | Bit 10 set: Fault stop · lower RPM_IN to ≤1480 µs to rearm |
| 5 | Bit 1 clear: Stopped · RPM_IN route missing or invalid |
| 6 | Bit 9 set: Starting · waiting for shaft RPM |
| 7 | Bit 5 set: Controlling shaft RPM |
| 8 | Otherwise: Stopped · RPM_IN at or below 1480 µs |

### Governor status bits

| Bit | Reported meaning | Interpretation |
| --- | --- | --- |
| 0 | Governor enabled | Governor configuration enables regulation. |
| 1 | Routed RPM_IN control valid | The drive has a valid routed RPM demand. |
| 2 | RPM hold requested (>1480 µs) | The stop threshold has been exceeded. |
| 3 | Shaft RPM feedback valid | Firmware reports valid measured shaft RPM. |
| 4 | Routed throttle input valid | The underlying routed throttle input is valid. |
| 5 | Governor controlling output | Governor is publishing its controlled output. |
| 6 | Within RPM deadband | Speed error is within the configured tolerance. |
| 7 | At throttle endpoint | Throttle is at an endpoint; inspect the load and command before changing limits. |
| 8 | Governor configuration valid | Firmware accepts the tuning configuration. |
| 9 | Starting · waiting for RPM feedback | Startup is waiting for speed feedback. |
| 10 | Fault stop · lower RPM_IN to ≤1480 µs to rearm | Correct the fault and lower the RPM command to rearm. |

The mask is a finite integer within the supported 16-bit range; unknown bits remain visible. Missing or invalid masks become unknown, and the status expires after three seconds. Session reset clears both status masks.

## Shaft feedback and telemetry

Hardware → RPM displays `VRPM1_RPM` and `VRPM2_RPM` and their independent magnet-detection samples `VRPM1_IRQ` and `VRPM2_IRQ`. The IRQ sample is a sampled active-low GPIO level expressed as magnet detected or clear, not a pulse count. A reported RPM of zero means no measured rotation, not necessarily a mechanically verified stop. A dash is unavailable. `VRPM_TEL_HZ` controls the reporting of speed, detection and governor status; zero disables transmission, not the controller's control algorithm.

{% capture callout %}
Do not use rearming or a larger startup limit as a way to overcome a missing speed measurement. Confirm the sensor, wiring, actual shaft response and correct routes with the equipment in a safe condition before trying again.
{% endcapture %}
{% include admonition.html type="caution" title="Investigate the cause of an inhibition" body=callout %}

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Both settings tabs show the same values | Expected: the tuning is shared |
| Only one drive regulates | Its independent RPM_IN route, feedback and mask |
| At throttle endpoint | Actual speed, load, target and electrical output range |
| Status unavailable | Telemetry rate, valid samples, selected vehicle and connection |
| Fault stop | Startup feedback or feedback loss, and the stop-region rearm requirement |

## Related chapters

[Regulate shaft RPM]({{ '/manual/rpm-governor/' | relative_url }}) · [VSP reference]({{ '/app/propulsion-vsp/' | relative_url }}) · [Physical outputs]({{ '/manual/physical-outputs/' | relative_url }})
