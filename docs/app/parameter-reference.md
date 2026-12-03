---
title: Parameter reference index
description: Find Vektor-specific and inherited ArduPilot parameters by family, with repeated entries explained together.
permalink: /app/parameter-reference/
---

Vektor uses both its own application parameters and parameters provided by the ArduPilot libraries. They serve different purposes. The Router, propulsion components, Functions, Sequencer and navigation controllers have their own configuration. Inherited library settings mainly describe sensors, communication, the board and related services. Not everything found in a stock ArduPilot vehicle applies to Vektor.

Use this reference when you know a parameter name but want to understand its purpose. For instructions on editing settings and verifying writes, start with [Parameters]({{ '/app/parameters/' | relative_url }}). For navigation commissioning and suggested starting ranges, read [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}).

{% capture context %}
The bundled catalogs contain **2,185 Vektor-specific names** and **1,842 inherited library names**, for a total of 4,027 distinct names. These are reference entries, not a count of the parameters your controller must advertise. The connected controller is authoritative for availability and actual values. A known parameter name does not prove that the corresponding function is implemented or enabled.
{% endcapture %}
{% include admonition.html type="info" title="Two separate catalogs" body=context %}

## Vektor-specific configuration

| Reference | What you will find | Entries |
| --- | --- | ---: |
| [Routing and functions]({{ '/app/parameters/vektor-routing/' | relative_url }}) | `RTn_SRC`, `RTn_DST`, `PWMn_MIN`, `PWMn_MAX`, inversion, function slots and trigger bounds | 211 |
| [Propulsion]({{ '/app/parameters/vektor-propulsion/' | relative_url }}) | Main propulsion, azipod calibration, VSP geometry, governor, bow/stern thrusters and roll stabilization | 94 |
| [Navigation]({{ '/app/parameters/vektor-navigation/' | relative_url }}) | VNAV enables, targets, heading and DP gains, allocation, reserved parameters | 49 |
| [Sequencer]({{ '/app/parameters/vektor-sequencer/' | relative_url }}) | Module, lane and block settings, capacity and stored programme fields | 1,762 |
| [Telemetry and system]({{ '/app/parameters/vektor-system/' | relative_url }}) | Receiver telemetry mapping, measurement reporting, Vektor log records and format marker | 69 |

## Inherited ArduPilot library configuration

The inherited catalog is based on the bundled Rover library reference. Some descriptions discuss aircraft or stock vehicle behaviour because that is their original context. This is not a statement that Vektor implements those functions. The upstream library revision is not established by this metadata, so its defaults and numerical advisory ranges are deliberately omitted.

| Reference | What you will find | Entries |
| --- | --- | ---: |
| [Attitude and compass]({{ '/app/parameters/ardupilot-attitude/' | relative_url }}) | AHRS, compass orientation/calibration and inertial sensors | 349 |
| [GPS and EKF]({{ '/app/parameters/ardupilot-position/' | relative_url }}) | Receiver configuration, antenna position, fusion, source selection and estimator settings | 150 |
| [Receiver]({{ '/app/parameters/ardupilot-radio/' | relative_url }}) | RC channel calibration, options and overrides | 100 |
| [Communication]({{ '/app/parameters/ardupilot-communication/' | relative_url }}) | Serial ports, MAVLink channels and CAN | 531 |
| [Board and logging]({{ '/app/parameters/ardupilot-system/' | relative_url }}) | Board options and inherited logger settings | 63 |
| [Simulation]({{ '/app/parameters/ardupilot-simulation/' | relative_url }}) | Library simulation options, not real-vessel tuning instructions | 649 |

## Reading a repeated parameter name

Many settings have an identical purpose for multiple numbered components. For example, `PWM1_MIN` and `PWM2_MIN` both describe the physical pulse corresponding to a logical 1000 µs command, but for different outputs. Rather than explaining the same behaviour 32 times, the reference writes `PWM[1–32]_MIN`. Square brackets are documentation notation; the real parameter names do not contain brackets. Commas identify individual indices or ranges when not all indices are present.

A family description does not imply identical stored values. For example, a port VSP and starboard VSP must have their own measured positions, even though the corresponding parameters perform the same kind of job. The tables retain different catalog defaults, constraints and descriptions where appropriate. Where inherited entries have meaningful differences, they remain separate.

The [exact-name CSV index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) gives the individual parameter name, catalog origin, reference page, section ID and metadata status. Open it in a text editor or spreadsheet program and search for the exact identifier. The page and section columns tell you where to read its explanation. No network service is required.

{% capture context %}
The Router is the part of Vektor that differs most from common ArduPilot workflows. Changing inherited RC calibration does not rescale the raw Router input. Inherited RC auxiliary options are not the Vektor Functions editor, and physical output calibration is performed with the Vektor PWM settings. Select and verify the actual signal routes before changing unrelated library parameters.
{% endcapture %}
{% include admonition.html type="info" title="Use the correct configuration layer" body=context %}

## Interpreting defaults, ranges and status

A catalog default is the value supplied in the bundled firmware metadata, not necessarily the value currently stored on your controller. It may also be a deliberately unconfigured value. For example, a zero heading gain or zero DP speed limit is not a complete navigation setup. **Not supplied** does not mean zero.

The catalog's range and enumeration fields provide advisory values. Some constraints appear only in the description or depend on another setting, physical geometry or a capability profile. The safe mechanical travel of a servo is usually narrower than the permitted numerical PWM range. A permitted number is not necessarily a good number for your boat.

Vektor-specific entries can be operational, reserved, deprecated or system fields. An operational label does not mean every parameter should be edited: capability fields and format markers are normally left unchanged. Reserved fields do not establish an active control function. Deprecated fields must not be used as shortcuts around readiness checks.

Inherited entries are library references. Treat their original descriptions as lookup material and prefer the task-oriented Vektor manual for changes to a real vessel.
