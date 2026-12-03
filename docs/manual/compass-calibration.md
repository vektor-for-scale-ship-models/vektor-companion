---
title: Calibrate the compass
description: Run onboard magnetometer calibration with the compass installed in your ship.
permalink: /manual/compass-calibration/
---

Calibrate the compass with it mounted in its final position and orientation inside the ship. The calibration samples the magnetic field around the installed sensor, so lift and turn the **whole ship**.

**A correctly calibrated compass is essential for reliable Heading Hold and Dynamic Positioning (DP) on ships that use it for heading.** Heading Hold uses the heading to correct the ship’s direction. DP also uses it to turn a position correction into thrust in the correct direction relative to the hull. A bad heading can send that correction in the wrong direction even when the GPS position is accurate. [ArduPilot compass setup](https://ardupilot.org/rover/docs/common-compass-setup-advanced.html#overview)

The **PNI RM3100** is a common higher-precision choice for an external compass. Choose a carrier with an interface your controller board and firmware support, then calibrate it in its final mounting position. [PNI RM3100](https://www.pnisensor.com/rm3100/) · [ArduPilot GPS and compass examples](https://docs.ardupilot.org/rover/docs/common-positioning-landing-page.html)

## Before you start

- Secure the battery, ballast, hatch, and loose fittings so they stay in place when the ship is tilted or inverted. Physically disable propulsion while keeping the controller and compass powered.
- Mount the controller board and external compass firmly so they stay fixed relative to the hull and each other. For the standard orientation, point both forward markings toward the bow. If the compass or controller board is deliberately mounted at an angle, make sure the controller uses the correct orientation for each device. A loose mount or an incorrect orientation can make calibration fail or leave the reported heading wrong. [ArduPilot compass orientation](https://ardupilot.org/rover/docs/common-compass-setup-advanced.html#orientation)
- Work away from steel benches, tools, magnets, and other sources of magnetic interference. Set the computer or tablet far enough away from the compass while turning the ship. [ArduPilot calibration preparation](https://docs.ardupilot.org/rover/docs/common-compass-calibration-in-mission-planner.html#calibration-first-steps)
- Connect Vektor and open **Hardware → Calibration**. A **3 m USB data cable** is a common workbench option. Leave enough slack to rotate and invert the ship without pulling on the connector. A wireless link also gives you room to turn the hull. [DroneBridge setup]({{ '/getting-started/' | relative_url }}#dronebridge)

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-calibration.png' | relative_url }}"><img src="{{ '/assets/images/compass-calibration.png' | relative_url }}" alt="Calibration tab with compass controls and all six accelerometer positions" width="1480" height="970" loading="lazy"></a>
  <figcaption>Hardware → Calibration on a connected, disarmed controller before either procedure has started.</figcaption>
</figure>

{% capture context %}
The controller must be Ready and disarmed. Keep propulsion physically isolated as well. If the fitness threshold is edited, Vektor writes `COMPASS_CAL_FIT` before starting calibration. A lower threshold means a stricter fit. Do not loosen the threshold simply to hide interference or incorrect orientation. The [Calibration reference]({{ '/app/hardware-calibration/' | relative_url }}) explains fit and saved-state reporting.
{% endcapture %}
{% include admonition.html type="caution" title="Calibration changes controller settings" body=context %}

## Rotate the ship and save

1. Under **Compass calibration**, select **Start calibration**. Wait for the progress indicator.
2. Hold the ship clear of the bench and turn it slowly through **yaw** (turn left and right), **pitch** (tip the bow or stern), and **roll** (lean to either side). In turn, point the **bow**, **stern**, **port side**, **starboard side**, **deck**, and **bottom of the hull** toward the ground. Where you can safely hold the hull, turn it through a full circle with each of those faces down. A level turn alone samples only part of the magnetic field. [ArduPilot onboard compass calibration](https://docs.ardupilot.org/rover/docs/common-compass-calibration-in-mission-planner.html#onboard-calibration)
3. Keep rotating through orientations that you have missed until each reported compass reaches **100%** and Vektor reports a successful fit. Review the results, select **Accept & save**, and wait for the saved calibration report. A successful fit or acknowledgement of the save command alone does not confirm storage.
4. Put the ship on a flat, steady surface. Restart the controller, leave the hull still during startup, then reconnect and check the heading.

## Check orientation, heading, and sensor health {#check-orientation}

1. Open **Hardware → IMU / Attitude**. With the ship level, check that the artificial horizon is level. Tilt the ship gently side to side and tip the bow up and down. Check that the **Roll** and **Pitch** readings follow the correct axes and directions.
2. Set the hull level again. Point the bow along a known north reference and check that **Yaw** reads close to **000° / N**. Turn the bow clockwise toward east and check that yaw moves toward **090° / E**. If you compare it with a handheld compass or a phone, use the same north reference. True north and magnetic north can differ locally. [ArduPilot compass orientation and declination](https://ardupilot.org/rover/docs/common-compass-setup-advanced.html)
3. If you see a red sensor indicator after startup, check the **3D gyro** row in **Hardware → Overview → Reported sensors / subsystems**. Movement during power-up can interfere with startup gyro calibration. Restart the controller board with the ship resting on a flat surface and leave it completely still until startup finishes. This often clears a gyro problem caused by movement. If the gyro stays red, check **Status Text** for the reported fault. [ArduPilot gyro calibration settings](https://ardupilot.org/rover/docs/parameters.html#ins-gyr-cal-gyro-calibration-scheme)

A lone red **AHRS** indicator in the sensor list is inconclusive, but must not be dismissed. Use live roll, pitch and yaw to check whether the attitude estimate follows the ship, and investigate reported faults and estimator flags before relying on assistance. Before relying on Heading Hold or DP, also check **Hardware → EKF Status** and the **DP** page for navigation readiness. Investigate stale, drifting, or incorrect readings before engaging either mode.

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-imu-attitude.png' | relative_url }}"><img src="{{ '/assets/images/compass-imu-attitude.png' | relative_url }}" alt="IMU / Attitude screen with a nearly level horizon, 0.7 degrees of roll, and minus 0.3 degrees of pitch" width="1480" height="970" loading="lazy"></a>
  <figcaption>Live readings with the controller resting on the bench. Roll is 0.7°, pitch is −0.3°, and the raw IMU readings appear beside the estimated attitude.</figcaption>
</figure>

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-reported-sensors.png' | relative_url }}"><img src="{{ '/assets/images/compass-reported-sensors.png' | relative_url }}" alt="Hardware Overview with firmware identity, MAVLink rates, and health flags for each sensor" width="1480" height="870" loading="lazy"></a>
  <figcaption>Hardware → Overview shows firmware, link activity and subsystem health. In this bench session, the magnetometer and AHRS both reported unhealthy.</figcaption>
</figure>

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-ekf-status.png' | relative_url }}"><img src="{{ '/assets/images/compass-ekf-status.png' | relative_url }}" alt="EKF Status showing valid attitude and invalid absolute horizontal position" width="1480" height="870" loading="lazy"></a>
  <figcaption>The bench controller reported valid attitude while its absolute horizontal position was still invalid.</figcaption>
</figure>

## If progress stalls or the fit fails

Return to orientations you have spent the least time in. If the fit still fails, move away from magnetic interference and check that the compass is firmly mounted and its orientation is configured correctly before retrying. If the hull is too heavy to turn safely, stop and check which calibration methods your controller firmware supports. [ArduPilot compass troubleshooting](https://docs.ardupilot.org/rover/docs/common-compass-calibration-in-mission-planner.html#onboard-calibration)

{% capture checks %}
- Every expected compass has reported a successful fit and saved result.
- Restarted controller has remained still during initialization.
- Hull orientation, heading direction and sensor health have been checked.
- Heading is plausible with other onboard equipment operating under safe test conditions.
- EKF validity and navigation readiness have been checked separately.
{% endcapture %}
{% include checklist.html title="Compass calibration verification" body=checks %}

## Continue with navigation

After verifying the sensor installation, read [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }}) and [Commission navigation assistance]({{ '/manual/navigation-commissioning/' | relative_url }}).
