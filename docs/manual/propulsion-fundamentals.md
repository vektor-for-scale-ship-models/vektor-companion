---
title: Understanding propulsion and manoeuvring
description: Learn how thrust, drive geometry and routed control signals work together.
permalink: /manual/propulsion-fundamentals/
---

A conventional model ship has a motor that pushes the hull forward and a rudder that changes its direction. A vessel with steerable pods, Voith Schneider propellers or transverse thrusters can produce forces in other directions as well. Vektor provides separate control components for these systems so that you can work with the characteristics of the installed drive rather than attempting to reproduce all of its behaviour with transmitter mixing.

## Think in forces rather than servo positions

**Thrust** is a force acting on the hull. The direction of that force and the point at which it acts determine the resulting motion. A boat can move forward or backward (surge), sideways (sway), or rotate about its vertical axis (yaw). It can also combine these motions. Water resistance, wind, current and inertia influence the actual response.

| Motion | Meaning on a model ship | Example |
| --- | --- | --- |
| Surge | Along the hull's fore-and-aft axis | Moving ahead to leave a berth |
| Sway | Across the hull | Moving sideways towards a quay |
| Yaw | Turning the bow left or right | Rotating in a confined basin |

A force applied away from the centre of the hull may produce a turning moment as well as translation. A bow thruster pushing the bow to starboard tends to rotate the hull as well as move it sideways. A stern thruster pushing the stern in the opposite direction can reinforce that rotation. When both push sideways in the same direction, they can help translate the hull, although unequal forces and distances can still cause rotation.

{% capture callout %}
A drive display may show a normalized demand, a calculated angle or a commanded pulse. None of these proves how much force is being produced. Propeller geometry, motor speed, battery condition, mechanical resistance and the surrounding water all influence actual thrust.
{% endcapture %}
{% include admonition.html type="info" title="A thrust arrow is a request, not a force measurement" body=callout %}

## Choose the main propulsion family

| Drive | How it changes the force | What must be commissioned |
| --- | --- | --- |
| Azipod (AZI) | Turns the propeller assembly about its steering axis, with motor output controlling thrust | Steering travel, offset, ESC stop and direction, paired routes |
| Voith Schneider propeller (VSP) | Changes the cyclic pitch of blades using two control axes, while a rotor turns | Rod centres, travel limit, rotation, vector mapping, shaft speed |
| Tunnel thruster | Produces a transverse force through the hull | Stop pulse, neutral interval, travel, direction and optional heading geometry |

Choosing the **Propulsion type** under **Vessel → Layout** is the Vektor equivalent of changing the frame type in ArduPilot. It tells the controller which main propulsion system to use. Tunnel thrusters are separate components and are not another main propulsion layout. Do not select a layout simply because its drawing resembles the hull: identify the actual equipment first. The installation preview in Settings is a presentation aid, not the physical geometry used by navigation.

{% capture callout %}
The propulsion layout tells the controller which drives are installed and how they are arranged. Heading hold and dynamic positioning (DP) rely on that arrangement to command the drives. If the selected layout and the model differ, a correction can push or turn the vessel in the wrong direction.

**Before enabling heading hold or DP, check that each drive moves as shown in the configurator.** Follow the safe commissioning steps below and compare the indicated movement with the model, including the direction and travel of VSP rods and the direction and angle of azipod rotation. In **Hardware → PWM Outputs**, set the PWM limits to keep each actuator within its safe travel and use **Inverted** if a channel moves in the opposite direction. Recheck the movement after each adjustment. See [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}).
{% endcapture %}
{% include admonition.html type="caution" title="Match the propulsion layout and drive movement to the model" body=callout %}

{% include reference-figure.html image="union-sapphire" %}

## Follow the signal all the way through

The Router is the main difference from common ArduPilot workflows. You select which sources feed a drive, then select which physical PWM destinations receive the drive's calculated outputs. Configuring a drive does not connect it automatically.

For example, a two-axis stick can feed a pod's X and Y inputs. The pod component converts the requested direction and magnitude into steering and motor commands. Two further routes connect those commands to separate physical PWM channels. The final PWM mapping transforms the logical commands into pulses suitable for the installed servo and ESC.

A direct receiver-to-PWM connection bypasses this processing. It will not use the component's alignment, neutral or other safeguards. Use the intended component paths where those behaviours are required.

{% capture callout %}
A transmitter setting changes what enters the controller. A component setting changes how that command is interpreted. A PWM setting changes the final electrical output. A wrong setting at one stage should not be hidden by an unrelated adjustment at another stage.
{% endcapture %}
{% include admonition.html type="info" title="Three different adjustments" body=callout %}

## Commission one stage at a time

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

1. Record your drive type, port/starboard identity, mechanical limits, motor controller pulse convention and the actual board connectors.
2. Select the corresponding vessel layout and read the controller's parameters. Activate boot-latched changes with a reboot where required.
3. Check raw receiver inputs at neutral and through their intended range. Do not assume the inherited ArduPilot RC calibration rescales the Router inputs.
4. Review the intended input and output routes. Apply them only after checking all existing assignments.
5. Establish safe physical PWM limits and correct stop pulses with motor power isolated.
6. Configure the component's mechanical limits and control behaviour. Start with one actuator at a time.
7. Check reported outputs against the intended command, then confirm actual movement in controlled conditions.
8. Check neutral, signal loss and recovery according to the installed drive's supported interlocks. Do not begin assisted navigation until manual operation is understood and reliable.

## Manual operation and assisted manoeuvring

In manual operation the receiver provides demands, while propulsion components can still limit motion, require neutral or prevent thrust until alignment is satisfactory. For an assisted mode, check **Reasons** in DP and the drive's authority status to see whether the drive has accepted automatic control.

Keep initial commissioning in Free mode. Once manual motion and stop behaviour are verified, follow [navigation commissioning]({{ '/manual/navigation-commissioning/' | relative_url }}) to check the direction of automatic corrections and confirm which drives accept them.

{% capture checks %}
- Identify every drive and its actual physical connector.
- Record the safe electrical stop pulse for each ESC.
- Confirm receiver directions and neutral values.
- Save a configuration backup.
- Establish a reliable means of isolating propulsion power.
{% endcapture %}
{% include checklist.html title="Before moving to the drive-specific chapters" body=checks %}

## Related chapters

[Steer with azipods]({{ '/manual/azipods/' | relative_url }}) · [Set up Voith Schneider drives]({{ '/manual/vsp/' | relative_url }}) · [Use bow and stern thrusters]({{ '/manual/thrusters/' | relative_url }}) · [Propulsion workspace]({{ '/app/propulsion/' | relative_url }}) · [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }})
