---
title: Propulsion — Azipods
description: Reference for pod layout, calibration controls, saved settings and live diagnostics.
permalink: /app/propulsion-azipods/
---

Open Propulsion → Main Drives when the selected main propulsion family is AZI. The AZI AFT arrangement identifies the two stern pods. **General** describes the installation and available firmware support, **AZI1 · Port** and **AZI2 · Starboard** configure each pod, and **Demo** provides a simulation of azimuth and thrust. Demo never sends commands or changes vehicle settings.

## Availability and configuration layers

With the AZI AFT layout active, compatible controllers can provide limited-angle steering and thrust, **Visual calibration**, and reported PWM output. Live diagnostics report seven named fields per pod when supported. Check the active layout and available controls in Propulsion.

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

The calibration pages depend on the applied routes. Steering and motor channels are resolved from the confirmed route pairs, not from an unapplied draft. Each must be assigned directly to a distinct local PWM output. A missing, duplicate or shared destination prevents a valid test setup. A channel number shown by the app still needs to match the actual connector.

## Visual calibration controls

| Control | Purpose |
| --- | --- |
| Steering output / Motor output | Identifies the PWM channels resolved from applied routing. |
| Start calibration | Requests a controller-owned calibration session when all required conditions are met. |
| Steering angle, Min, Center servo, Max | Request steering within the configured mechanical travel. These are command controls, not position measurements. |
| Motor demand, Reverse −10%, Stop motor, Forward +10% | Request a limited motor test. The slider allows 0 to +20% for forward-only, or −20 to +20% for reversible. |
| End calibration | Ends the active test; the app attempts to stop the motor and release the session. |
| Visual observations | Records observed positive/negative rotation and whether positive thrust points in the expected direction. These observations stay in the app session. |
| Advanced | Opens the calibration draft editor, including physical PWM mappings, ESC type, servo travel, sweep centre, offset, estimated rate and reversal dwell. |
| Save calibration / Discard draft | Writes and verifies changed fields, or reloads the baseline. Offline editing instead uses Apply to preview. |

The display distinguishes the predicted mechanical angle, predicted angle relative to the bow, logical output, calculated physical output and reported output. The last is controller-reported `SERVO_OUTPUT_RAW` for channels 1–16 when streamed. The visual preview is explicitly commanded/predicted, not measured steering angle or thrust.

{% capture callout %}
The predicted mechanical angle interpolates from ANG_MIN at 1000 µs to ANG_MAX at 2000 µs. Center servo requests the midpoint of the configured mechanical sweep. The installation offset describes the vessel-relative direction at mechanical zero. An asymmetric mechanical range can therefore place the sweep midpoint away from mechanical zero.
{% endcapture %}
{% include admonition.html type="info" title="A logical 1500 µs command is not always mechanical zero" body=callout %}

## Save and activate calibration

The Visual calibration editor is a local draft. Save or discard it before starting a live calibration. A saved route or parameter change made elsewhere can cause a draft conflict; discard and reload the confirmed values before retrying. Save calibration uses verified typed writes, but multiple writes do not constitute a transactional rollback. If a save fails, reread the actual configuration before any further operation.

The 180° and 270° travel choices set −90° to +90° or −135° to +135° respectively. Custom permits other valid mechanical intervals. Sweep center Aft sets offset 180°, Bow sets offset 0°; Custom offset permits the actual installation direction. PWM ranges must be ordered within the app's 500–2500 µs accepted bounds; those bounds are not hardware safety limits.

On controllers that support live calibration, saving PWM mapping edits changes the physical pulse immediately. Reboot to apply saved AZI geometry and control settings before starting another live calibration test. In offline preview, applying the draft changes the app session.

{% capture advanced %}
Live calibration uses targeted MAVLink 2 calibration commands with a fresh session token. The app allows one outstanding acknowledgment and maintains a 5 Hz lease. It waits through zero before requesting reversal, and attempts zero followed by END on exit or failure. A busy, denied, unavailable or missing acknowledgment is a reason to stop and investigate, not to assume the controller accepted the command. These are software safeguards; keep the machinery safe independently.
{% endcapture %}
{% include details.html title="Advanced: calibration session handling" body=advanced %}

## Calibration parameters

The table uses AZI1 for port. Substitute AZI2 for starboard. Defaults are the bundled catalog values. Reboot to apply changes to any of the twelve AZI calibration fields below. Set ANG_MIN below ANG_MAX with travel strictly less than 360° and use a positive SLEW.

| Parameter | Default in bundled catalog | Meaning and practical effect |
| --- | --- | --- |
| `AZI1_ANG_MIN` | -90 deg | Mechanical angle at logical 1000 µs. The minimum must be below the maximum and travel must be less than 360°. Reboot after changing this value. Catalog range: -360 to 360 deg. |
| `AZI1_ANG_MAX` | 90 deg | Mechanical angle at logical 2000 µs. The maximum must be above the minimum and travel must be less than 360°. Reboot after changing this value. Catalog range: -360 to 360 deg. |
| `AZI1_OFFSET` | 0 deg | Thrust direction at mechanical zero, clockwise from ahead. Reboot after changing this value. Catalog range: -360 to 360 deg. |
| `AZI1_REV` | 0 | 0 = forward-only, stop at logical 1000 µs; 1 = reversible, stop at logical 1500 µs. Reboot after changing this value. |
| `AZI1_REV_OPT` | 1 | 0 = Prefer forward when reachable; 1 = Minimize travel when reverse is available. Reboot after changing this value. |
| `AZI1_UNREACH` | 0 | 0 = Stop when demand is unreachable; 1 = Project onto the best reachable direction. Reboot after changing this value. |
| `AZI1_DB` | 25 µs | Radial deadband around the joystick center. Reboot after changing this value. Catalog range: 0 to 250 µs. |
| `AZI1_RATE` | 90 deg/s | Conservative estimate of the servo travel rate under load. Reboot after changing this value. Catalog range: 1 to 720 deg/s. |
| `AZI1_REV_HYST` | 15 deg | Extra steering cost when the motor changes direction. Reboot after changing this value. Catalog range: 0 to 180 deg. |
| `AZI1_REV_DLY` | 500 ms | Minimum time at neutral before applying opposite thrust. Reboot after changing this value. Catalog range: 0 to 5000 ms. |
| `AZI1_ALIGN` | 5 deg | Maximum estimated steering error before the controller permits thrust. Reboot after changing this value. Catalog range: 0 to 45 deg. |
| `AZI1_SLEW` | 1 /s | Motor slew in normalized thrust units per second. The value must be greater than zero. Reboot after changing this value. Catalog range: 0 to 100 /s. |

`AZI_CONF` selects the arrangement at boot (0 unspecified, 1 AFT). Leave the reserved `AZI1_ENABLE` and `AZI2_ENABLE` settings alone. The visual editor's draft includes geometry, motor type, rate, dwell and PWM mapping. Use the parameter editor for the other advanced component fields.

## Live diagnostics

| Field suffix (AZI1_ or AZI2_) | Meaning |
| --- | --- |
| AZPWM | Logical steering command pulse, not final physical pulse |
| MTPWM | Logical motor command pulse, not final physical pulse |
| ACMD | Commanded steering angle |
| ATGT | Target steering angle |
| MCMD | Signed normalized motor command displayed as a percentage |
| STATE | Pod state code |
| RB | Independent reason flags |

The app accepts logical pulses between 1000 and 2000 µs, a finite normalized motor command from −1 to +1, integer state codes 0–4 and integer reason masks 0–65535. Invalid samples clear their own readings; these are independent messages, not an atomic snapshot of all pod behaviour.

| Value | State | Interpretation |
| --- | --- | --- |
| 0 | Blocked | Review reason flags and configuration. |
| 1 | Homing | Startup centring is in progress. |
| 2 | Waiting for neutral | Valid neutral demand is required. |
| 3 | Ready | Firmware reports the normal ready state; alignment or other limitations can still affect thrust. |
| 4 | Calibration | The pod is in the calibration state. |

### Reason flags

| Bit | Reported meaning | Interpretation |
| --- | --- | --- |
| 0 | Invalid calibration | Review mechanical limits, rate and motor settings. |
| 1 | Output route missing / unavailable | Verify the applied local PWM pair. |
| 2 | Output publication rejected | Check output destination and firmware publication readiness. |
| 3 | RC signal invalid | Check the receiver signal. |
| 4 | Thrust input missing / invalid | Check both routed input axes. |
| 5 | Startup centering | Allow the startup centring condition to complete. |
| 6 | Waiting for neutral | Return valid demand to neutral. |
| 7 | Steering alignment pending | Thrust is limited pending estimated alignment. |
| 8 | Motor reversal stop / dwell | Allow neutral dwell during reversal. |
| 9 | Requested direction unreachable | The requested force direction is outside permitted solutions. |
| 10 | Projected thrust solution selected | The selected solution projects demand onto a reachable direction; actual force may differ. |

Multiple flags can be set together. Bits 0–4 describe faults, 5–8 transitions and 9–10 limitations in the app presentation. Unknown bits remain visible; absence of a fresh mask is not the same as all flags clear.

### Telemetry freshness

`AZI_TEL_HZ` is the rate per diagnostic key, with a catalog default of 5 Hz and range 0–10 Hz. Zero disables the diagnostics. In the UI, the independent field expiry window in seconds is `max(1, 3 / clamp(rate, 1, 10)) + 0.5`; an unknown rate uses 5 Hz. For example, 1 Hz allows 3.5 seconds and 5 Hz allows 1.5 seconds. A session reset or unavailable layout clears the presentation. The dedicated logical diagnostics and the separately reported physical PWM stream have different sources.

## Troubleshooting the controls

| Issue | What to verify |
| --- | --- |
| Start calibration unavailable | Check for controller support for live calibration, MAVLink 2, editing permission, applied routes, active boot configuration, all required values and no pending or conflicting draft. |
| No acknowledgment or denied | Connection, targeted controller and firmware support; another calibration session may own the actuator |
| Calculated pulse differs from reported | Current mapping, verified writes, active settings, channel and stream freshness |
| Reported pulse available but actual angle differs | Physical servo travel, linkage and mounting; the controller does not measure angle through this display |

## Related chapters

[Steer with azipods]({{ '/manual/azipods/' | relative_url }}) · [Propulsion overview]({{ '/app/propulsion/' | relative_url }}) · [Physical outputs]({{ '/manual/physical-outputs/' | relative_url }})
