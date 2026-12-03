---
title: Hardware — PWM Output
description: Inspect reported output pulses and calibrate physical output mapping.
permalink: /app/hardware-pwm/
---

PWM Output shows the controller-reported output commands and the editable physical mapping. It is the final software observation point before the signal reaches a servo, ESC or other actuator. Use it together with the Router, not as a substitute for checking which source is connected.

## Read the table

| Column or indication | Meaning |
| --- | --- |
| Output number and alias | Logical PWM destination and optional display name. |
| Physical indicator | Reported physical output availability where the count is known. |
| Live pulse | Controller-reported output value, in microseconds. |
| Output within range | Bar shown relative to the configured minimum and maximum. |
| MIN / MAX | Physical mapping endpoints for the logical command range. |
| Invert | Reverse the mapping direction. |
| Sync status | Feedback from configuration writes. |
| State | Reported output state. |

SERVO_OUTPUT_RAW reports are grouped by port; the receive handler offsets each port by sixteen output slots. The active output summary describes the received port, not necessarily every connector on the controller. Check the board wiring documentation and reported physical count. Thirty-two logical destinations do not guarantee thirty-two physical connectors.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-pwm.png' | relative_url }}"><img src="{{ '/assets/images/live-pwm.png' | relative_url }}" alt="PWM Output tab showing live pulse, minimum, maximum, inversion and sync status columns" width="1480" height="870" loading="lazy"></a>
  <figcaption>The bench controller reported zero active outputs. Synced limits are visible even when the Live pulse column is blank.</figcaption>
</figure>

## Calibrate a physical output

The metadata for `PWM1_MIN`, `PWM1_MAX` and `PWM1_INV` describes the mapping of logical values 1000 and 2000 µs to physical pulse endpoints and its reversal. Each PWM destination has its own corresponding parameters. The editor accepts endpoint values within 500–2500 µs, but the equipment's safe travel is often much narrower. Component geometry and output calibration are separate from the route that carries the command.

{% capture callout %}
Make the equipment safe before editing endpoints or inversion. Disconnect propulsion power and remove mechanical loads where appropriate. A confirmed mapping change is not a harmless local layout edit. Verify each physical endpoint with the equipment manufacturer's requirements and the actual linkage.
{% endcapture %}
{% include admonition.html type="danger" title="Output edits affect connected machinery" body=callout %}

1. Identify the confirmed output route and the physical connector.
2. Check the equipment's safe electrical and mechanical travel, including neutral or stop position.
3. Adjust the mapping only as necessary. Valid edits are synchronized automatically through serialized verified writes, without Router Apply. The minimum must be strictly less than the maximum and both must be whole microseconds. Confirm the write feedback and compare the actual response with the reported pulse.
4. Test neutral and movement direction before testing full travel. Return to the safe condition after each test.

Changing inversion exchanges the mapping endpoints. The exact logical midpoint remains halfway between them, but a stop command away from that midpoint may map to a different physical pulse. Do not assume that a logical centre value always produces the correct neutral for a particular ESC.

## Trace a non-moving actuator

If RC Input is correct, check whether the component consumes that signal and whether its output is routed. Then compare the reported physical pulse against the expected mapped value. If the reported pulse is correct but the actuator does not respond, investigate power, common ground, connector assignment, signal compatibility and mechanical binding. A PWM report is not physical position feedback. Verify actual signal arrival independently when necessary.

As with RC Input, the latest output fields may remain on screen between packets. Check current SERVO_OUTPUT_RAW traffic if there is any question about freshness.

## Disabled outputs during receiver loss

By default, detected receiver loss disables every PWM output, rather than sending a configured neutral pulse. The PWM table is a telemetry monitor, not an electrical signal detector. An old reported pulse or an unavailable reading alone cannot establish whether the physical output is disabled. Verify the signal independently if necessary and consult the [receiver-loss guide]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour).

## Related chapters

- [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }})
- [Routing reference]({{ '/app/routing/' | relative_url }})
- [Energy]({{ '/app/hardware-energy/' | relative_url }})
