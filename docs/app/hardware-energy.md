---
title: Hardware — Energy
description: Read the four board-defined measurement points and recognize missing or stale voltage data.
permalink: /app/hardware-energy/
---

The Energy page reports voltage at measurement points defined by the controller firmware. Unlike a generic battery summary, it distinguishes several parts of the electrical installation. Availability depends on board-specific ADC (analogue-to-digital converter) measurement points.

## Voltage readings

| Named MAVLink value | Measurement point |
| --- | --- |
| `MP_V_VCC` | Servo VCC supply. |
| `MP_V_V5` | +5 V rail. |
| `MP_V_VCAN` | CAN power supply. |
| `MP_V_BAT` | Battery measurement point. |

The displayed values are volts, formatted to two decimal places. That number of digits does not specify sensor accuracy. These measurements do not establish the voltage at every downstream connector. For instance, wiring resistance may cause a servo to see a lower voltage while it is under load. A regulator may keep the controller supply steady even when the propulsion battery voltage falls.

## Enable the measurement stream

The bundled `MP_TEL_HZ` description gives a default of 0 Hz and a range of 0–50 Hz. It controls the rate per board measurement point; zero disables transmission and values above 50 are limited to 50 Hz. Open **Hardware → Telemetry**, find the advertised parameter, enter a modest rate and press Enter to apply it, or use the Start control for a stopped stream. Verify the confirmed rate and return to Energy.

For a slow-changing voltage reading, a low reporting rate is usually sufficient. Increasing the rate sends more messages but does not increase the measurement resolution or provide electrical protection.

## Read the state and receipt time

| State | Meaning |
| --- | --- |
| Waiting | No sample received in the current session. |
| Live | A finite recent voltage sample was received. |
| Unavailable | A report was received but its value was not finite, for example when the ADC source could not be allocated. |
| Stale | No new report for at least three seconds. The voltage is hidden. |

A finite 0.00 V is a valid report. It may indicate that a measurement point is not powered. It is not the same as a dash or an unavailable ADC. Check the last received time and verify the actual circuit with suitable measuring equipment.

{% capture callout %}
The Energy page does not disconnect a battery, protect against a short circuit or establish a safe battery discharge threshold. Use suitable fuses, regulators, battery protection and equipment ratings. Make wiring safe before attaching a meter or changing connections.
{% endcapture %}
{% include admonition.html type="danger" title="Do not use the app as electrical protection" body=callout %}

## Compare readings under load

Record the battery and supply readings at rest. With equipment safely secured, observe the same points while applying a controlled load. A hypothetical servo supply dropping from 5.2 V to 4.4 V during a movement would warrant checking the regulator, connectors, wiring and actual current, rather than simply changing the display settings. These are illustrative values, not acceptable limits for all equipment.

If only one measurement point disappears while other streams remain active, check board support for that point and its reported state. If all readings become stale, check the measurement rate and MAVLink connection first. Compare the board measurement with a properly connected meter if a reading is unexpected.

## Related chapters

- [Monitor vessel health]({{ '/manual/vessel-health/' | relative_url }})
- [Telemetry stream rates]({{ '/app/hardware-telemetry/' | relative_url }})
