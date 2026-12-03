---
title: Commission navigation assistance
description: Verify navigation progressively at the workbench and in open water.
permalink: /manual/navigation-commissioning/
---

Navigation commissioning brings together the sensor, routing and propulsion work completed earlier in the manual. A successful configuration write is only the starting point. The final objective is a vessel that reacts predictably to manual commands, assists in the correct direction and can be returned safely to manual control.

## Stage 1: prepare the installation

Identify [which drives will provide heading or position correction]({{ '/manual/navigation/' | relative_url }}#check-which-drives-can-make-corrections). Save the existing parameter set using [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}). Record the route table, component calibration, installed geometry and physical stop pulses. Know which values you intend to change and which equipment may become active as a result.

Prepare a safe work area. Isolate propulsion power or otherwise prevent hazardous movement while checking configuration and sensor readings. Keep moving mechanisms clear of people and loose objects. A software editing lock, Free mode or a disabled telemetry stream is not a physical isolation method.

{% capture callout %}
Use appropriate independent isolation and a safe means of stopping equipment. Some checks require the drive to operate; perform those only in a controlled setup appropriate to the mechanism. Never run a water-lubricated drive dry simply to satisfy an RPM gate.
{% endcapture %}
{% include admonition.html type="danger" title="Do not commission with exposed powered propellers" body=callout %}

## Stage 2: verify the manual baseline

1. Select Free and confirm the selector in **RC Inputs** and the navigation status.
2. Verify the applied Router paths for the propulsion components. Check all intended axes, rod or steering outputs and RPM inputs.
3. Confirm neutral, physical movement direction, safe limits and return to stop for every drive independently.
4. Check the receiver's behaviour on loss of its link while the equipment is made safe.
5. Save the verified manual configuration. Do not proceed to assistance until manual control is reliable.

## Stage 3: verify navigation information

Calibrate the compass and check its heading against the actual bow direction. Inspect GPS and EKF status outside with a clear sky. Confirm that the map marker represents the fused estimate and that position changes in the correct direction when you move the model. Record the stationary variation before selecting a DP tolerance.

Set a suitable diagnostic rate in DP. The development guide suggests starting at 2 Hz on a bandwidth-limited MAVLink link. Apply the rate and confirm fresh readings. A higher requested frequency does not improve the estimator's underlying accuracy.

## Stage 4: prepare and verify heading assistance

With the vessel in Free, review the heading enable, control parameters and supported actuator settings. Use the actual installed geometry and conservative limits; do not copy numerical settings from an unrelated vessel. If using coordinated VSP, check both vector modes, all rod routes and rotor readiness requirements first.

Request Heading and observe the captured heading, actual heading, state, reasons and calculation. With propulsion isolated, change orientation and compare the direction of calculated yaw demand with the expected correction. The state may remain waiting because an actuator cannot meet its prerequisites while isolated. Do not defeat that safeguard.

Return to Free and confirm **Requested mode** changes to Free. Centre the controls before requesting Heading again. Verify that any rearm reason clears once the controller sees Free and neutral and the other readiness checks pass. Finish the manual and correction-direction checks before testing powered assistance.

## Stage 5: controlled water trials

For on-water tests, we recommend running Vektor on a modern Android tablet with a USB-C port that supports USB host mode (OTG). Most recent Lenovo Android tablets are good candidates. Before launching, use a USB data cable to verify that Vektor can connect to your USB telemetry device and show live DP readings. See [Android USB setup]({{ '/getting-started/' | relative_url }}#android-usb) and [Lenovo Idea Tab Plus specifications](https://psref.lenovo.com/Product/Lenovo_Tablets/Idea_Tab_Plus).

Use open, calm water away from people, other boats and obstructions, with sufficient room to recover the model. Maintain visual contact and an immediate manual recovery option. Start with Heading Hold rather than DP. Observe whether a small naturally occurring heading disturbance produces a correction in the right direction. Return to Free if the response is reversed, excessive, oscillatory or otherwise unexpected.

Change one setting at a time with propulsion safe. Record the previous value, intended effect and observed result. Avoid tuning around an incorrect compass, wrong drive direction or unsuitable mechanical setup. Verify the configured limits and relevant diagnostics after each change.

## Stage 6: verify DP translation

Check the position and velocity estimates, captured position and heading target before requesting Full DP. Confirm the target is appropriate for the test area. Check **Reported state** and both calculation indicators. For coordinated VSP, confirm **DP translation ownership confirmed** and the individual drive authority flags before assessing station keeping. If the controller only calculates DP demand, verify the displayed correction direction and end the test there.

Use small disturbances in a clear test area. Observe whether the response reduces the error and settles, rather than producing repeated overshoot or chasing stationary position noise. If a drive reaches its limit, inspect the demand and allocation status. Do not increase force limits beyond what the installation can safely deliver.

## Stage 7: verify release and document the result

Safely verify the deliberate return to Free and the expected manual intervention behaviour. Test sensor or communication interruption only with appropriate isolation or a controlled recovery arrangement, not by letting a moving model drift unattended. Recheck Free/neutral rearm after authority loss.

Record the firmware identity, supported control path, sensor conditions, mode and actuator states, parameter changes, observed behaviour and any unresolved limitations. Export the final verified parameter set separately from the original backup.

{% capture checks %}
- Manual control, output directions and independent propulsion stop are verified.
- Compass, GPS and EKF estimates behave plausibly.
- Mode selector positions and guard bands are verified.
- Heading correction acts in the expected direction.
- Supported actuator ownership is confirmed separately from calculated demand.
- DP translation is tested only on a verified compatible installation.
- Free, manual recovery and neutral rearm have been checked.
- Configuration and trial observations are recorded.
{% endcapture %}
{% include checklist.html body=checks %}

Once the initial checks pass, use [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}) to choose a reasoned starting range, compare diagnostic calculations and refine one setting at a time.
