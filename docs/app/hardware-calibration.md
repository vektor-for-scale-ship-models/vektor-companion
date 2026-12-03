---
title: Hardware — Calibration
description: Understand compass fit, saved calibration reports and the interactive accelerometer wizard.
permalink: /app/hardware-calibration/
---

The **Calibration** tab contains two controller-operated procedures: onboard compass calibration and interactive six-position accelerometer calibration. Vektor sends the appropriate requests over the existing MAVLink connection and displays the controller's progress. The calibration calculation is performed by the firmware, not the application.

The workbench procedures are described in [Calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }}) and [Calibrate the accelerometers]({{ '/manual/accelerometer-calibration/' | relative_url }}).

## Availability and safety

The safety status describes session readiness and the reported armed state. The start controls require a Ready, disarmed vehicle, and the app prevents simultaneous compass and accelerometer calibration sessions. Controller support for the requested calibration commands is still required.

{% capture warning %}
Disarmed status is an application and firmware condition, not physical isolation. Make the model safe against unexpected movement, secure the contents and support the hull before beginning either procedure.
{% endcapture %}
{% include admonition.html type="danger" title="Prepare the hardware first" body=warning %}

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-calibration.png' | relative_url }}"><img src="{{ '/assets/images/compass-calibration.png' | relative_url }}" alt="Calibration tab with compass controls and all six accelerometer positions" width="1480" height="970" loading="lazy"></a>
  <figcaption>Hardware → Calibration on a connected, disarmed controller before either procedure has started.</figcaption>
</figure>

## Compass calibration

| Control | Purpose |
| --- | --- |
| Fitness threshold (mG) | Edits the available `COMPASS_CAL_FIT` setting. A changed value is written and verified before calibration starts. |
| Start calibration | Requests onboard calibration of the enabled compasses. |
| Accept & save | Requests explicit acceptance of a successful fit. Enabled when the expected reports have succeeded. |
| Cancel | Requests cancellation of a starting, running or awaiting-acceptance compass calibration. |

The inherited parameter description for `COMPASS_CAL_FIT` specifies the required fitness level for the primary magnetometer. A lower value is stricter and less likely to accept a poor fit. The description states that other magnetometers receive twice this value. This is a fit criterion, not a compass heading accuracy specification in degrees. The inherited catalog does not establish a default for the connected controller. Read its confirmed setting.

Do not treat changing the fitness threshold as a routine way to obtain a successful calibration. Investigate mounting, orientation and interference first. Cancellation of the calibration is not a request to undo a preceding confirmed parameter write.

### Progress and results

Each reported compass has its own row showing progress percentage, status, fitness and attempt number. Fitness is displayed when a finite fit result has been received. The attempt counter shown by the app is one-based. The current view model uses the following named status codes.

| Code | Displayed state |
| --- | --- |
| 0 | Not started |
| 1 | Waiting to start |
| 2 | Running · step 1 |
| 3 | Running · step 2 |
| 4 | Fit successful (or Saved when confirmed) |
| 5 | Failed |
| 6 | Failed · orientation |
| 7 | Failed · radius |
| 8 | Failed · offsets |
| 9 | Failed · diagonal scaling |
| 10 | Failed · residuals high |

A successful fit is not immediately stored. Vektor requests calibration without automatic retry, autosave or automatic reboot, so that the operator can inspect the fit first. After **Accept & save**, the app waits for the saved calibration reports from the expected compasses. A command acknowledgement alone is not the final confirmation.

{% capture context %}
To make calibration progress visible, the service requests the MAVLink EXTRA3 data stream at 5 Hz before starting compass calibration. If progress is missing, check communication and controller messages rather than assuming the compass is physically faulty. A lost command acknowledgement can coexist with incoming progress reports.
{% endcapture %}
{% include details.html title="Advanced: calibration messages" body=context %}

## Accelerometer calibration

The **Start 6-position calibration** button starts the firmware's interactive procedure. An initial gyro check may take place before the first requested orientation. The app allows up to 35 seconds for the start command response, rather than expecting immediate acknowledgement.

| Display or control | Meaning |
| --- | --- |
| Current step | The current controller-requested orientation and the progress through the six positions. |
| Status and instruction | Controller or application guidance, including waiting, capturing and completion. |
| Capture position | Confirms that the requested pose has been reached and the model is stationary. |
| Position cards | Waiting, requested, capturing or completed state for each pose. |

The capture command is not automatically retried, because an acknowledgement might be lost after the controller has already advanced. Watch the current instruction. If the same position is still requested after an unconfirmed capture, remain still and follow the retry instruction. There is no separate accelerometer Cancel button in this tab. If a session is interrupted, establish the controller's actual state before starting again.

The app marks successful completion when it receives the controller's success indication. A failed indication produces a separate failure state. Neither a full set of locally displayed cards nor the last command acknowledgement alone replaces the completion report.

## After either procedure

Return the hull to a safe level position. Follow any controller restart instructions and verify the live attitude, heading, sensor health and estimator validity. Successful sensor calibration does not establish navigation authority or the readiness of the propulsion system.

See [IMU / Attitude and EKF Status]({{ '/app/hardware-imu/' | relative_url }}), [Navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}) and [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }}) if a fault persists.
