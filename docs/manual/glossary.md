---
title: Glossary
description: Plain-language definitions of common Vektor, radio, propulsion and navigation terms.
permalink: /manual/glossary/
---

Use this reference when a term in the manual is unfamiliar. The definitions describe how the terms are used in Vektor and model ship commissioning. Follow the links for the full operating principle and configuration procedure.

## Configuration and communication

| Term | Meaning |
| --- | --- |
| Application / ground station | Vektor, the interface used to configure the controller and inspect reports. The firmware runs separately on the controller. |
| Firmware | Software executing inside the controller. Its release determines available features, parameters and behaviour. |
| Bootloader | Small startup program that prepares the controller to run its application. |
| Boot-latched | A stored setting read at startup; a verified write may require reboot before it affects operation. |
| DFU | Device Firmware Upgrade, the USB programming mode used by the supported Windows updater. |
| Parameter | Named configuration value exposed by the firmware. Metadata describes its intended meaning, units and supported values. |
| Draft | Local proposed value or editor configuration, not necessarily stored on the controller. |
| Readback | Reading a value reported by the controller after a write to check acceptance. |
| Snapshot | A set of received configuration or observation values at a particular stage of a session. Not necessarily simultaneous. |
| MAVLink | Message protocol used between the app and controller. |
| Heartbeat | Repeated MAVLink identification/status message used to establish and monitor a session. |
| Ready | Communication and configuration session state, not permission to move equipment. |
| UART | Serial communication interface. Its electrical connections and firmware protocol role must match the equipment. |
| Baud rate | Serial signalling speed. Both ends of a serial link must use compatible settings. |
| UDP | Network datagram transport used by the native MAVLink listener. |
| CAN / DroneCAN | Shared communication bus and a protocol for communicating with devices on it. |
| MAVLink FTP | File transfer protocol used by **Hardware → Storage** when the controller advertises FTP capability. |
| MCP | Model Context Protocol; the optional desktop interface for AI inspection and local draft preparation. |

Read [Connect to your boat]({{ '/getting-started/' | relative_url }}) and [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}).

## Radio, routing and outputs

| Term | Meaning |
| --- | --- |
| RC | Radio control, including received channel commands. |
| Channel | Numbered receiver signal representing a control or mixed transmitter command. |
| PWM | Pulse-width modulation. In the servo-control context, pulse duration expresses a command. |
| Failsafe | Response to loss of valid control. By default, Vektor disables all PWM outputs on detected receiver loss. Further failsafe functionality is planned. |
| Disabled PWM output | An output no longer transmitting PWM control pulses. It does not imply a neutral command or disconnected equipment power. |
| µs | Microsecond, one millionth of a second. Common unit for servo pulses. |
| Neutral | Command corresponding to centre or stop for the particular configured component. Not necessarily the physical ESC stop pulse. |
| Deadband | Range in which small input changes or error are ignored by a particular control calculation. |
| Router | Vektor's explicit source-to-destination signal connection system. The central difference from common ArduPilot workflows. |
| Source / destination | A signal producer and its consumer, respectively. |
| Route slot | Stored source/destination pair, represented by RTn_SRC and RTn_DST. |
| Logical output | Command at a firmware endpoint, before physical output mapping where applicable. |
| Physical output | The actual board connection or the signal it produces. A reported pulse is not physical movement feedback. |
| Inversion | Reversal of a command mapping. Component inversion and physical PWM inversion act at different stages. |
| VFN | Routed triggered-function slot, such as a supported enable action or navigation mode selection. |

Read [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}), [Choose what each control does]({{ '/manual/routing/' | relative_url }}) and [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}).

## Propulsion and automation

| Term | Meaning |
| --- | --- |
| ESC | Electronic speed controller for a motor. |
| Azipod / AZI | Steerable propulsion unit; Vektor's supported limited-angle command and motor-control model. |
| VSP | Voith Schneider propulsion, using cyclic blade movement to direct thrust. |
| Rotor / shaft RPM | Revolutions per minute. A measured speed, not a throttle percentage. |
| Governor | Feedback controller that adjusts throttle towards a requested shaft speed. |
| Open loop | Control without measurement-based correction of the controlled quantity. |
| Closed loop | Control that uses measured or estimated feedback to correct the command. |
| Slew rate | Limit on how quickly a command changes over time. |
| Alignment | Relationship between requested and estimated pod steering direction; not necessarily measured angle. |
| Inhibition / interlock | Condition preventing an action until applicable requirements are met. |
| Sequencer | Stored programme of timed output changes. |
| Lane / track | One sequence output with its own blocks and settings. |
| Block | Set, Ramp or Wait instruction in a lane. |
| Idle | Configured lane output outside its active programme, according to playback behaviour. |
| Shared / independent clock | Lanes that run on a common timing cycle, or on individually triggered and timed cycles. |
| Trigger | Input condition requesting a function or sequence action. |

Read [Understanding propulsion and manoeuvring]({{ '/manual/propulsion-fundamentals/' | relative_url }}) and [Bring scale functions to life]({{ '/manual/scale-functions/' | relative_url }}).

## Navigation

| Term | Meaning |
| --- | --- |
| Port / starboard | Left and right respectively when facing towards the bow. |
| Surge | Forward or backward vessel movement. |
| Sway | Sideways vessel movement. |
| Yaw | Rotation about the vessel's vertical axis. |
| Heading | Direction the bow points. |
| Course over ground | Direction of movement over the earth, not necessarily the heading. |
| IMU | Inertial measurement unit, providing acceleration and rotation observations. |
| Compass fitness | A criterion describing the magnetic-field fit during compass calibration, not a heading error in degrees. |
| Six-position calibration | Stationary accelerometer measurements with gravity acting in six different directions relative to the installed controller. |
| EKF | Extended Kalman Filter, estimating vessel state from a model and sensor observations. |
| GNSS / GPS | Satellite navigation system; GPS is one GNSS constellation. |
| Heading Hold | Assistance requesting correction towards a heading target, subject to readiness and supported actuator authority. |
| DP | Dynamic Positioning, assistance aimed at maintaining a position and heading. Check DP and drive status for translation ownership. |
| Control allocation | Distribution of requested forces and turning moments among available propulsion components. |
| Saturation | A requested command reaches an allowed limit. |
| Supervisor | Logic deciding effective navigation state and readiness conditions. |
| Authority / ownership | Permission or acceptance of automatic commands by a participating component. Not proof of physical thrust. |
| Rearm | Deliberate recovery procedure required after certain faults or ownership losses. |

See [Hardware — Calibration]({{ '/app/hardware-calibration/' | relative_url }}) for sensor calibration controls. Read [Understanding vessel movement]({{ '/manual/vessel-movement/' | relative_url }}) and [Understand navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}).

## Instruments and diagnostics

| Term | Meaning |
| --- | --- |
| Telemetry | Information reported from the controller or receiver to another device. |
| Hz | Reports or cycles per second, depending on context. A report rate is not necessarily a control-loop rate. |
| Freshness | How recently a valid telemetry value was received. Once its timeout passes, the app reports it as stale or unknown. |
| Stale | A previously received observation no longer within its expected age limit. |
| Unknown | No usable observation; must not be interpreted as measured zero. |
| Reason mask / bitmask | Integer whose individual bits encode separate conditions. |
| CRC | Cyclic redundancy check, used to detect certain packet corruption. Not proof of sensor correctness or sender identity. |
| Baseline | Recorded known configuration or normal observations used for comparison. |

Read [Understand telemetry]({{ '/manual/telemetry-basics/' | relative_url }}) and [Find a fault]({{ '/manual/faults/' | relative_url }}).
