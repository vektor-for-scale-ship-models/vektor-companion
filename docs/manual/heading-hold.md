---
title: Use Heading Hold
description: Understand heading capture, yaw correction, configuration and supported actuator authority.
permalink: /manual/heading-hold/
---

Heading Hold is useful when you want to keep a model pointing in a particular direction while wind, current or your manoeuvring inputs tend to turn it. A tug moving sideways, for example, may need repeated small corrections to prevent the bow swinging. Heading assistance can request those corrections automatically when the installation supports them.

## Understand the captured heading

When you enter Heading mode, the controller captures the current heading if the estimate is valid. The controller compares that target with the live heading. If the target is 090° and the actual heading moves to 085°, the +5° error calls for a clockwise correction.

<figure class="manual-figure">
  <a href="{{ '/assets/images/navigation/dp_mode_hs.png' | relative_url }}"><img src="{{ '/assets/images/navigation/dp_mode_hs.png' | relative_url }}" alt="The vessel's dashed heading line is parallel to the solid target heading line, with a gap between them" width="1061" height="428" loading="lazy"></a>
  <figcaption>The two lines are parallel because the bow already points in the target direction. The gap shows why the heading can be correct even after the vessel has drifted sideways. <a href="https://seaworks.io/usv/dp">Source</a></figcaption>
</figure>

`VNAV_HDG_CAPTURE` requests a new capture on a transition from zero to a nonzero value. Return it to zero before requesting another capture. `VNAV_DP_CAP_HDG` requests capture of the shared heading target through the DP parameter interface. These are parameter-level commands, not buttons that are present on every workspace. Do not use capture to conceal a heading calibration error.

## How the controller calculates yaw demand

The proportional term responds to the angular error. Outside the heading deadband, a larger error produces a larger requested correction. The damping term responds to the rate at which the vessel is already turning. It helps oppose rapid rotation that might otherwise cause overshoot. The final normalized demand is limited before it can reach the allocation and actuator stages.

| Parameter | Practical meaning |
| --- | --- |
| `VNAV_ENABLE` | Master navigation enable |
| `VNAV_HDG_ENABLE` | Enables the shared heading controller, subject to the effective heading gate |
| `VNAV_HDG_DBAND` | Heading-error interval in degrees in which proportional correction is zero |
| `VNAV_HDG_KP` | Normalized proportional demand per degree outside the deadband |
| `VNAV_HDG_KD` | Damping per degree/second of earth-frame yaw rate |
| `VNAV_HDG_MAX_YAW` | Maximum normalized heading demand, expressed as a percentage |
| `VNAV_MAN_OVR` | Allows stick movement outside neutral to inhibit automatic navigation. Leave enabled and verify stick intervention during commissioning. |

The proportional gain must be positive for valid heading control; damping must be nonnegative and the maximum yaw percentage must be greater than zero and at most 100. The bundled metadata lists `VNAV_HDG_KI` as reserved, so do not treat it as an active integral tuning adjustment.

{% capture advanced %}
Suppose the deadband is 2°, the proportional gain is 0.02 per degree, the damping gain is 0.01 per degree/second and the demand limit is 30%. At +8° error and +3°/s yaw rate, the proportional term is 0.16 and damping subtracts 0.03, leaving +0.13 or 13% normalized demand. At +1° error the proportional term is zero, but damping can still request an opposing correction. These numbers illustrate the documented terms, not suitable defaults or a prescription for a vessel.
{% endcapture %}
{% include details.html title="Advanced: an illustrative heading calculation" body=advanced %}

See [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}) for the distinction between valid numeric constraints, suggested low-demand starting bands and actual calibrated authority.

## Which actuators can assist?

Heading mode can use configured bow and stern thrusters to correct yaw. Each requires a valid manual input and output route, calibrated neutral and direction, heading participation enabled and usable geometry. Follow [bow and stern thruster commissioning]({{ '/manual/thrusters/' | relative_url }}) before enabling heading participation.

Coordinated VSP can use both drives to correct yaw, with optional bow-thruster assistance in the AFT layout. In addition to calibrated manual vector control, verify the drive geometry, rotor readiness and heading ownership. See [control allocation]({{ '/manual/control-allocation/' | relative_url }}).

## Prepare and observe Heading Hold

1. Keep propulsion safely disabled by independent means while preparing configuration. Select Free and centre the controls.
2. Verify the compass, manual routes, stop pulses and the physical sign of each participating drive.
3. In **Parameters**, review `VNAV_ENABLE`, `VNAV_HDG_ENABLE`, the heading gains and the output limits. For coordinated VSP, review **Auto heading** in Propulsion as well.
4. Set a modest verified output limit appropriate to the mechanism. Do not use a generic force capacity or gain taken from another model.
5. Request Heading from the transmitter. Check **Requested mode**, **Reported state**, **Reasons**, actual/target heading and heading calculation in DP or the Heading card.
6. Return to Free and confirm the release behaviour before proceeding to controlled on-water tests.

Some readiness checks may require operating equipment, such as valid rotor speed. A safe bench test may deliberately remain in a waiting state; do not defeat a gate simply to obtain an active indication.

{% capture callout %}
If the correction turns the vessel away from its target, return to Free and make propulsion safe. Check heading orientation, actuator calibration, installation geometry and the applicable heading sign settings. Increasing the gain is not a remedy for reversed correction.
{% endcapture %}
{% include admonition.html type="caution" title="A wrong correction sign makes the error worse" body=callout %}

## Recognize poor response

If the vessel turns repeatedly past the target, check whether demand is too aggressive for its inertia, whether damping and slew limits are appropriate and whether sensor readings are stable. If the target is correct but there is no response, inspect reasons and ownership before changing gains. If the heading is approximately correct but the boat drifts away, that may be normal Heading Hold behaviour.

If **Reasons** reports heading rearm required, select Free and centre the controls before requesting Heading again. Confirm the rearm reason clears and verify actuator ownership.

Continue with [navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}) and [navigation commissioning]({{ '/manual/navigation-commissioning/' | relative_url }}).
