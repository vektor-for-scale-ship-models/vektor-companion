---
title: Navigation sensors and position estimation
description: Understand what the GPS, compass, IMU and EKF contribute to a valid navigation estimate.
permalink: /manual/navigation-sensors/
---

The controller needs more than coordinates to assist a vessel. It must estimate the direction of the bow, the vessel's position and how it is moving. These quantities come from different sensors with different strengths and limitations. The navigation supervisor then decides whether the available estimates are suitable for the requested mode.

## What the sensors contribute

| Sensor | Contribution | Typical limitation |
| --- | --- | --- |
| GPS / GNSS | Geographical position and velocity | Reflections, obstruction, noise, poor reception or delayed corrections |
| Compass | Magnetic heading reference | Interference from motors, steel, magnets and current-carrying wires |
| Gyroscope | Angular rate, including turning motion | Bias and accumulated drift if used alone |
| Accelerometer | Acceleration and gravity information | Vibration and difficulty separating vessel motion from gravity |

The inertial measurement unit (IMU) typically includes gyroscopes and accelerometers. It supplies rapid information about changes in motion, while external references help keep the estimate from drifting indefinitely.

## What the EKF does

The Extended Kalman Filter (EKF) is the controller's estimator. Rather than treating every sensor as an equally reliable direct measurement, it predicts how the estimated state evolves and corrects that prediction using available observations. This helps produce a more consistent estimate of attitude, position and velocity.

For a model ship, the practical result is that the GPS receiver's coordinates and the controller's fused vessel position may differ. The fused position is the one used by the DP map. A good GPS fix is useful, but it does not guarantee that the estimator has accepted a valid absolute position or that all navigation requirements are satisfied.

{% capture callout %}
A receiver can show a 3D fix and plausible coordinates while the EKF has not initialized its absolute position estimate. A heading fault or invalid velocity may independently prevent assistance. Inspect Hardware → GPS, EKF Status and DP rather than relying on satellite count alone.
{% endcapture %}
{% include admonition.html type="info" title="A fix is not navigation readiness" body=callout %}

## Inspect the estimates before using them

First follow [Calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }}) and [Connect and check a GPS receiver]({{ '/manual/gps/' | relative_url }}). Mount the sensors in their final installation, check orientation and observe the readings before enabling automatic control. If a motor or high-current device is near the compass, compare heading with that equipment safely inactive and under controlled operation. A change correlated with electrical load warrants investigation before assisted steering.

Outside with a clear view of the sky, inspect the raw fix and fused position. With the vessel stationary, watch for drift or sudden jumps. Move the vessel a known short distance and check the direction of the position change. Rotate the model through known headings, checking that the reported angle changes in the correct direction and wraps through north consistently.

The DP map requires a fresh global position and fresh estimator flags. In the current app, the absolute position flag must be set, and constant-position and uninitialized flags must be clear. A reported navigation Position invalid reason also suppresses the vessel marker. These are display requirements, not a complete list of firmware actuation checks.

## Accuracy at model scale

A few metres of position error can be small for a full-size ship but larger than the length of a model. Setting a small target radius cannot improve the accuracy of the sensor. If the measured position moves while the hull is stationary, an aggressive position controller may repeatedly correct a movement that did not actually occur.

RTK can improve position measurements when the receiver, antenna, correction source and reception conditions support it. It does not by itself correct heading interference, poor propulsion geometry or an unsuitable controller setting. Treat the position quality, heading quality and mechanical response as separate commissioning tasks.

A map is also a presentation of geographic data, not a survey of obstacles. The apparent location of the shoreline or quay may be offset from its actual position. Use an open test area and visual observation.

{% capture advanced %}
The app uses estimator bit 4 (absolute horizontal position), excludes bit 7 (constant position) and bit 10 (uninitialized), and requires both the position and estimator samples to be no older than three seconds. Navigation reason bit 2 suppresses the vessel marker when reported. This describes the current map implementation; it does not replace the firmware supervisor or prove the underlying estimate is accurate.
{% endcapture %}
{% include details.html title="Advanced: what fresh estimator flags mean" body=advanced %}

## If readings disagree

| Observation | Investigate first |
| --- | --- |
| Course changes while the boat is stopped | GPS noise or low movement speed; use heading for bow direction |
| Heading changes with motor power | Compass location, magnetic interference and installation |
| GPS fix but no fused position | EKF initialization, flags and telemetry freshness |
| Fused position jumps | GPS reception, estimator reset, sensor mounting and health |
| Correct location but wrong correction direction | Heading estimate, coordinate convention and physical drive direction |

Continue with [navigation modes]({{ '/manual/navigation/' | relative_url }}) and [the DP workspace reference]({{ '/app/dp/' | relative_url }}).
