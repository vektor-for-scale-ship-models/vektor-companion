---
title: Hardware — RPM
description: Inspect shaft speed, magnet detection and received sensor trends.
permalink: /app/hardware-rpm/
---

The RPM page shows the two board RPM inputs separately. It is useful whether the speed governor is enabled or not. It reports measured shaft feedback, not the routed RPM target or motor pulse. Compare those other quantities in the Propulsion workspace when investigating regulation.

## Read the speed cards

| Field | Meaning |
| --- | --- |
| RPM | Measured revolutions per minute; valid values are finite and nonnegative. |
| Revolutions per second | RPM divided by 60. |
| Revolution period | 60,000 divided by RPM, expressed in milliseconds when speed is positive. |
| Magnet detection | Sampled active-low sensor input interpreted as detected (1) or clear (0). |
| Last received | Local receipt time for each independently received reading. |

At 600 RPM the shaft turns ten times per second, with a revolution period of 100 ms. At zero RPM no positive revolution period is available. The display does not calculate an infinite period or fabricate a reading.

The speed reports are `VRPM1_RPM` and `VRPM2_RPM`; the sampled detection values are `VRPM1_IRQ` and `VRPM2_IRQ`. Despite the IRQ name, the latter values are not interrupt counts. They describe the sampled GPIO detection level. A magnet can be detected while a stationary shaft reads zero, and periodic telemetry can miss a short detection pulse on a moving shaft.

## Enable reporting and understand freshness

`VRPM_TEL_HZ` has a catalog default of 0 Hz and range 0–50 Hz. It controls shaft RPM, magnet detection and VSP governor status transmission. Zero disables transmission, not the governor's control behaviour. Enable an advertised rate in Hardware → Telemetry and check that both RPM and detection samples arrive.

Speed and magnet readings expire independently after three seconds. Invalid speed (negative or non-finite) is displayed as unavailable; zero means no measured rotation, which includes the case where no pulses are detected. A detection value other than 0 or 1 is invalid. No new sample is different from a valid zero.

## Trends

The history retains up to 30 seconds and 1,600 samples per speed or detection series. Samples are retained at actual receipt times, and invalid values create gaps. The trend is a short diagnostic history rather than a persistent recording. Its points do not necessarily correspond to individual sensor pulses or complete revolutions.

{% capture callout %}
With propulsion power disconnected and the installation safe, turn the shaft by hand and observe the sampled magnet detection when the magnet is held near and away from the sensor. Compare the behaviour with the physical sensor's requirements. A short flash during normal rotation may be missed by telemetry.
{% endcapture %}
{% include admonition.html type="tip" title="Test detection without spinning the drive" body=callout %}

## Troubleshooting

| Symptom | Investigation |
| --- | --- |
| Both RPM cards are waiting | Advertised stream, session and actual named-value arrivals. |
| Detection changes but RPM stays zero | Rotation rate, sensor installation and pulse interpretation; verify with an independent tachometer. |
| Detection always clear or always active | Magnet position, sensor gap, wiring and sampling; do not assume a sensor is faulty from one report. |
| RPM exists but governor is inhibited | Governor state, command, startup and readiness requirements. |
| RPM values disagree on similar commands | Actual shaft loads, sensor installation, speed targets and motor performance. |


## Related chapters

- [Regulate shaft RPM]({{ '/manual/rpm-governor/' | relative_url }})
- [RPM governor reference]({{ '/app/propulsion-rpm/' | relative_url }})
- [Energy]({{ '/app/hardware-energy/' | relative_url }})
