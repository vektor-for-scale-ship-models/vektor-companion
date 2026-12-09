---
title: Understanding physical outputs
description: Identify real PWM connectors, calibrate the signal mapping and verify the equipment connected to them.
permalink: /manual/physical-outputs/
---

The last step in many Vektor signal paths is a PWM output. This is where a logical command becomes an electrical signal that can be interpreted by a servo, an electronic speed controller (ESC) or another compatible device. A correctly assigned route alone does not establish that the output is usable or that the mechanism is safe to operate.

{% include reference-figure.html image="servo-internals" %}

## Logical endpoints and physical connectors

Vektor provides up to 32 logical PWM destinations, named `PWM1` through `PWM32`. This is the address space of the Router. It is not necessarily the number of connectors available on your controller.

Controller boards typically provide up to 16 onboard PWM outputs, depending on the board. If your model needs more PWM outputs than the board provides, you may need a compatible CAN bus PWM expander.

A physical PWM port is a connector you can wire to equipment. Check the board's connector markings and the physical port count in **Hardware → PWM Outputs**. When the controller reports the count, Vektor labels ports beyond it as logical. Otherwise use the board's connector documentation to identify physical ports.

{% capture note %}
The presence of `PWM17_MIN`, a PWM17 destination in the Router, or a displayed output value does not establish that the board has a seventeenth physical servo connector. Consult the board's connector documentation and your wiring record. Do not infer the physical count from the number of route slots or calibration parameters.
{% endcapture %}
{% include admonition.html type="compatibility" title="32 destinations do not mean 32 connectors" body=note %}

## What the PWM mapping does

Each PWM endpoint has its own output mapping parameters. They define how a logical routed value is translated into a pulse for the equipment. This provides a way to adapt a command to the electrical travel accepted by the attached device without altering the input to an upstream component.

| Setting | Parameter for output 1 | Meaning | Metadata default |
| --- | --- | --- | --- |
| Minimum | `PWM1_MIN` | Physical pulse produced for a routed value of 1000 µs, before inversion. | 1000 µs |
| Maximum | `PWM1_MAX` | Physical pulse produced for a routed value of 2000 µs, before inversion. | 2000 µs |
| Inverted | `PWM1_INV` | Reverses the mapping between the routed value and physical output. | 0 (normal) |

Replace the number in the parameter name with the output being configured. The catalog specifies a range of 500–2500 µs for both endpoints. The app requires whole microseconds and a minimum strictly below the maximum. These limits are software validation limits, not recommended pulse widths for your equipment. Read the actual settings from your controller and the permitted range from the device manufacturer.

### Example of a smaller output range

Suppose a compatible servo needs less travel than the conventional 1000–2000 µs range to avoid its mechanical stops. The following table illustrates a mapping with endpoints of 1200 and 1800 µs. It is a mathematical example, not a recommended calibration for any particular servo.

| Routed command | Normal example mapping | Inverted example mapping |
| --- | --- | --- |
| 1000 µs | 1200 µs | 1800 µs |
| 1500 µs | 1500 µs | 1500 µs |
| 2000 µs | 1800 µs | 1200 µs |

The middle values illustrate a linear mapping between the endpoints. The bundled parameter descriptions establish the endpoints and inversion, but do not fully specify the treatment of out-of-range commands for every firmware build. Do not depend on extrapolation or clipping behaviour outside the normal logical range.

Inversion is useful when the equipment moves in the opposite direction to the requested command. However, reversing an output that belongs to a calculated propulsion system also changes the physical relationship between the component's command and the actuator. Use the relevant propulsion calibration procedure rather than adjusting inversion independently to make a preview look correct.

{% capture detail %}
There are three different quantities to keep separate: the logical output produced by the component, the mapped PWM signal reported for the output and the real actuator position. On an azipod, for example, the component's steering command and mechanical angle calibration describe a predicted position. The PWM mapping determines the pulse sent to the steering servo. A loose coupling, stalled servo or incorrect linkage can still make the actual angle different from the prediction.
{% endcapture %}
{% include details.html title="Advanced: why calibration has several layers" body=detail %}

## Prepare a safe calibration

{% capture safety %}
Disconnect propulsion power, remove propellers where practicable, and secure the model. Disconnect or unload a linkage if it could jam during initial testing. Use an appropriate power supply and verify the device's signal and supply requirements. Never rely on a software neutral, configuration lock or a blank telemetry field to prevent movement.
{% endcapture %}
{% include admonition.html type="danger" title="Output changes can move equipment immediately" body=safety %}

Identify the physical connector and equipment from your wiring record. Check the existing route and read the actuator manufacturer's permitted pulse range and neutral requirements. Save your setup before changing any calibration. A reversible ESC, a unidirectional ESC and a positional servo need different procedures. Follow the manufacturer's arming and calibration instructions for an ESC rather than using a servo example as a substitute.

## Adjust the output mapping in Hardware

1. Establish a Ready session and open **Hardware → PWM outputs**. Locate the output by its number and any local alias.
2. Confirm that the calibration fields are available and inspect the existing minimum, maximum and inversion.
3. With the equipment safely isolated, edit the mapping values to suit the verified electrical and mechanical requirements. Keep the minimum below the maximum.
4. Allow the application to synchronize the edited fields. PWM calibration edits have their own verified write workflow and are not ordinary Router drafts. Wait for confirmation before editing another aspect of the setup or relying on the changed mapping.
5. Check the reported PWM value where telemetry is available. If necessary, inspect the exact `PWMn_MIN`, `PWMn_MAX` and `PWMn_INV` values in Parameters.
6. Reconnect or enable the actuator only under controlled conditions. Test a small range of movement first, then carefully approach the permitted limits. Check return to the intended resting condition.

{% capture tip %}
Record a meaningful local alias, such as `Hatch servo` or `Port steering`, once you have confirmed the wiring. Aliases help identify signals across the application, but do not change the endpoint's number or firmware configuration.
{% endcapture %}
{% include admonition.html type="tip" title="Name outputs after the equipment they control" body=tip %}

## Read output telemetry correctly

The PWM output monitor shows controller-reported pulses when the required telemetry is received. On the referenced azipod firmware, `SERVO_OUTPUT_RAW` supplies readings for channels 1–16. Do not assume every logical endpoint has a streamed reading. A missing value does not prove that the output is disabled. A reported pulse is not proof of a functioning servo, correct voltage, adequate power or movement at the linkage.

The output bar is a presentation of the reported signal relative to the configured range. Use the numerical pulse width and the confirmed calibration when diagnosing unexpected travel. If the app is displaying percentages, switch to microseconds in Settings when comparing with the device's electrical specifications.

## What happens when the receiver signal is lost?

The default Vektor response to detected receiver loss is to disable all PWM outputs. This removes the control pulses rather than mapping a logical neutral value through the calibration settings. The supply voltage to connected equipment may remain present. A powered actuator may hold its position, release it or perform its own signal-loss response according to its design.

{% capture loss %}
A missing pulse is not the same as a 1500 µs pulse, and an unavailable or stale reading in the PWM monitor is not proof of signal removal. Test the actual receiver-loss response with moving equipment isolated. Further failsafe features are planned for future firmware development.
{% endcapture %}
{% include admonition.html type="caution" title="Disabled signal does not guarantee a stopped mechanism" body=loss %}

See [Receiver loss and failsafe behaviour]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour) for the workbench procedure.

## Troubleshooting

| Symptom | Possible explanation and check |
| --- | --- |
| Receiver value changes, PWM does not | Check the applied route, component readiness and telemetry availability. |
| Output pulse is different from the input | Check the component calculation and the output mapping. |
| Motor runs in the wrong direction | Follow the drive and ESC commissioning procedure. Check mechanical direction and the correct inversion stage. |
| Servo binds near the end of travel | Remove power and inspect linkage geometry. Establish safe travel and recalibrate using the device's permitted range. |
| Calibration is marked invalid | Check that both endpoints are whole values within 500–2500 µs and minimum is below maximum. |
| PWM output has a valid pulse but nothing moves | Inspect physical connector availability, power, signal wiring and the device itself. |
| Write is rejected or unconfirmed | Keep the equipment isolated, refresh the device state and inspect the actual confirmed values before retrying. |

{% capture checks %}
- The destination is assigned to the intended physical connector.
- The output has a single route producer.
- The confirmed pulse range and inversion are suitable for the equipment.
- Mechanical travel, resting position and direction have been safely verified.
- Loss of input and recovery behaviour are understood for this installation.
- A new configuration backup records the verified mapping.
{% endcapture %}
{% include checklist.html title="Physical output verification" body=checks %}

For the earlier stages of the command path, return to [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}) and [Choose what each control does]({{ '/manual/routing/' | relative_url }}). For the application overview, see [Hardware]({{ '/app/hardware/' | relative_url }}).
