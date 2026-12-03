---
title: Understand Dynamic Positioning
description: Station keeping, target capture, position and velocity control, and how to verify drive ownership.
permalink: /manual/dynamic-positioning/
---

Dynamic Positioning is an attempt to keep the vessel near a captured geographical point while also controlling its heading. Unlike Heading Hold, DP needs a usable absolute position and velocity estimate as well as heading. A model must also have suitable propulsion and enough authority to oppose disturbances in the required directions.

## What a DP target represents

The target is a stored position, not a waypoint selected by clicking on the map in the current app. The map shows the target reported by the controller. `VNAV_DP_CAP_POS` requests a capture when changed from zero to nonzero, waiting for valid position and velocity and enabled DP. Return the parameter to zero before requesting another capture. `VNAV_DP_CAP_HDG` similarly requests capture of the shared heading target. Check the target returned by the firmware instead of assuming that a parameter write has captured a valid position immediately.

The target radius describes the configured position tolerance before the vessel is considered stable. It is not a geofence, an obstacle clearance guarantee or a promise that the model will remain inside the circle.

## From position error to correction

Consider a boat that has drifted east of its target. The position error describes how far and in which direction the target lies. A position controller can convert that displacement into a desired correction velocity. A velocity controller compares the desired velocity with the estimated motion and requests a correction. Speed, acceleration and allocation limits constrain this request.

For example, if the boat is already moving towards the target quickly, the velocity correction may need to decrease rather than increase propulsion. This is why the demand arrow need not point exactly along the straight line to the target. Near the target, position noise and velocity estimates influence whether the vessel settles or continually makes small corrections.

| Parameter | Purpose |
| --- | --- |
| `VNAV_DP_ENABLE` | Enable position and velocity control when DP is requested |
| `VNAV_DP_RADIUS` | Position tolerance in metres |
| `VNAV_DP_POS_KP` | Position error to desired velocity gain |
| `VNAV_DP_MAX_SPD` | Maximum correction speed in m/s |
| `VNAV_DP_VEL_KP` | Velocity tracking gain |
| `VNAV_DP_VEL_FILT` | Velocity estimate filter frequency in Hz |
| `VNAV_DP_ACC_LIM` | Maximum acceleration command in m/s² |

The bundled catalog lists zero defaults for these settings, apart from the separate heading demand limit. These are not a ready-to-sail tuning profile. Some fields named like advanced controls, including `VNAV_DP_VEL_KI`, `VNAV_DP_POS_FILT` and `VNAV_DP_YAW_PRI`, are marked reserved. Their presence does not establish that the current firmware uses them.

{% capture callout %}
A target radius smaller than the uncertainty in position can cause the requested correction to change repeatedly even while the hull is stationary. Start by observing stationary position quality and the physical response of the model. A smaller radius or larger gain cannot make an inaccurate sensor more accurate.
{% endcapture %}
{% include admonition.html type="info" title="The radius is not GPS accuracy" body=callout %}

The controller divides its acceleration command by `VNAV_DP_ACC_LIM` to calculate normalized demand. Reducing the limit can increase normalized demand at the same velocity error. See the [navigation tuning guide]({{ '/manual/navigation-tuning/' | relative_url }}) for gain, acceleration scale and actuator limits.

## Calculation versus translation

The tunnel-thruster control path calculates Full DP demand without sending translation commands to the drives. A coordinated VSP pair in an AFT or VWT layout can accept those commands when its readiness checks pass. In DP, check **DP translation ownership confirmed** (allocator bit 7) and the per-drive authority flags alongside **DP calculation**.

Even when ownership is confirmed, the actual force may be reduced by rotor speed, saturation, slew limits, power or the mechanical response. A vessel lacking enough transverse force will not necessarily hold a point against wind or current. The model operator must remain able to intervene.

## Interpret the display

The DP map can show the fused vessel location, captured target, tolerance circle, heading indicators and distance. The optional XTD (cross-track distance) measures perpendicular distance from the vessel to a line through the captured target in the target heading direction. It is not the radial distance to the target and does not indicate a route-following mission.

<figure class="manual-figure">
  <a href="{{ '/assets/images/navigation/dp_mode_dst.png' | relative_url }}"><img src="{{ '/assets/images/navigation/dp_mode_dst.png' | relative_url }}" alt="A blue arrow runs from the vessel to its projection on the target heading line, and a red arrow runs along that line from the projection towards the target" width="1061" height="428" loading="lazy"></a>
  <figcaption>The blue arrow shows the sideways offset to the target heading line. The red arrow shows the remaining distance along that line. The DP map's distance to target is measured directly from the vessel to the green target dot. <a href="https://seaworks.io/usv/dp">Source</a></figcaption>
</figure>

A recent track shows where fresh fused position samples have been, not a planned route. If the position becomes invalid the trail is cleared. For a complete description of map settings, telemetry and freshness, see [DP workspace]({{ '/app/dp/' | relative_url }}).

## Pilot intervention and recovery

Select Free and use the independent propulsion stop whenever the response is unexpected. Keep `VNAV_MAN_OVR` enabled so stick movement can inhibit automatic navigation. Verify the response during [commissioning]({{ '/manual/navigation-commissioning/' | relative_url }}). Coordinated VSP checks for neutral before taking control. After a loss of ownership, select Free and centre the controls before attempting to re-engage.

Do not test DP by intentionally allowing a model to drift towards an obstruction. Commission the sensors, manual controls, heading assistance and allocation first, then test in open water where the operator has room to recover the vessel.

{% capture callout %}
Station keeping uses position, heading and configured propulsion. It does not establish detection of swimmers, obstacles, other boats or the shoreline. Remain in visual control and keep an immediate manual recovery option.
{% endcapture %}
{% include admonition.html type="danger" title="DP is not collision avoidance" body=callout %}

Continue with [control allocation]({{ '/manual/control-allocation/' | relative_url }}), [readiness]({{ '/manual/navigation-readiness/' | relative_url }}) and [the commissioning procedure]({{ '/manual/navigation-commissioning/' | relative_url }}).
