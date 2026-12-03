---
title: Understanding vessel movement
description: Learn how heading, course, translation and rotation relate to navigation.
permalink: /manual/vessel-movement/
---

When you steer a model ship yourself, you continuously judge where the hull is, where its bow points and how it responds to the controls. Navigation assistance attempts to do part of that work. It needs a description of the vessel's motion that is independent of the direction in which you are watching from the bank.

## Two ways to describe the same movement

Navigation uses both an earth-fixed reference and a vessel-fixed reference. The earth-fixed reference stays aligned with north and east. The vessel-fixed reference turns with the hull. Its forward axis points towards the bow and its sideways axis points towards starboard. A positive yaw rotates the bow clockwise when viewed from above in the usual marine heading convention.

| Term | What it describes | Example |
| --- | --- | --- |
| Heading | Direction in which the bow points | Bow pointing north at 000° |
| Course over ground | Direction of movement over the ground | Hull drifting east at 090° |
| Surge | Forward or backward motion relative to the hull | Leaving a berth ahead |
| Sway | Sideways motion relative to the hull | Moving towards a quay |
| Yaw | Rotation about the vertical axis | Turning to starboard |
| Yaw rate | Speed of heading change | Turning 5° each second |

A vessel can face north while moving east. This is common when a crosswind pushes a stationary model sideways or when the operator deliberately uses transverse thrust. A GPS course display is not a substitute for heading, especially when the vessel is barely moving.

## Why the controller needs heading

Suppose a boat has drifted two metres east of its desired position. The controller needs to request a westward correction. If the bow points north, west is towards port. If the bow points south, west is towards starboard. The geographical correction has not changed, but the appropriate drive command has.

The controller must transform the desired correction into the vessel's frame before distributing the demand to the propulsion equipment. If its estimated heading is wrong, even a correctly measured position error can produce thrust in the wrong direction.

{% capture callout %}
A ship with independently steerable or vectoring drives can deliberately move sideways or astern without changing its heading. At rest, course over ground can be unstable or undefined, while a healthy heading estimate should still be meaningful.
{% endcapture %}
{% include admonition.html type="info" title="Heading is not the direction of travel" body=callout %}

## Read an angle across north

Heading wraps around at 360°. If the target is 005° and the actual heading is 355°, the shortest correction is +10°, not −350°. Likewise, changing from 005° to a target of 355° requires −10°. Navigation displays express a signed heading error so you can understand which way the correction should act.

## Distinguish position error from velocity

Position error describes displacement from a target in metres. Velocity describes how quickly position changes in metres per second. A vessel may be several metres away but already moving rapidly towards its target. A well-behaved controller must consider both: demanding more thrust simply because the distance is large may cause overshoot.

The DP display separates north/east error and velocity from surge/sway demand. The former describe the estimated situation; the latter describe the correction being requested. Neither a normalized demand nor a PWM pulse is a measured force.

## Worked example

A model is facing east and drifting north. North is now on its port side. A northward velocity does not mean the model is moving ahead. A correction intended to slow the drift southwards would be towards its starboard side. If the model turns, the same southward correction must be transformed again.

These examples describe geometry, not recommended drive assignments. The actual thrust direction must be verified for the installed equipment.

## Next steps

Continue with [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }}) and [Hold a heading or position]({{ '/manual/navigation/' | relative_url }}). See [propulsion fundamentals]({{ '/manual/propulsion-fundamentals/' | relative_url }}) for forces and turning moments.
