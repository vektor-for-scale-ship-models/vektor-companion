---
title: Propulsion — Tunnel Thrusters
description: Reference for independent thruster settings, routes, live commands and heading diagnostics.
permalink: /app/propulsion-thrusters/
---

Open Propulsion → Tunnel Thrusters. The **General** tab shows both thrusters, current output commands, status and telemetry rate, plus navigation state and reasons. The **Bow** and **Stern** tabs show each actuator's settings, route, gate, live command and expandable reason flags. Parameter controls appear when the controller reports the corresponding `THR_BOW_*` or `THR_STN_*` settings.

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

## Settings and route information

The Bow tab uses `THR_BOW_` parameters and Stern uses `THR_STN_`. Each has nine settings. The current editor uses typed verified writes when the parameter is available and the configuration editing gate permits it. The displayed route information can include local unapplied edits; do not assume that a draft assignment is the active route.

| Parameter | Default in bundled catalog | Meaning and practical effect |
| --- | --- | --- |
| `THR_BOW_ENABLE` | 0 | Master enable. Disabled sends MID; enabling requires a valid neutral input. |
| `THR_BOW_MID` | 1500 µs | Neutral and stop pulse for bow thruster, 1000..2000 µs before final PWM scaling. |
| `THR_BOW_DB` | 30 µs | Manual neutral deadband around MID in microseconds. |
| `THR_BOW_MAX` | 1 | Maximum manual displacement as a fraction of symmetric travel around MID. |
| `THR_BOW_SLEW` | 2 /s | Manual slew in symmetric travel fractions per second. Also bounds automatic heading slew. |
| `THR_BOW_DST` | 0 cm | Positive longitudinal distance forward of the vessel center, in centimeters. Required for automatic yaw when HDG_EN is enabled. Catalog range: 0 to 32767 cm. |
| `THR_BOW_HDG_EN` | 0 | Participate in shared heading hold when enabled and neutral. Independent of VSPs. |
| `THR_BOW_HDG_SIGN` | 1 | PWM direction for positive heading demand; calibrate for this installation. |
| `THR_BOW_HDG_MAX` | 0.3 | Symmetric travel fraction at unit heading demand. Must not exceed MAX. The navigation yaw allocator will limit the shared demand. |

The Stern equivalents use a positive aft distance instead of a positive forward distance. For clarity, current UI bounds for fields without explicit catalog ranges are listed below. They do not establish safe hardware limits.

| Setting suffix | Current app input range / constraint |
| --- | --- |
| ENABLE / HDG_EN | 0 or 1 |
| MID | 1000–2000 µs |
| DB | 0–250 µs, inclusive neutral half-width |
| MAX / HDG_MAX | 0–1, HDG_MAX must not exceed MAX |
| SLEW | 0.01–100 symmetric travel fractions per second |
| DST | 0–32767 cm; positive distance required for heading geometry |
| HDG_SIGN | −1 or +1 |

Symmetric travel is the smaller distance from MID to 1000 or 2000 µs. MAX and HDG_MAX apply to that travel. On returning to neutral, the component commands MID immediately. Manual acceleration uses the slew limit. By default, system-wide receiver loss disables all physical PWM outputs. Verify separately that the ESC stops when it receives MID and when it loses PWM. See [receiver loss and failsafe behaviour]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour).

## Live command and gate

The Live command displays the logical pulse before final PWM scaling and inversion. The endpoint path is THRBOW.IN → THRBOW.OUT → PWM or THRSTN.IN → THRSTN.OUT → PWM. The gate indicates whether master and function conditions are enabled. It is not automatic authority or actual motor movement.

For the independent thruster gate, any valid, enabled and requested matching function slot can open the gate. If no matching slot is assigned, the thruster master setting controls it. The catalog defines type 3 for bow and type 4 for stern. Existing assignments can affect the gate even though the Functions editor cannot create them.

### Live telemetry fields

| Suffix (THRBOW_ / THRSTN_) | Meaning |
| --- | --- |
| PWM | Component logical pulse before physical mapping |
| ST | Numeric actuator state |
| EN | Master/function gate |
| RB | Independent reason mask |

`THR_TEL_HZ` is the rate per named diagnostic value, default 0 and catalog range 0–50 Hz. Zero disables telemetry, not necessarily the component's operation. The app expires the individual readings after two seconds, and a missing field remains unknown even if other fields are still fresh.

### State codes

| Value | State | Interpretation |
| --- | --- | --- |
| 0 | Disabled | Master or gate conditions prevent operation. |
| 1 | Waiting for neutral | Valid neutral must be established before motion. |
| 2 | Manual | Firmware reports manual control. |
| 3 | Heading assist | Firmware reports heading assist. |
| 4 | Input lost / timing fault | Input or timing conditions are invalid. |
| 5 | Invalid configuration | Review the configuration constraints and routes. |

The summary may show Thruster ready for Manual or Heading assist. Unknown future codes are displayed as unknown states. The detailed fields and reason flags are more informative than a single summary.

### Reason flags

| Bit | Reported meaning | Interpretation |
| --- | --- | --- |
| 0 | Master disabled | Check the independent master setting. |
| 1 | Function gate blocked | Look for a type 3 (bow) or type 4 (stern) function assignment and check its enabled state and routed input. |
| 2 | Heading participation disabled | Normal if heading participation is intentionally off. |
| 3 | Input route missing | Check the component input assignment. |
| 4 | Invalid input / timing gap | Verify valid receiver demand and timing. |
| 5 | Waiting for neutral | Centre a valid input around MID. |
| 6 | Manual override | Manual demand can exclude automatic heading authority. |
| 7 | Invalid configuration | Check neutral, travel, slew, heading limits and other constraints. |
| 8 | Output route missing | Check the component output route. |
| 9 | Output rejected | Check the output destination and publication readiness. |
| 10 | Invalid heading geometry | Check position magnitude and heading sign/limits. |

A bitmask can contain several reasons simultaneously. Unknown bits remain visible and a missing mask does not indicate that no reasons are active. Heading disabled and manual override are heading availability conditions rather than proof of a manual fault.

## Heading participation

In Heading mode, the VNAV controller can command thrusters that have heading participation enabled. It checks neutral input, geometry, output availability and routing. Manual input or loss of readiness can release automatic control. Select Free before rearming. Use the General tab to check navigation state and reasons, and verify the direction of positive yaw demand on the vessel.

{% capture callout %}
Check **Heading assist** in the thruster state to confirm tunnel-thruster yaw control. For Full DP translation with coordinated VSP, check **DP translation ownership confirmed** on the DP workspace. See [which drives can make corrections]({{ '/manual/navigation/' | relative_url }}#check-which-drives-can-make-corrections).
{% endcapture %}
{% include admonition.html type="compatibility" title="Check which drives have automatic control" body=callout %}

## Troubleshooting the workspace

| Symptom | What to verify |
| --- | --- |
| No actuator parameters | Connected firmware and completed parameter download |
| Setting rejected | App constraints, confirmed readback and editing permission |
| Waiting for neutral | Raw routed input and configured MID ± DB |
| Command changes but no physical output | Applied route, physical PWM mapping, wiring and ESC |
| Heading reason but manual works | Heading participation, manual override and navigation supervisor conditions |
| Gate enabled but no motion | State, reason mask and actual output; gate alone does not guarantee publication |

## Related chapters

[Use bow and stern thrusters]({{ '/manual/thrusters/' | relative_url }}) · [Propulsion overview]({{ '/app/propulsion/' | relative_url }}) · [Navigation]({{ '/manual/navigation/' | relative_url }})
