---
title: Understanding control signals
description: Understand receiver channels, pulse values and the stages between your transmitter and the equipment on board.
permalink: /manual/control-signals/
---

Before assigning controls to your model, it helps to understand what travels through Vektor. A control signal is a numerical instruction. It can represent a stick position, a switch position, a requested thrust direction or the desired position of a servo. The meaning depends on where the signal is used.

The controller can pass a signal directly to an output or use it as an input to a component that calculates new signals. This distinction is the foundation of the Router, and it is particularly useful on ships with unusual propulsion systems or several independently controlled mechanisms.

## From the transmitter to the receiver

A transmitter measures the position of its sticks, switches and other controls. It sends channel values to the receiver. The channel number is not necessarily the same as the number printed beside a physical control on the transmitter. Transmitter programming, channel assignments and mixing determine what appears on each channel.

Vektor identifies receiver inputs as `RC1` through `RC18`. This is the Router's addressable input range, not a promise that every receiver supplies eighteen channels. Inspect the RC input monitor to find the channels available on your installation.

A receiver using a serial protocol can report many channels over a single data connection. There does not need to be a separate physical receiver wire for every channel. Vektor presents these channels as pulse-width values even when the receiver protocol transmits encoded digital data rather than individual servo pulses.

## What the numbers mean

Pulse widths are expressed in microseconds (µs). One microsecond is one millionth of a second. A conventional servo control signal uses the duration of a pulse to convey a command. Pulse width is not the same as the repetition rate of that pulse, and it is not the voltage, motor current or motor speed.

The following values illustrate a conventional radio setup. Your transmitter may use different endpoints or reverse the direction of a channel.

| Example signal | Typical interpretation for a centred stick | Typical three-position switch interpretation |
| --- | --- | --- |
| 1000 µs | One end of travel | Low position |
| 1500 µs | Centre | Middle position |
| 2000 µs | Other end of travel | High position |

A value of 1500 µs is not universally a safe or neutral command. Some equipment expects a low pulse for stop, and some uses a calibrated neutral that is not exactly 1500 µs. A motor controller and a servo may interpret the same pulse in entirely different ways.

{% capture concept %}
A receiver value of 1750 µs tells you what the receiver is reporting. It does not tell you how many degrees a rudder has turned, how much thrust a drive produces or whether a motor is running. Those relationships depend on subsequent processing and the physical equipment.
{% endcapture %}
{% include admonition.html type="info" title="A command is not a measurement" body=concept %}

{% include reference-figure.html image="servo-pwm" %}

### Raw input versus calibrated output

The Router uses the raw receiver pulse values. This is a particularly important difference for readers familiar with ArduPilot. The inherited `RC1_MIN`, `RC1_MAX`, `RC1_TRIM` and other ordinary RC calibration settings are not a general-purpose rescaling stage for Router inputs. Check the actual values your transmitter produces rather than assuming the raw input has been normalized by an inherited calibration.

Output calibration is a separate stage. For example, `PWM1_MIN` and `PWM1_MAX` describe the physical pulse corresponding to the routed values 1000 and 2000 µs. `PWM1_INV` reverses that mapping. Changing these settings does not change the receiver channel or the input to an upstream component.

The [physical outputs chapter]({{ '/manual/physical-outputs/' | relative_url }}) explains how to set appropriate limits. For components such as a thruster or an azipod, also consult the component's own input, neutral and geometry settings. There is no single calibration procedure that replaces all of these stages.

### Display units

The application offers alternative signal display formats in **Settings → RC & PWM**. A percentage or a bar is a convenient presentation of a pulse value, not a new type of command. When comparing input values with a function activation range or PWM calibration, use microseconds so that both numbers refer to the same units.

## Three common signal paths

A direct path is appropriate for equipment that already interprets an ordinary control signal, such as a simple auxiliary servo. A component-mediated path is appropriate when the controller must calculate how the equipment should respond. A function path interprets a signal as a request for a built-in action instead of passing it to a physical output.

| Path | Example connection | What happens |
| --- | --- | --- |
| Direct | `RC4` → `PWM5` | A receiver channel supplies a logical output value, which is mapped to the physical PWM signal. |
| Through a component | `RC3` → `THRBOW.IN`, then `THRBOW.OUT` → `PWM6` | The bow thruster component processes the input and supplies a separate output signal. |
| Triggered function | `RC7` → `FUNC1.IN` | A configured function evaluates the incoming value against its trigger settings. |

These are examples, not factory assignments. Your receiver channels and physical output connections may differ. The second example consumes two route slots because the component input and output are distinct connections. A function needs its own configuration in addition to the route supplying its input.

{% capture detail %}
A component may use several inputs to calculate several outputs. For example, a VSP component receives axis commands and has separate rod outputs. A single input change can affect more than one output. This is intentional and is not equivalent to routing a transmitter channel directly to each servo. The component defines the relationship between the requested motion and the actuator commands.

The Router also accepts outputs of supported components as signal sources. In that case the source value is generated within the controller rather than arriving directly from the receiver. The application cannot infer all internal values from the original receiver pulse. Use available component telemetry to inspect what the component actually reports.
{% endcapture %}
{% include details.html title="Advanced: component inputs and outputs" body=detail %}

## Neutral, range and deadband

A neutral position is the value that a particular control system interprets as no requested movement. A range describes the values over which the control can operate. A deadband is a small interval in which the component deliberately ignores small deviations, often around neutral. It can prevent minor stick fluctuations from causing unintended motion.

These concepts belong to the component that interprets the signal. For example, a thruster's input deadband is not the same as a servo's physical travel limit. Do not enlarge a deadband to compensate for a binding linkage, and do not adjust PWM limits to hide a wrongly assigned radio channel. Identify the stage where the problem originates.

## Check the signal before assigning it

{% capture warning %}
Keep propulsion and moving mechanisms safely isolated during signal identification. Moving a stick or switch may already command equipment through an existing route, even when you are only looking at an input monitor.
{% endcapture %}
{% include admonition.html type="danger" title="A monitor does not inhibit outputs" body=warning %}

1. Connect the receiver and controller, then establish a Ready application session.
2. Open **Hardware** and locate the RC input readings.
3. Move one control at a time. Note every channel that changes, including any channels affected by transmitter mixes.
4. Record the low, centre (where applicable) and high readings, and note the direction of movement.
5. Release the control and check whether it returns reliably to the expected position.
6. If the receiver reports no valid data, investigate the connection and receiver configuration before creating routes.

| Control on transmitter | Channel | Low | Centre | High | Intended use |
| --- | --- | --- | --- | --- | --- |
| Example two-axis stick, horizontal | RC4 | 1002 | 1498 | 1996 | Auxiliary servo |
| Example three-position switch | RC7 | 1000 | 1500 | 2000 | Navigation selector |

Create your own record rather than copying these example readings. It is useful when selecting function thresholds and when investigating unexpected operation after transmitter programming changes.

## Loss of receiver control

When Vektor detects receiver loss, all PWM outputs are disabled by default, regardless of whether the output receives a direct receiver route or a calculated component command. This is different from commanding neutral. The device connected to the PWM pin determines what happens when its control signal disappears.

Further failsafe behaviour is planned for future firmware development. Check the receiver configuration, signal removal and recovery using the [receiver-loss procedure]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour).

## Missing and stale data

An empty reading or a dash means the application has no usable current value for that field. It does not mean zero thrust or a neutral control position. A live reading can also belong to the currently applied route while the table shows an edited destination that has not been applied yet.

A correct signal on the screen is evidence about one stage of the system, not a complete commissioning result. The next step is to connect the signals and verify each stage of the path.

Continue with [Choose what each control does]({{ '/manual/routing/' | relative_url }}). For receiver-specific setup, see [Find your sticks and switches]({{ '/manual/radio/' | relative_url }}).
