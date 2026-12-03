---
title: Hardware — IMU / Attitude and EKF Status
description: Understand raw inertial readings, attitude estimates, trends and estimator flags.
permalink: /app/hardware-imu/
---

The IMU / Attitude page shows the motion sensors and the calculated orientation of the hull. The EKF Status page reports the estimator's validity and consistency information. Use both when diagnosing heading errors, sensor interference or unavailable navigation assistance.

## Raw sensors and estimated attitude

| Reading | Meaning |
| --- | --- |
| Roll, pitch, yaw | Calculated orientation in degrees, received through ATTITUDE. Roll is heel, pitch is fore-and-aft tilt, and yaw is rotation around the vertical axis. |
| Angular rates | Reported roll, pitch and yaw rates converted to degrees per second. |
| Accelerometer X/Y/Z | RAW_IMU accelerations in mg (thousandths of standard gravity). Gravity contributes to the stationary reading. |
| Gyroscope X/Y/Z | Raw angular-rate fields in mrad/s (milliradians per second). |
| Magnetometer X/Y/Z | Magnetic field in mG (milligauss). This is not a compass heading. |
| Temperature | Reported sensor temperature in °C, when supplied. |

The artificial horizon is based on the received attitude estimate. It is not a separate sensor. Raw IMU fields and estimated attitude are independent messages, so their most recent values may not describe the same instant. Check the two measured rates and the last IMU update time.

Place the boat in a known orientation, then tilt or turn it gently while the machinery is safe. Observe the expected changes in roll, pitch and yaw. If the axis or direction is wrong, investigate board mounting and the configured orientation before proceeding with calibration or navigation tuning.

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-imu-attitude.png' | relative_url }}"><img src="{{ '/assets/images/compass-imu-attitude.png' | relative_url }}" alt="IMU / Attitude screen with a nearly level horizon, 0.7 degrees of roll, and minus 0.3 degrees of pitch" width="1480" height="970" loading="lazy"></a>
  <figcaption>Live readings with the controller resting on the bench. Roll is 0.7°, pitch is −0.3°, and the raw IMU readings appear beside the estimated attitude.</figcaption>
</figure>

## Sensor trends

Enable sensor trends in **Settings → IMU / Attitude** if needed. The graphs use a selectable time window and scale independently. A large-looking oscillation in one graph is not necessarily larger in physical units than a smaller-looking oscillation in another graph. Compare the numeric scales and actual values.

Pause freezes the trend display while live values continue. It is useful for inspecting a transient event, but does not stop sensing, telemetry or propulsion. Watch for changes in magnetic field when electrical equipment is safely operated, or changes in inertial readings associated with mechanical vibration. A noisy trace is a reason to investigate mounting and interference, not an automatic instruction to change filters.

## EKF Status

The page prefers ArduPilot EKF_STATUS_REPORT after one has been received in the session. MAVLink ESTIMATOR_STATUS is a fallback. The page labels the two sources differently: EKF variances (Mission Planner style) or innovation test ratios. Do not compare their numbers as though both were direct errors measured in metres. The displayed bars are magnitude indicators clamped to 0–1 by the UI. An unavailable value is not a good result merely because its bar is empty.

| Flag or metric | Interpretation |
| --- | --- |
| Attitude | Validity of the orientation estimate. |
| Horizontal / vertical velocity | Validity of the corresponding velocity estimate. |
| Relative / absolute horizontal position | Availability of local or geographically referenced position. |
| Absolute vertical position / height above ground | Separate vertical estimate capabilities. They need not be relevant to every surface vessel. |
| Predicted relative / absolute position | Predicted position availability, not interchangeable with actual absolute-position validity. |
| Constant-position mode | Special estimator condition; investigate before relying on position assistance. |
| Uninitialized / GPS glitch | ArduPilot report conditions; investigate the estimator and GPS. |
| Accelerometer error | Condition exposed by the common ESTIMATOR_STATUS fallback. |
| Velocity, position, compass, terrain, airspeed metrics | Source-specific estimator consistency information. |
| Horizontal / vertical accuracy | Available in the fallback report when supplied; not filled by the ArduPilot variance report. |

{% capture callout %}
An overall EKF active label does not establish that every required estimate is valid. For assisted manoeuvring, verify the specific flags, DP freshness and navigation supervisor reasons. Hardware may retain the last reported fields; verify actual stream arrival.
{% endcapture %}
{% include admonition.html type="caution" title="Active does not mean ready" body=callout %}

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-ekf-status.png' | relative_url }}"><img src="{{ '/assets/images/compass-ekf-status.png' | relative_url }}" alt="EKF Status showing valid attitude and invalid absolute horizontal position" width="1480" height="870" loading="lazy"></a>
  <figcaption>The bench controller reported valid attitude while its absolute horizontal position was still invalid.</figcaption>
</figure>

## Investigate a heading problem

Check the orientation with the hull motionless, then turn it through a known direction. Compare the heading estimate and magnetometer behaviour with an independent reference away from steel and high-current wiring. If the heading changes when a motor is powered without a corresponding hull rotation, investigate magnetic interference before changing heading gains. Complete the compass calibration procedure for the actual installed configuration.

## Related chapters

- [Calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }})
- [Navigation sensors]({{ '/manual/navigation-sensors/' | relative_url }})
- [Navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }})

See [Hardware — Calibration]({{ '/app/hardware-calibration/' | relative_url }}) for the calibration controls and [Calibrate the accelerometers]({{ '/manual/accelerometer-calibration/' | relative_url }}) for the workbench procedure.
