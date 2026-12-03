---
title: Check your boat
description: Identify your hardware, choose the correct vessel layout and work through the initial commissioning checks.
permalink: /manual/meet-your-boat/
---

Commissioning is the process of checking that the controller's configuration matches the equipment actually installed in your vessel. A new model may need a complete setup, while an existing model may only need a check after a repair or firmware update. In both cases, the aim is to establish a known starting point before making changes.

Vektor's **Vessel** workspace helps with this process. It brings together the propulsion layout, suggested connections and the status of several basic system checks. It is not a substitute for checking wiring, direction of travel or mechanical limits yourself.

## Identify your installation

Begin with [Connect to your boat]({{ '/getting-started/' | relative_url }}). Record the controller board model from the physical board or its documentation. Keep the exact firmware release file or name alongside your records.

Next, look at the equipment in the hull. Identify each drive, steering mechanism, receiver, speed controller, tunnel thruster and auxiliary mechanism. Determine which controller connector each signal wire uses. Do not assume that a previous owner or a standard wiring diagram used the same output assignments as your model.

The following is an example of a simple wiring record. Replace the entries with your own installation; it is not a recommended universal pin assignment.

| Equipment | Physical connection | What to record |
| --- | --- | --- |
| RC receiver | Controller serial port | Connector name, firmware serial port number, protocol and power supply. |
| Port drive | Its steering or linkage servo outputs and motor ESC output | Output channel numbers and safe neutral/stop positions. |
| Starboard drive | Its steering or linkage servo outputs and motor ESC output | Output channel numbers and safe neutral/stop positions. |
| Bow or stern thruster | Its own ESC output | Installed position, output channel and intended thrust direction. |
| Auxiliary mechanism | Servo or other compatible output | Output number, safe limits and which transmitter control should operate it. |

{% capture directions %}
Port is the left side of the vessel when facing towards the bow. Starboard is the right side. These names do not change when the vessel is pointing towards you on the pond. Aft means towards the stern. For the twin VSP and AZI layouts, drive 1 is port and drive 2 is starboard according to the parameter descriptions.
{% endcapture %}
{% include admonition.html type="info" title="Use the vessel's own directions" body=directions %}

## Match the propulsion layout

The layout describes the main drives and their arrangement in the vessel. A Voith Schneider propeller (VSP) produces directional thrust by changing the motion of its blades. An azipod (AZI) changes thrust direction by turning the propulsion unit. The controller needs to know which family it is dealing with because the commands and the corresponding actuators differ.

| Vektor layout | Installed equipment | Commissioning starting point |
| --- | --- | --- |
| VSP · AFT | Two aft-mounted VSP units, optionally with a bow tunnel thruster. | 12 baseline routes; two more if the optional bow thruster is selected. |
| VSP · VWT | Two VSP units in a Voith water tractor arrangement. | 12 baseline routes. |
| VSP · Ferry | Two-VSP ferry presentation. | 12 baseline routes. |
| AZI · AFT | Twin aft azipods, with tunnel thrusters configured independently. | Connection guidance, not a pre-filled route preset. |

Choose the layout based on the equipment, not on the closest-looking hull outline. The VSP catalog describes AFT as aft-mounted and VWT as nearer the centre or forward. The app also includes a Ferry choice, but the existence of that presentation does not establish support for all coordinated navigation modes on every firmware build.

{% capture safety %}
[Back up an existing controller]({{ '/manual/save-your-setup/' | relative_url }}) before applying a different layout or replacing routes. Isolate propulsion power and keep moving mechanisms safe. A change to the main propulsion family can make the previous route table unsuitable even if all the physical wires stay connected.
{% endcapture %}
{% include admonition.html type="caution" title="Changing a commissioned vessel" body=safety %}

1. Open **Vessel** and select **Choose layout…** or **Change layout…**.
2. Select the propulsion family, **VSP** or **AZI**, and then the arrangement that matches your boat.
3. For VSP AFT, select the optional bow thruster only if it is installed and you intend to use the corresponding baseline routes.
4. Select **Apply layout**. When connected, this writes and verifies the supported layout settings; when disconnected, it records a local layout choice for preview.
5. If Vektor reports that a reboot is required, safely restart the controller and reconnect before proceeding. Check the reported running propulsion configuration.

See the [Vessel application reference]({{ '/app/vessel/' | relative_url }}) for screenshots of both layout choices, the parameters involved and the distinction between configured and running propulsion.

{% capture variant %}
To use AZI on a connected controller, check that it reports `MAIN_PROP_TYPE` and `AZI_CONF`, and show the AZI workspace in app settings if it is hidden. After applying a connected layout, reboot if prompted and verify the active drive family.
{% endcapture %}
{% include admonition.html type="compatibility" title="Layout availability" body=variant %}

## Understand the recommended connections

Select **Show commissioning** if the checks are hidden. The Vessel workspace lists the recommended routes and explains where the equipment should connect for the selected preset.

The VSP baseline is a useful illustration of the Router. Two transmitter axes and a shared RPM command feed both drives. Each drive then calculates its own output commands. Those commands are routed to the physical PWM channels. The following table describes the bundled VSP preset, not the necessary wiring for every vessel.

| Signal | Destination in the baseline |
| --- | --- |
| RC1 / RC2 | VSP1.IN1 / IN2 and VSP2.IN1 / IN2 |
| RC3 | VSP1.RPM_IN and VSP2.RPM_IN |
| VSP1.OUT1 / OUT2 / RPM_OUT | PWM1 / PWM2 / PWM3 |
| VSP2.OUT1 / OUT2 / RPM_OUT | PWM4 / PWM5 / PWM6 |
| RC4 (optional AFT) | THRBOW.IN |
| THRBOW.OUT (optional AFT) | PWM7 |

These are logical signal assignments. A transmitter may report a different channel order, and your physical wiring may differ. The Router is the part of Vektor that departs most from conventional ArduPilot workflows: configuring an output function is not the whole job. You explicitly connect the sources to the components and the components to their destinations.

For AZI AFT, the supplied guidance calls for assigning both X and Y inputs to each pod and connecting each steering and motor output to its own local PWM destination. X is positive ahead and Y is positive to starboard. Choose the actual RC and PWM channels to match your installation. See [Steer with azipods]({{ '/manual/azipods/' | relative_url }}).

{% capture replace %}
With a connected, synchronized and editable controller, **Load / replace local routes** replaces the local route table with the selected nonempty preset, including clearing slots that the preset does not use. Existing routes for lights, auxiliary functions or sequences may be lost from the draft. It does not write the replacement to the controller until you use Apply in the Routing workspace.

On an existing vessel, compare the suggested routes with your saved configuration rather than replacing them blindly. Review all affected destinations before applying any replacement.
{% endcapture %}
{% include admonition.html type="caution" title="A preset is a starting point, not an automatic setup" body=replace %}

## Work through the commissioning checks

The commissioning panel progresses from communication to receiver, outputs and routes. Its status is based on information available to the app. Use each check to narrow down what still needs attention.

### Connection and receiver

Check that the connection is Ready and that the parameters have synchronized. Open **Hardware → Serial Ports** and verify that the receiver is connected to the port configured as **RC Input**. A warning about no RC Input port or more than one configured RC Input port is a reason to review the wiring and port configuration.

With the transmitter and receiver powered safely, open **Hardware → RC Input**. Move one stick or switch at a time. Write down the channel that changes and its neutral and end values. A count of active channels confirms reception but does not confirm that the right stick controls the right equipment. See [Find your sticks and switches]({{ '/manual/radio/' | relative_url }}).

### Physical outputs

Open **Hardware → PWM Output** to inspect the output signals and review the available calibration settings. PWM (pulse-width modulation) is a common way of communicating a position or speed request to a servo or ESC. The pulse width is expressed in microseconds (µs).

In Vektor, the Router's input values and the actual physical output pulse are separate. For example, `PWM1_MIN` specifies the pulse produced for a routed value of 1000 µs and `PWM1_MAX` the pulse produced for 2000 µs. `PWM1_INV` reverses the mapping. These settings are not the transmitter's channel limits.

A default range of 1000–2000 µs in the metadata is not a guarantee of safe travel for your mechanism. Set suitable limits for the actual equipment. Confirm that a motor remains stopped at its intended neutral or stop signal and that a linkage cannot bind at either end of travel.

### Routes and final verification

Open **Routing**, inspect the route assignments and resolve conflicts before applying changes. A destination must have only one producer. After a successful Apply, review the confirmed route configuration and the signal path through each component. The [Routing chapter]({{ '/manual/routing/' | relative_url }}) explains this process.

{% capture signals %}
An output pulse reported by the controller is evidence of a command, not of physical movement. A correctly reported pulse can coexist with a disconnected ESC, incorrect motor wiring, a stalled servo or a mechanical obstruction. The app's green commissioning indicators cannot detect all of those conditions.
{% endcapture %}
{% include admonition.html type="info" title="Reported state versus physical operation" body=signals %}

## Complete the workbench inspection

{% capture checks %}
- Controller board, firmware release and wiring record are identified.
- The selected layout matches the real drive family and arrangement.
- The original configuration is backed up and required reboots are complete.
- The receiver responds on the expected RC channels.
- The route table is reviewed and free of reported conflicts.
- Output calibration and safe stop positions have been verified against the installed equipment.
- Each actuator's actual direction and travel has been checked under controlled, safe conditions.
- Navigation and automatic functions remain untested until their own commissioning procedures are complete.
{% endcapture %}
{% include checklist.html title="Workbench commissioning checklist" body=checks %}

Once these checks are complete, save a new configuration backup. Continue with [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}), then follow the receiver and propulsion chapters for your equipment. Do not consider the workbench checklist permission to operate on the water without additional testing.
