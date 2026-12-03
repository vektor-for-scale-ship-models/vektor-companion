---
title: Steer with azipods
description: Configure limited-angle pods, steering travel and motor direction safely.
permalink: /manual/azipods/
---

An azipod combines a propeller and a steerable assembly. Rather than relying on a separate rudder, you can direct the propeller's thrust by turning the assembly. Vektor's supported AZI AFT arrangement has two stern pods: AZI1 on the port side and AZI2 on the starboard side.

{% include reference-figure.html image="mackinaw-pod" %}

## How the pod interprets the stick

Each pod receives two routed input axes, X and Y. Together these describe a requested thrust direction and magnitude: positive X is ahead, positive Y is to starboard, as specified in the AZI commissioning guidance. Moving the stick farther from its centre increases the demand. A radial deadband ignores small movements near the centre, regardless of which direction they point.

The controller must find a steering angle within the installed mechanism's travel. It may also choose reverse thrust if the ESC supports it. For example, a reversible pod with limited travel may produce an astern force without physically rotating through a full half turn. The permitted strategy depends on the calibration and direction policy.

{% capture callout %}
With the AZI AFT layout active, compatible controllers can provide steering and thrust for both pods, visual calibration, PWM output reporting, and live pod diagnostics. Check the active layout and available controls in Propulsion.
{% endcapture %}
{% include admonition.html type="compatibility" title="Azipod firmware generations" body=callout %}

## Prepare the mechanical installation

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

Identify the direction of positive thrust, steering servo travel and motor controller type for each pod. Verify the linkage without loading it against its end stops. A servo advertised as 180° or 270° does not guarantee that the installed pod has that entire safe range. Gearing, couplings, wiring and mechanical interference can reduce the usable travel.

The calibration uses a mechanical angle relative to the pod's zero position and an installation offset clockwise from the bow. At mechanical zero, the offset describes the direction of positive thrust relative to the vessel. Mechanical angle and vessel-relative direction are different references. A pod whose positive thrust points aft at mechanical zero may therefore have an offset of 180°, but that must be established on the actual model.

## Connect the inputs and outputs

In Vessel, choose AZI AFT if it matches the installation. Apply the layout, then reboot to activate the boot-latched propulsion settings. The AZI commissioning preset supplies guidance rather than a pre-filled route table.

In Routing, create the four routes for each installed pod. Here is an example of a port pod only. Substitute the channels from your wiring and transmitter record.

| Source | Destination | Role |
| --- | --- | --- |
| RC1 | AZI1.X_IN | First demand axis |
| RC2 | AZI1.Y_IN | Second demand axis |
| AZI1.AZ_OUT | PWM1 | Steering servo |
| AZI1.MOT_OUT | PWM2 | Motor ESC |

Repeat for AZI2 with the intended input channels and two different physical outputs. Each steering and motor source must connect directly to its own PWM destination. Duplicate assignments and missing pairs prevent the intended operation. Apply and verify routes before starting calibration. See [Routing]({{ '/app/routing/' | relative_url }}) for the complete validation workflow.

## Set travel, offset and motor type

Open Propulsion, then Main Drives. Select AZI1 · Port or AZI2 · Starboard. The Visual calibration section provides a preview of the installed travel and output mapping when the required calibration data is available. The advanced fields also expose component settings.

Start with the motor power disconnected. Establish a safe physical PWM range for the steering servo first. Set the mechanical minimum and maximum to match the corresponding logical 1000 and 2000 µs endpoints. The minimum must be lower than the maximum, and total travel must be greater than zero and less than 360°. Use the 180° or 270° choices only if they match the installation; otherwise use Custom.

The ESC type determines the logical stop point. Forward-only stops at 1000 µs, while reversible stops at 1500 µs. Final PWM scaling and inversion determine the physical pulse delivered to the ESC. For example, changing a reversible mapping's endpoints can change the physical midpoint even when its logical stop stays at 1500 µs.

{% capture callout %}
An inversion changes the electrical pulse convention. It can change the stop command of a forward-only ESC into a high-output command. Isolate motor power before editing the ESC type or output mapping. Correct actual motor rotation using the ESC or wiring with power off, according to the equipment manufacturer.
{% endcapture %}
{% include admonition.html type="caution" title="Do not use PWM inversion as a substitute for motor wiring" body=callout %}

Save the calibration draft and read the result. Physical PWM mapping takes effect immediately on controllers that support live calibration. Reboot to apply saved AZI geometry and control settings before the next live test.

## Test the steering and motor

To use live **Visual calibration**, connect over MAVLink 2 to a controller that supports live calibration. Apply the routes and read the complete AZI calibration and PWM settings. Select **Start calibration** and check for **Calibration active** before sending a test command. Offline preview and Demo simulate the controls.

1. With the motor isolated, select the appropriate pod and review the reported steering and motor channels.
2. Save or discard any outstanding calibration draft. Ensure the saved boot-latched settings are active.
3. Select **Start calibration** and wait for confirmation. Start from the centre and move the steering in small steps. Stop if the mechanism binds or the physical motion disagrees with the predicted direction.
4. Compare the commanded logical pulse, calculated output pulse and reported output pulse. The reported value is available for channels 1–16 when the appropriate stream is present. It still is not an angle measurement.
5. Only when the steering and stop pulse are verified, arrange a safe supervised motor test according to the motor and ESC instructions. Use the smallest necessary command; do not assume the app's ±20% test range is safe for every drive.
6. Stop the motor before checking the opposite direction on a reversible ESC. The app waits through zero before reversal. Observe rotation looking from the propeller towards the motor, and independently verify the direction of positive thrust.
7. Select **End calibration**, verify that the motor is stopped and isolate power again before making further changes.

{% capture callout %}
The calibration session targets one pod and does not isolate the rest of the vessel. Keep the other actuators safe. Ending a session, losing communication or leaving the page is not a substitute for confirming the physical motor stop and having a means of cutting power.
{% endcapture %}
{% include admonition.html type="danger" title="Other outputs can remain active" body=callout %}

## Understand limited steering and reversal

With a reversible drive, Prefer forward favours the forward solution when reachable; Minimize travel considers the steering distance with an additional reversal cost. If the requested direction cannot be reached, Stop prevents thrust, while Project permits a best reachable direction. Projection can produce a force in a different direction from the stick request. Begin with a conservative policy and verify behaviour in the intended operating conditions before relying on projection.

The estimated servo rate tells the controller how quickly the mechanism can be expected to move under load. It is not a servo position sensor. The alignment tolerance defines how close the estimated steering angle must be to the requested angle before thrust is allowed. A rate that is too optimistic may allow thrust while the real pod is still turning. An excessively generous tolerance can also admit thrust in an unintended direction.

Motor slew limits changes in normalized thrust per second. Reversal dwell requires time at neutral before opposite thrust is applied. These settings address different problems: slew moderates demand changes, dwell permits a direction transition, and alignment prevents thrust from being applied prematurely while the steering is estimated to be out of position.

## Verify normal operation

After calibration, return to ordinary manual control. Confirm the pod responds to both routed axes and stops when the stick returns to neutral. Observe the actual angle before applying meaningful thrust. When the firmware reports Homing or Waiting for neutral, allow it to complete the required conditions rather than trying to bypass the interlock.

{% capture checks %}
- Both pod input axes are routed and respond correctly.
- Steering and motor routes are distinct and applied.
- Mechanical limits and offset match the actual mechanism.
- The physical stop pulse and ESC direction are verified.
- Saved AZI settings are active after reboot.
- Motor reversal, alignment and return to neutral have been checked safely.
- Diagnostics are understood, including stale or unavailable readings.
{% endcapture %}
{% include checklist.html title="Azipod commissioning checklist" body=checks %}

## Troubleshooting

| Symptom | What to investigate |
| --- | --- |
| Pod does not respond | Main family, active layout, firmware generation, paired routes, input validity and neutral interlock |
| Steering moves but motor does not | Alignment pending, dwell, unreachable direction, motor route and physical ESC stop/arming requirements |
| Pod turns the wrong way | Steering PWM convention, mechanical minimum/maximum and installation offset; isolate power before editing |
| Live test unavailable | MAVLink 2, confirmed routes, required parameters, active boot configuration, outstanding draft or another calibration owner |
| Preview moves but real mechanism does not | Offline simulation or command-only display; check actual wiring and reported pulses |

## Related chapters

[Azipods application reference]({{ '/app/propulsion-azipods/' | relative_url }}) · [Physical outputs]({{ '/manual/physical-outputs/' | relative_url }}) · [Propulsion fundamentals]({{ '/manual/propulsion-fundamentals/' | relative_url }})
