---
title: Hardware — MAVLink
description: Inspect received messages, source identifiers, packet history and fields.
permalink: /app/hardware-mavlink/
---

The MAVLink inspector lets you examine the communication itself rather than relying solely on a specialized instrument. It is useful when a reading is absent, remains unchanged or appears to disagree with another page. It observes incoming messages from all sources, not only the currently selected controller component.

## Find a stream

Filter by Category, Search or Source. The table identifies the message, key (for named or parameter values), source system/component, measured rate, count, last received time, freshness and a short preview. The same message ID can occur in several streams: a named value such as MP_V_BAT is distinguished from other named values, and different systems or components may publish the same message type.

| Message | Typical purpose |
| --- | --- |
| HEARTBEAT | Device presence and reported operating state. |
| SYS_STATUS | System information and reported sensor flags. |
| RC_CHANNELS | Receiver channel data. |
| SERVO_OUTPUT_RAW | Reported output commands. |
| GPS_RAW_INT | Receiver fix and position. |
| GLOBAL_POSITION_INT | Fused vessel position and velocity. |
| ATTITUDE / RAW_IMU | Orientation estimate and raw inertial readings. |
| EKF_STATUS_REPORT / ESTIMATOR_STATUS | Estimator status and metrics. |
| NAMED_VALUE_FLOAT | Vektor-specific measurements and diagnostic values identified by name. |
| STATUSTEXT | Human-readable status or warning messages. |

A stream may be quiet because it reports only on events. The inspector uses a three-second rate window and marks a stream Quiet when its latest reception is older than three seconds. This generic label is not a firmware-specific validity rule. A slow or event-driven stream can be healthy while quiet. Conversely, a rapidly arriving message may carry invalid data.

## Inspect the packet and its history

Select a stream to view decoded fields, values, units and changes. **Follow latest** displays the latest packet. Selecting a history row pins that packet; changes compare with the preceding retained packet. Review the receipt time to avoid treating a pinned sample as the current value. The raw packet view retains the hexadecimal bytes for advanced investigation.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-mavlink.png' | relative_url }}"><img src="{{ '/assets/images/live-mavlink.png' | relative_url }}" alt="MAVLink inspector with HEARTBEAT selected and its decoded fields and recent packets visible" width="1480" height="870" loading="lazy"></a>
  <figcaption>Select a stream such as HEARTBEAT to see its decoded fields and recent packets.</figcaption>
</figure>

The current inspector keeps up to 512 streams and 40 packets per stream. The display is refreshed at approximately 4 Hz while capture takes place on the receive path. **Pause display** freezes the displayed snapshot; it does not stop the controller or necessarily stop incoming capture. **Clear** clears the inspector history, and reconnecting clears the session history. Use the export history action to preserve the currently filtered retained data. It is not a complete flight or voyage log.

Use the isolate actions to focus on the same stream, message type, category, source or parameter key, then reset filters when looking for other traffic. Copy JSON for a selected packet or plot a selected field where appropriate. A plot of received samples describes reported values, not the physical time history of every internal controller calculation.

{% capture callout %}
The inspector uses common and ArduPilot definitions. An undefined ID can retain raw bytes with CRC unverified. Do not invent a decoded meaning or assume an unverified packet establishes a valid measurement.
{% endcapture %}
{% include admonition.html type="note" title="Unknown message definitions" body=callout %}

## Worked example: missing battery voltage

Open Energy and check whether the battery measurement is Waiting, Unavailable or Stale. In Hardware → Telemetry verify the confirmed `MP_TEL_HZ` setting. Open MAVLink, search for MP_V_BAT and select the correct system/component stream. If reports arrive with a finite value, compare their receipt time and value against Energy. If no reports arrive, investigate firmware measurement-point support, the stream setting and link delivery. If reports arrive with an invalid value, check the board measurement support instead of increasing the stream rate.

This method separates the existence of a measurement, its transmission, the display's interpretation and the electrical condition itself.

## Related chapters

- [Understand telemetry]({{ '/manual/telemetry-basics/' | relative_url }})
- [Energy]({{ '/app/hardware-energy/' | relative_url }})
- [Hardware — Telemetry]({{ '/app/hardware-telemetry/' | relative_url }})
- [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }})
