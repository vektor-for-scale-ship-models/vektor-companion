---
title: Understanding Vektor
description: Understand how the controller, radio, Router and application work together before configuring your model.
permalink: /manual/understanding-vektor/
---

Vektor firmware controls scale model ships. Use the companion Vektor app to configure the firmware and inspect the information reported by the controller. Together they let you organise the controls for propulsion, steering and auxiliary equipment without having to treat every servo or motor as an independent receiver output.

You do not need to be familiar with programming to set up a vessel. It does help to understand which part of the system is responsible for each job, particularly before you start assigning your transmitter controls.

## How the parts work together

| Part | Its role on your model |
| --- | --- |
| Transmitter and receiver | Carry your stick and switch positions to the controller as radio control (RC) channels. |
| Controller board | Runs the Vektor firmware and communicates with the connected equipment. |
| Router | Determines which available signals are delivered to which inputs and outputs. |
| Control components | Interpret their assigned inputs and calculate commands for equipment such as propulsion drives or thrusters. |
| Physical outputs | Deliver control signals to equipment such as servos and electronic speed controllers (ESCs). |
| Vektor app | Lets you inspect, edit and apply configuration, and monitor the controller's reported status. |

A receiver channel is a source of information about a control on your transmitter. It is not necessarily the same thing as a physical output channel on the controller. For example, you might use one stick to command the direction of an azipod's thrust rather than to move its steering servo directly. The propulsion component interprets its inputs and calculates the necessary steering and motor commands.

{% capture note %}
The ordinary radio link and the app's communication link serve different purposes. Disconnecting the Vektor app is not a way to stop the propulsion system or turn off the controller. The controller runs its own firmware. By default, detected receiver loss disables all PWM outputs. This removes control signals, not electrical power. More advanced failsafe functionality is planned for future firmware development. See the [receiver-loss guide]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour). Virtual RC and app-controlled test sessions have their own connection and safety requirements.
{% endcapture %}
{% include admonition.html type="note" title="Configuration and control are different" body=note %}

## The main difference from common ArduPilot workflows

If you have previously configured an ArduPilot vehicle, much of the surrounding environment will look familiar. The controller uses MAVLink for communication, exposes parameters, and includes inherited sensor and communication settings.

**The Router is where Vektor differs most from a conventional ArduPilot configuration workflow.** In a typical ArduPilot Rover setup, you assign vehicle functions to servo or motor outputs using parameters such as `SERVOx_FUNCTION`. RC input options can assign additional actions to switches. See the [ArduPilot output functions reference](https://ardupilot.org/rover/docs/common-rcoutput-mapping.html) for the conventional approach.

Vektor instead exposes connections between individual signal sources and destinations through the **Routing** workspace. A route may connect a receiver channel directly to a PWM output, feed a propulsion component, or connect a component's calculated output to the physical output that controls the equipment. A routed input can also trigger a function or a sequence.

This means that configuring a component and connecting it are separate jobs. You can have correctly configured steering limits for a drive, but if the Router does not connect the drive's steering output to the appropriate physical output, the servo will not receive that command through the intended route.

{% capture info %}
A **source** produces a signal. A **destination** receives that signal. A **route** is the connection between them. The firmware stores each route as a source and destination pair (`RTn_SRC` and `RTn_DST`, where `n` is the route slot number).

Many sources, such as receiver channels, can supply more than one destination. Each destination may have only one producer, which avoids conflicting commands. Some sources have additional restrictions. For example, on firmware supporting the azipod actuator interface, each azipod actuator output must connect to a single PWM destination.
{% endcapture %}
{% include admonition.html type="info" title="Three terms you will meet throughout the manual" body=info %}

{% capture advanced %}
The inherited `RCn_MIN` and `RCn_MAX` parameters do not rescale the raw receiver pulses consumed by the Vektor Router. Vektor's routed actions use function slots (`VFNn_TYPE`) and the corresponding route destinations rather than relying on the ordinary `RCn_OPTION` workflow for these actions.

For PWM outputs, parameters such as `PWM1_MIN` describe the physical pulse width generated for a routed value of 1000 microseconds. The receiver input and the resulting output pulse are therefore distinct stages in the signal path.

These distinctions are documented in the Vektor parameter catalog. The inherited ArduPilot settings still have their own purposes, so do not assume that all familiar parameters are irrelevant.
{% endcapture %}
{% include details.html title="For readers familiar with ArduPilot: RC and PWM parameters" body=advanced %}

## What to check before you configure a vessel

{% capture caution %}
Keep motors and moving mechanisms in a safe condition before applying routing or propulsion changes. Where practical, isolate propulsion power while retaining the controller's communication link. A configuration that looks correct on screen is not proof that the equipment is wired correctly or will move in the expected direction.
{% endcapture %}
{% include admonition.html type="caution" title="Work safely at the bench" body=caution %}

{% capture checks %}
- Identify the controller board, installed firmware and vessel layout.
- Record which equipment is connected to each physical output.
- Identify the transmitter sticks and switches you intend to use.
- Save a copy of the current configuration before changing an existing vessel.
- Check the intended signal path and verify the actual movement under safe conditions.
{% endcapture %}
{% include checklist.html title="Before commissioning" body=checks %}

{% capture compatibility %}
Available endpoints, settings and control modes depend on the connected firmware and installed layout. Parameter descriptions provide useful reference information, but a description in the app does not by itself establish that a parameter exists on the connected controller or that a feature is supported by that build.
{% endcapture %}
{% include admonition.html type="compatibility" title="Check the connected firmware" body=compatibility %}

## Next steps

Start with [Connect to your boat]({{ '/getting-started/' | relative_url }}) to establish communication. Once the receiver channels are visible, [Choose what each control does]({{ '/manual/routing/' | relative_url }}) introduces the routing workflow. The [Routing app guide]({{ '/app/routing/' | relative_url }}) is the companion reference for the workspace itself.

For the next level of detail, read [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}), [Choose what each control does]({{ '/manual/routing/' | relative_url }}) and [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}).
