---
title: Understand navigation readiness
description: Interpret waiting, fault, override and rearm states before trusting automatic control.
permalink: /manual/navigation-readiness/
---

Navigation readiness is the result of several checks. It is not the same as connecting Vektor, selecting a mode or seeing a healthy GPS fix. The controller must be able to calculate a meaningful correction and publish it to the appropriate propulsion components without conflicting with the required safeguards.

## Read the status in the right order

Open DP or the Heading status card in Propulsion. Start with **Requested mode**, then **Reported state**, then **Reasons**. Check the calculation validity and relevant actuator ownership separately. These values have independent telemetry lifetimes, so allow for updated samples arriving at slightly different times.

| Reported state | Meaning for the operator |
| --- | --- |
| Free | The supervisor reports the unassisted mode |
| Heading Hold waiting | The heading request has not reached the reported active state |
| Heading Hold active | The supervisor reports active Heading Hold; verify actuator authority separately |
| DP waiting | The DP request has not reached the reported active state |
| DP active | The supervisor reports active DP; firmware-specific translation ownership must still be checked |
| Fault | The supervisor reports a fault; inspect reasons and return to Free safely |

An active state without fresh authority telemetry is not proof of actuation. A waiting state is useful information, not something to clear by indiscriminately disabling safety checks.

## Work through the reasons

Reasons are independent flags. More than one may be present. Correct the underlying problems rather than focusing only on the first flag or replacing a sensor simply because the display shows a waiting state.

| Group | Typical reasons | First checks |
| --- | --- | --- |
| Configuration | Navigation disabled, configuration invalid | Check `VNAV_ENABLE`, the requested mode's enable parameter, gains and limits. |
| Estimates | Heading, position or velocity invalid; estimator reset | Orientation, compass, GPS and EKF status |
| Operator input | RC input invalid, pilot override, waiting for neutral | Raw RC values, actual applied routes, switch and stick positions |
| Targets | Target missing or invalid | Valid estimates, capture request and fresh target telemetry |
| Outputs | Output ownership unavailable, bow/stern unavailable, VSP pair / RPM not ready | Component readiness, physical output routes, governor, calibration and geometry |
| Recovery | Timing fault, return to Free to rearm heading | Safe stop, communication and controller status, Free/neutral rearm procedure |

The [complete navigation diagnostic reference]({{ '/app/navigation-reference/' | relative_url }}) lists all sixteen supervisor reason bits and the independent allocator flags.

{% capture callout %}
A fresh zero reason mask displays None reported. A missing, invalid or stale mask displays an unavailable value. Do not interpret that as all checks passed. In particular, the supervisor status can remain available while detailed DP diagnostics are disabled.
{% endcapture %}
{% include admonition.html type="info" title="None reported is not the same as unknown" body=callout %}

## Neutral and manual override

The controller evaluates the actual input signals rather than the physical appearance of the transmitter sticks. Small trim offsets or incorrect routes can make a stick that looks centred appear non-neutral to the firmware. Inspect RC Inputs, the correct destinations and the component-specific neutral requirements.

Leave `VNAV_MAN_OVR` enabled and verify during commissioning that moving the sticks outside neutral inhibits automatic navigation. Coordinated VSP also checks for neutral before taking control. The catalog marks `VNAV_MAN_DBAND` and `VNAV_OVR_MODE` as reserved.

The compatible NavMode switch requests Free on RC loss and selector errors according to its metadata. Separately, the default system-wide response to detected receiver loss is to disable all PWM outputs. Navigation mode, calculated demand and physical signal availability are distinct. A receiver may continue sending apparently valid held or preset values after RF loss, so verify detection and recovery using the [receiver-loss procedure]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour). Do not rely on autonomous position holding or return manoeuvres as a receiver-loss failsafe.

## Returning to assistance

Loss of authority can require an intentional return to Free. Recover the vessel manually if necessary. Bring the controls to neutral, identify and correct the cause, verify fresh readings and then request the assisted mode again. Where heading rearm or the coordinated neutral guard is reported, merely restoring the missing sensor or route is not sufficient evidence that automatic control may resume.

If a reason returns immediately, do not repeatedly switch modes to attempt to force an active state. Stop the test and review the underlying condition.

## Telemetry loss is not necessarily a firmware stop

The app expires supervisor status after two seconds, mode readback after three seconds and detailed diagnostics according to their selected rate. A blank status may mean that the link or diagnostic stream has stopped delivering data. The controller's behaviour is governed by its own firmware and inputs, not by whether the app can currently draw a value. Maintain visual control and a reliable independent recovery option.

{% capture checks %}
- Requested mode agrees with the actual switch position.
- The reported state and reasons are fresh.
- Required estimates and captured targets are valid.
- All relevant actuator authority and readiness flags have been checked.
- Free and neutral recovery has been verified without unexpected movement.
{% endcapture %}
{% include checklist.html body=checks %}

See [Commission navigation assistance]({{ '/manual/navigation-commissioning/' | relative_url }}) for a progressive test plan.
