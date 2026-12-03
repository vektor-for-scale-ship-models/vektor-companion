---
title: Calibrate the accelerometers
description: Use the controller's six-position wizard and verify the attitude estimate before sailing.
permalink: /manual/accelerometer-calibration/
---

Accelerometers measure acceleration along the controller's three axes. When the hull is stationary, gravity provides a reference that the controller can use to calibrate these sensors. A six-position calibration lets it observe gravity along each axis in both directions. This helps the attitude estimator interpret roll and pitch correctly.

This is different from [compass calibration]({{ '/manual/compass-calibration/' | relative_url }}), which samples the magnetic field while the ship is rotated. During accelerometer calibration, each individual measurement needs a completely stationary hull. Neither procedure is a substitute for configuring the board's installation orientation correctly.

## Prepare the model

Mount the controller securely in the intended orientation. Check the orientation settings for a deliberately rotated board. Save the current configuration and connect to Vektor. Wait until the controller is Ready and disarmed.

{% capture warning %}
Physically isolate propulsion and other dangerous mechanisms. Secure batteries, ballast and loose fittings before tilting the model. Arrange padded supports that can bear the weight of the hull in every requested orientation. If the hull cannot safely be supported, do not attempt to hold it in the air throughout the measurement. Check the calibration options supported by your installation instead.
{% endcapture %}
{% include admonition.html type="danger" title="Support the hull securely" body=warning %}

## Run the six-position wizard

1. Open **Hardware → Calibration** and locate **Accelerometer calibration**. Select **Start 6-position calibration**.
2. Keep the model still during the initial gyro check. The controller may take some time before requesting the first position.
3. Follow the orientation displayed in **Current step**. Arrange the hull on a stable support and let it settle.
4. Select **Capture position**. Keep the hull completely still until the controller asks for the next position.
5. Repeat for each requested orientation. Follow the controller's requests rather than advancing independently through the table below.
6. Wait for the controller to report successful completion. The last capture alone is not proof of success.

| Requested orientation | How to place the hull |
| --- | --- |
| Level | Normal upright, level position on a stable support. |
| Left side | Port side down, with the hull securely supported. |
| Right side | Starboard side down. |
| Nose down | Bow pointing down, without loading fragile fittings. |
| Nose up | Bow pointing up, supported against movement. |
| Back / upside down | Deck facing down, with appropriate clearance for superstructure. |

{% capture context %}
The wizard follows requests from the controller. Moving the hull immediately after pressing Capture position may corrupt the observation. Wait for the next requested orientation, which is evidence that the controller has advanced.
{% endcapture %}
{% include admonition.html type="info" title="Movement between captures is fine" body=context %}

## Check the result

After successful calibration, place the model upright. Follow any restart instruction reported by the controller. On restart, keep the hull still until initialization completes. Open **Hardware → IMU / Attitude** and observe roll and pitch at rest. Tilt the model gently through each axis and confirm that the attitude display follows the correct direction. Check the sensor health and EKF flags before relying on navigation assistance.

The calibrated accelerometers do not establish that the compass heading is correct or that GPS is available. Those observations need separate checks. See [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }}).

## If calibration does not complete

| Symptom | What to investigate |
| --- | --- |
| Start button unavailable | Ready session, disarmed state and whether another calibration is active. |
| Waiting at startup | Keep the controller still for its initial gyro check; inspect Status Text if the start fails. |
| Capture not confirmed | Hold the requested orientation still and follow the current wizard instruction. Do not repeatedly press Capture while the controller advances. |
| Fit fails | Check stable support, orientation, sensor health and controller status before restarting the procedure. |
| Attitude axes still incorrect | Verify the physical mounting and configured orientation, rather than assuming a repeated calibration will correct an installation error. |

{% capture checks %}
- The controller has reported successful completion.
- The hull is stable and the installed controller orientation is correct.
- Live roll and pitch follow the actual movement of the model.
- Sensor health and estimator validity have been checked.
{% endcapture %}
{% include checklist.html title="Accelerometer verification" body=checks %}

For the detailed control states and compass fitness settings, see [Hardware — Calibration]({{ '/app/hardware-calibration/' | relative_url }}).
