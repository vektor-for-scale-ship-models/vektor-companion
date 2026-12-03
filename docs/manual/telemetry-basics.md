---
title: Understand telemetry
description: Distinguish measurements, commands, estimates and the communication paths that carry them.
permalink: /manual/telemetry-basics/
---

Telemetry is information returned by the boat. It allows you to inspect the controller from shore, but it does not replace the ordinary radio control link. A model can have perfectly usable RC control while the app receives no new readings. The opposite is also possible: the controller can still report battery voltage while the receiver signal is missing.

## Three communication paths

| Path | Direction | Purpose |
| --- | --- | --- |
| Radio control | Transmitter → receiver → controller | Carries pilot commands. Vektor routes the raw channel values to their destinations. |
| MAVLink | Controller ↔ Vektor app | Reports state and measurements, and carries configuration and supported diagnostic requests. |
| Receiver telemetry | Controller ↔ receiver → transmitter | Returns selected readings through the radio system, for example i-BUS or HoTT. |

The receiver telemetry bus is normally polled by the receiver. Its configured mapping is independent of the app's display. A value tile is not a request to add a sensor on the radio, and a radio sensor assignment is not a request to start a MAVLink stream.

## What kind of value is it?

A useful habit is to identify the origin of a reading before interpreting it.

| Kind | Example | What it establishes |
| --- | --- | --- |
| Input command | RC channel pulse | The receiver channel value reported by the controller. |
| Calculated demand | VSP thrust vector | What the control calculation requests. |
| Output command | PWM pulse | The controller's reported electrical output command. |
| Measurement | Shaft speed or board voltage | A sensor-derived reading, subject to sensor accuracy and validity. |
| Estimate | Fused vessel position | A calculation that combines available sensor observations. |
| State or mask | Navigation supervisor reason bits | Reported software conditions, not physical measurements. |

Following these stages is the most productive way to troubleshoot Vektor. If a stick moves and RC Input changes, investigate the applied route next. If the component produces a plausible demand, investigate its output route and calibration. If the output pulse looks correct but the mechanism does not move, examine the power supply, signal wiring and equipment. Do not change unrelated parameters merely to see whether the fault disappears.

## Understand update rates

Hertz (Hz) means updates per second. At 1 Hz a new sample is expected roughly once per second; at 5 Hz it is expected every 200 milliseconds. A rate is not a guarantee of evenly spaced delivery. Messages can be delayed, dropped or received in bursts, and the interface may refresh at a different rate from the incoming packets.

A high display rate does not make an inaccurate sensor more accurate. Nor is the MAVLink report rate the internal control loop speed. Turning off RPM telemetry, for example, stops its transmission according to the parameter description; it does not itself disable the speed governor.

A single stream setting may produce several messages on every reporting interval. At a hypothetical 10 Hz for four individual readings, the controller sends roughly forty named-value reports per second before other traffic is counted. Packet headers and protocol overhead add to the bandwidth. A wireless link may carry much less useful data than its advertised radio bit rate.

Start with modest rates, observe the measured rate and link quality, and increase only what you need for the current investigation. The Hardware Telemetry presets fill editable rate fields; they are not automatic link-speed detectors.

{% capture callout %}
If the reported shaft speed or control demand changes several seconds after the physical response, investigate the telemetry path before altering the control gains. Delayed reporting and delayed mechanical response are different problems.
{% endcapture %}
{% include admonition.html type="info" title="A slow link can look like a slow vessel" body=callout %}

## Freshness, missing values and validity

A received sample has a value and a time of receipt. Some messages also carry an internal timestamp or a validity flag. A number can look reasonable while being too old to describe the vessel now. A valid zero may be exactly what you expect from a stopped shaft; a missing reading means that no useful measurement is available. The Energy and RPM pages explicitly distinguish these states and expire readings after three seconds.

Not every page has the same freshness rules. Some general Hardware fields retain the latest report; the MAVLink inspector provides the last reception time and recent rate for each stream. Use it when the dedicated display does not clearly indicate age. No single colour or generic connection indicator can prove that every source is current.

A mask is another special case. It represents several independent bits packed into one integer. A mask of zero means none of its defined bits are set, provided the sample is valid. An unavailable mask must not be interpreted as zero.

## Confirm a newly configured reading

1. Identify the source on the dedicated Hardware or Propulsion page.
2. Check that the relevant stream is supported, enabled and arriving.
3. Make one small, safe change to the physical quantity or input command.
4. Check the direction, unit and time of the reported change.
5. If returning it to the transmitter, compare the radio's display against Vektor and rediscover sensors where necessary.

Record the normal behaviour of your own vessel. It will be a more useful reference for future diagnosis than a generic number copied from a different model.

## Related chapters

- [Hardware Telemetry]({{ '/app/hardware-telemetry/' | relative_url }})
- [MAVLink inspector]({{ '/app/hardware-mavlink/' | relative_url }})
- [Send telemetry to your radio]({{ '/manual/receiver-telemetry/' | relative_url }})
