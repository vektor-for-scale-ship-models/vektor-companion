---
title: Understand control allocation
description: Learn how requested forces and turning moments are distributed between supported propulsion components.
permalink: /manual/control-allocation/
---

Navigation produces a request for the vessel as a whole. A heading controller may request a clockwise turning moment, while DP may also request a forward or sideways force. Control allocation is the process of translating these requests into commands for the available propulsion equipment.

## Why allocation is needed

Two drives do not necessarily need identical commands. A drive close to the vessel's reference centre has less leverage for some turning movements than one positioned farther away. A stronger drive can also produce a greater force for a similar normalized demand. The allocator needs to know where the drives are and how much force each can contribute.

Consider two transverse thrusters at opposite ends of a ship. Equal sideways forces in the same direction can move the ship sideways, while opposing forces can rotate it. If the bow thruster is much stronger than the stern thruster, identical percentage commands do not produce equal forces. The controller must account for relative capabilities and positions.

## A common coordinate system

Use one vessel reference point for all actuator positions. The coordinated VSP settings use metres, with positive X forward and positive Y towards starboard. Port positions have negative Y. Measure the physical locations relative to that reference rather than taking distances from the graphical hull preview.

| Example drive position | X | Y |
| --- | ---: | ---: |
| Port aft VSP | −0.30 m | −0.10 m |
| Starboard aft VSP | −0.30 m | +0.10 m |

These positions are illustrative for a small model, not recommended dimensions. The documented AFT allocator requires negative X positions and permits an optional bow contribution. VWT requires nonnegative X and excludes the bow. The current Ferry layout presentation does not establish a corresponding firmware allocation mode.

{% capture advanced %}
In the forward/starboard coordinate system, a drive at (x, y) applying forces (Fx, Fy) contributes a yaw moment x × Fy − y × Fx. A transverse force applied forward of the reference has a positive clockwise moment; an identical force applied aft has a negative moment. A force acting through the reference produces no moment about that point. This is general mechanics, not a reconstruction of the firmware allocator algorithm.
{% endcapture %}
{% include details.html title="Advanced: why position changes the turning moment" body=advanced %}

## Relative force capacities

The coordinated VSP allocator uses the configured capacities of the two drives at full normalized vector, and optional AFT bow capacity at its heading maximum. Use one consistent relative force scale across the drives and the maximum force requests. The yaw moment uses the corresponding force-metres. A value of 1 in an arbitrary relative scale does not mean one newton unless your scale was established in newtons.

Even identical servos and motor controllers can produce different thrust on the two sides. Rotor speed, mechanical calibration, propeller geometry and the hull affect the result. Use the actual drive capacities and verify the vessel's response at conservative force limits.

## Configure the coordinated path

Before enabling `VNAV_VSP_EN`, use [the VSP commissioning guide]({{ '/manual/vsp/' | relative_url }}) to calibrate both drives, confirm both vector modes, verify all rod routes and independent RPM paths, and establish correct thrust directions. Review **Auto heading** in [Propulsion — Voith Schneider drives]({{ '/app/propulsion-vsp/' | relative_url }}).

| Setting | What it describes |
| --- | --- |
| `VNAV_VSP_EN` | Set to 1 to select coordinated VSP navigation. At 0, Heading Hold uses the configured tunnel thrusters. |
| `VNAV_VSP1_X`, `VNAV_VSP1_Y` | Port drive coordinates in metres |
| `VNAV_VSP2_X`, `VNAV_VSP2_Y` | Starboard drive coordinates in metres |
| `VNAV_VSP1_F`, `VNAV_VSP2_F` | Drive force capacities |
| `VNAV_VSP_BOW_F` | Optional AFT bow capacity; zero excludes bow |
| `VNAV_AL_MAX_SRG`, `VNAV_AL_MAX_SWAY` | Maximum requested forward and sideways force |
| `VNAV_AL_MAX_YAW` | Maximum requested yaw moment |

Set all three demand limits above zero. After saving the geometry and force limits, check the allocator for geometry and readiness blockers.

Tunnel-thruster Heading Hold uses each thruster's distance, direction and heading limit along with the navigation yaw moment limit. Enter each thruster distance as a positive magnitude. See [Tunnel Thrusters]({{ '/app/propulsion-thrusters/' | relative_url }}).

{% capture callout %}
The app may show `VNAV_VSP_RPM` as **Minimum measured shaft RPM**. The parameter is deprecated. Check governor status and routed RPM input readiness on both drives before testing automatic control.
{% endcapture %}
{% include admonition.html type="compatibility" title="Check governor and RPM readiness" body=callout %}

For example demand scales and guidance on keeping the control gains separate from actual force limits, see [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}).

## Limits and ownership

Saturation limits part of the requested force or turning moment. Slew limiting bounds how quickly a command changes. Both can reduce the vessel's response while the drives remain under automatic control.

A fresh allocator status with Heading ownership confirmed or DP translation ownership confirmed means software publication was accepted. This is not a force sensor. Inspect individual drive authority, governor status and physical output signals, then compare them with actual movement. The detailed flags are explained in [Navigation parameters and diagnostics]({{ '/app/navigation-reference/' | relative_url }}).

If a drive becomes unavailable, return to Free and centre the controls. Check allocator status for neutral, output, geometry, RPM and rearm blockers before requesting assistance again. A nonzero bow capacity adds a bow-thruster readiness check in AFT. Set bow capacity to zero for VWT.

## Practical verification

First establish correct manual motion in each individual axis. Verify heading correction before asking for simultaneous translation and rotation. If translation causes an unexpected turn, compare the actual installation with the stored geometry, force capacities and drive mapping. If the allocation status is saturated, investigate whether the request exceeds the available capacity rather than increasing gains to force a larger request.

Continue with [Navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}) and [Commission navigation assistance]({{ '/manual/navigation-commissioning/' | relative_url }}).
