---
title: Triggered functions
description: Use a routed switch or control to request a supported controller action.
permalink: /manual/triggered-functions/
---

A transmitter switch does not always need to move a servo. It can also tell the controller that you want a particular control feature to become active. For example, you might want to request heading assistance while leaving the propulsion arrangement and its existing routes unchanged.

Functions shows up to ten slots, F1 through F10, using the controller's `VFNn_` parameters. Each slot evaluates a routed input and requests a built-in action.

## Choose the right way to control a feature

The Router, Functions and Sequencer serve different purposes. All three are useful, but they are not interchangeable.

| Desired behaviour | Appropriate starting point |
| --- | --- |
| Move a simple auxiliary servo directly with a transmitter control | Route the RC channel to its PWM destination. |
| Request heading assistance or another supported built-in action | Configure a function and route its input. |
| Open a door, wait, then move another mechanism | Configure a sequence and its trigger and output routes. |
| Calculate thrust from a steering or speed request | Use the appropriate propulsion component and its input/output routes. |

A function does not provide an arbitrary programmable output or a general-purpose script. The action must be supported by the installed firmware and the application. For moving scale equipment with timed behaviour, use the [Sequencer]({{ '/manual/sequences/' | relative_url }}) instead.

## How a switch becomes a request

On firmware advertising timed-action settings, **Start Sequence** starts one timed PWM action configured in Sequencer. It requires mode 0 but fires on entry into the range, rather than continuously while matched. A valid sample outside the range must precede entry. A held switch or booting inside the range does not start another run. Use the **Timed PWM action** link in the function editor to configure the output and duration. Advanced lane sequences use their own trigger routing. See [timed-action setup]({{ '/app/sequencer-device/' | relative_url }}).

Consider a two-position switch that reports approximately 1000 µs in one position and 2000 µs in the other. The function can evaluate whether the input lies in a selected activation range. An example interval of 1700–2100 µs would include the high position, but not the low position. The interval boundaries are inclusive for ordinary actions. The values are illustrative; measure your own radio's actual pulse widths.

The **Trigger mode** determines how the matching input is interpreted:

| Mode | Behaviour |
| --- | --- |
| Active while in range (Level) | The range determines whether the function requests the action. Leaving the range removes that request. |
| Toggle on entry | Entering the range changes the function's toggle state. Returning outside the interval allows another entry to change it again. The toggle state is not saved. |

For many switches, Level is easier to understand because the switch position represents the desired state. Toggle can be useful for an appropriate momentary control, but do not assume the previous toggle state will be restored after a reboot or input interruption. The special NavMode action requires Level and does not use this ordinary two-position activation model.

{% capture explanation %}
A function requests an action. Other parts of the firmware determine whether the action can become effective. For example, roll stabilization requires the corresponding master enable, and heading control has navigation gates and readiness requirements. A matched input or a firmware request is not confirmation of physical control authority.
{% endcapture %}
{% include admonition.html type="info" title="A request is not an actuator command" body=explanation %}

## Set up an ordinary function

{% capture warning %}
Keep propulsion and moving mechanisms safely isolated. Enabling or editing a function can change the requested control behaviour immediately, because function settings synchronize automatically. Place the radio control in its intended inactive position before configuring or enabling the function.
{% endcapture %}
{% include admonition.html type="danger" title="Before enabling an action" body=warning %}

1. Connect and wait for Ready. Check that the selected slot has editable settings in **Functions**, then move the transmitter control and check its channel values in **Hardware → RC Input**.
2. Open **Functions** and choose an unused slot. Check that the VFN capability is available.
3. Keep **Enabled** off. Select a supported **Function** and, if useful, give it a **Custom name** to make its purpose clear.
4. Select **Assign input in Router** and choose the intended source for the function input. Verify the source and wait for the assignment to synchronize. This uses a real Router slot. If editing a route directly in Routing instead, apply that draft there.
5. Choose the **Trigger mode** and set **From** and **To** using the measured pulse widths. Allow the changes to synchronize and check their confirmed values.
6. Check the separate master settings and other prerequisites for the selected action. Leave the slot disabled until these are understood.
7. With the radio control in its inactive position and the equipment still safe, enable the slot. Wait for synchronization.
8. Move the control through its positions and inspect the firmware status. Confirm the expected input, range match and action request, then return to the inactive position.

For **Roll stabilization**, check `VRS_ENABLE` and the [VSP roll-stabilization controls]({{ '/app/propulsion-vsp/' | relative_url }}). For **Heading Hold Enable**, check `VNAV_ENABLE` and `VNAV_HDG_ENABLE`, then verify the drive's response using [Heading Hold]({{ '/manual/heading-hold/' | relative_url }}).

### Example: an ordinary level-triggered request

The example switch reports 1002 µs and 1988 µs. A level-triggered activation interval of 1750–2100 µs separates these readings. The lower position is outside the interval, while the higher position lies inside it. Avoid putting a boundary exactly on a measured switch position, where small variations can produce inconsistent matching.

Watch the live pulse as you move the switch and check that the requested action changes at the intended positions. Verify the corresponding master enable if the action stays inactive.

## Use a three-position navigation selector

NavMode is a different kind of function. It uses one three-position RC switch to request Free, Heading Hold or Full DP. It is not three independent function slots, and the two threshold settings describe the transitions between modes rather than an inclusive activation interval.

{% capture compatibility %}
The **NavMode (3-position)** selector uses action type 7. Set any existing selectors of type 5 or 6 to **Unused** before configuring type 7. With propulsion isolated, move the switch through all three positions and check that **DP → Requested mode** follows Free, Heading and Full DP.
{% endcapture %}
{% include admonition.html type="compatibility" title="Verify the switch on the controller" body=compatibility %}

Use a three-position switch that reports three well-separated values. For example, a switch reporting 1000, 1500 and 2000 µs can use transition centres of 1300 and 1700 µs. Within 50 µs below a transition centre and through 49 µs above it, the controller keeps the previous mode request.

| Input with example thresholds | Requested behaviour |
| --- | --- |
| 800–1249 µs | Free |
| 1250–1349 µs | Retain previous selection |
| 1350–1649 µs | Heading Hold |
| 1650–1749 µs | Retain previous selection |
| 1750–2200 µs | Full DP |

The guard bands help prevent a small variation near a transition from repeatedly changing the requested mode. They also mean that entering a transition band is not the same as requesting Free. The metadata specifies Free on RC loss and errors for NavMode, but receiver behaviour and actual navigation authority still require controlled commissioning.

To prepare the selector, keep the slot disabled, choose **NavMode (3-position)**, use Level mode and assign exactly one RC source. Inspect the three measured positions, verify the threshold regions, and check that all three positions lie outside the guard bands. The lower threshold must be at least 851 µs, the upper threshold at most 2150 µs, and they must be separated by at least 101 µs. These are validity constraints, not recommended switch settings.

Do not enable the selector for operation until you have completed the navigation readiness checks for the installed firmware. A Full DP request may not result in active position control. The supervisor, sensor readiness and supported actuator authority are separate from the selector. See [Hold a heading or position]({{ '/manual/navigation/' | relative_url }}).

## Confirm the result

The Functions screen can report the input pulse, matching or request state, error flags and effective master gates when fresh telemetry is available. The input preview can also reflect an edited local route. Use the confirmed route and the firmware status together. A preview of the desired switch region is not proof of the mode accepted by the controller.

{% capture checks %}
- The input comes from the intended channel or supported source.
- The function has exactly one confirmed input route and the correct action.
- The activation range or navigation thresholds match measured switch positions.
- The slot configuration and route assignment have synchronized without errors.
- The appropriate master settings and readiness requirements have been checked.
- With equipment safely isolated, the firmware reports the expected request for each control position.
- Receiver loss, restart and return to the inactive condition have been verified for the installed configuration before operation.
{% endcapture %}
{% include checklist.html title="Function verification checklist" body=checks %}

If the input does not match the expected range, inspect the raw RC values and the actual applied route before changing thresholds. If the range matches but no request or effective gate appears, inspect the enabled state, errors and master parameters. If live values are absent, check function telemetry and connection freshness rather than assuming the action is inactive.

For a complete description of the fields and synchronization states, see the [Functions workspace reference]({{ '/app/functions/' | relative_url }}).
