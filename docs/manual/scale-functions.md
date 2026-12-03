---
title: Bring scale functions to life
description: Choose between direct control, triggered functions and timed movements for auxiliary equipment.
permalink: /manual/scale-functions/
---

A working crane, opening hatch or rotating radar can give a model ship a character of its own. Vektor allows you to operate these features alongside propulsion and navigation, using the same Router that connects the main drives. The Sequencer adds a way to describe movements in time instead of requiring a separate transmitter control for every actuator.

## Choose the simplest suitable control

Not every scale feature needs a sequence. If a hatch should follow a proportional transmitter control, a direct route from a receiver channel to its servo output may be enough. If you want it to open slowly, pause and close again after one switch movement, a sequence is a better fit.

| Method | What it does | Example |
| --- | --- | --- |
| Direct route | Passes a source signal to a destination, with physical output mapping where applicable | Manually position a crane arm |
| Triggered function | Requests a supported firmware action when an input meets configured conditions | Select a navigation mode |
| Sequencer | Generates a programmed series of output values over time | Open hangar doors, wait, then deploy a platform |

A Functions slot is not a general-purpose lighting output. It requests one of the actions supported by the installed firmware. A Sequencer lane, by contrast, can generate a servo command or a logical on/off signal and publish it as a Router source. See [Triggered functions]({{ '/manual/triggered-functions/' | relative_url }}) for the distinction.

## From a movement to a programme

A **lane** (called a track in parts of the interface) represents one programmed output. A **block** describes what that output should do during a specified duration. A **trigger** requests playback when a routed signal enters or leaves an interval. Several lanes can share a clock, so their movements begin at a common time, or use independent clocks for separate activities.

For example, consider a rescue boat display with a door and a lowering mechanism. Rather than moving both servos immediately, the door lane can begin with a gradual opening movement while the lowering lane waits. The delay is a programmed time allowance, not a sensor indicating that the door has opened. If the door jams, the second lane does not automatically know about it.

{% capture callout %}
The Sequencer is a timed output generator. A programmed delay, a reported output pulse or a completed block does not confirm the physical position of an actuator. Use suitable mechanical safeguards or a separate hardware interlock where equipment must not move until another mechanism is physically clear. The Sequencer is not a safety-rated interlock or an emergency stop.
{% endcapture %}
{% include admonition.html type="caution" title="Timing is not position feedback" body=callout %}

## Plan the electrical and mechanical installation

Identify how each feature is controlled. A standard RC servo normally accepts a pulse signal, whereas a lamp, pump or motor may require a suitable RC switch, driver or speed controller. The Sequencer's On/off lane generates logical values 0 and 1, which become routed pulses of 1000 and 2000 µs. It does not turn a PWM signal connector into a power supply, relay contact or general-purpose digital pin. Check the receiving device's switching threshold, polarity, supply requirements and current rating. Power accessories from a supply appropriate to their load, following the board and accessory wiring documentation.

Before assigning any route, record which physical connector controls which mechanism, and identify the safe idle condition. For a lamp, that might be Off. For a servo, it could be a closed hatch position. For a motor, it must be a verified stop command. Do not assume that 1500 µs is safe for every device or that a logical Off will always turn a particular accessory off after physical mapping.

{% capture callout %}
Isolate propulsion and auxiliary actuator power while changing settings or routes. Secure heavy or spring-loaded mechanisms, remove loads where practicable and arrange a physical means of cutting actuator power. Disconnecting the app, stopping a sequence or disabling its module is not electrical isolation. A servo may move or hold torque whenever a signal or its supply returns.
{% endcapture %}
{% include admonition.html type="danger" title="Prepare moving equipment for workbench tests" body=callout %}

## Estimate the required capacity

Count one lane for each independently programmed output. Count the blocks within each lane, including waits. A small sequence might use a single lane with three blocks. A coordinated door, platform and warning lamp might use three lanes, each with several blocks. The controller also has a total pool of blocks shared across all lanes, so the maximum per lane is not the number available to every lane simultaneously.

| Standard workspace size | Lanes | Blocks per lane | Total block pool |
| --- | ---: | ---: | ---: |
| 4 lanes (Light) | 4 | 16 | 48 |
| 16 lanes (Expanded) | 16 | 32 | 256 |

When connected, the firmware reports its actual capacity. Choosing the larger workspace offline does not upgrade the controller. Routing also has a separate limit of 32 slots shared with propulsion, functions and other equipment. A four-lane sequence with four physical outputs and one shared trigger needs five routes, in addition to the routes already used by the vessel. There is no need to allocate a route for every block.

## Plan a repeatable workbench test

Start with a single movement, preferably without the mechanism attached. Establish the safe physical output range using [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}). Then programme the movement within that range, preview it offline, review the return to idle, and test the resulting command on the controller before connecting the mechanism. Add additional features only after the simple sequence is understood.

Keep a record of the intended lane names, idle values, clock modes and trigger assignments. A parameter backup of the commissioned controller is useful, but a written wiring and movement plan makes that backup meaningful when you return to the model months later.

Continue with [Time a sequence of movements]({{ '/manual/sequences/' | relative_url }}) to build your first programme. The [Sequencer workspace]({{ '/app/sequencer/' | relative_url }}) explains all editor controls.
