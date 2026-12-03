---
title: Hold a heading or position
description: Understand Free, Heading Hold and Dynamic Positioning, and the difference between mode requests and authority.
permalink: /manual/navigation/
---

Vektor offers navigation assistance to reduce the amount of continuous correction needed while manoeuvring a model ship. Heading Hold aims to maintain the bow direction. Dynamic Positioning (DP) aims to maintain a geographical position as well as a heading. These objectives are different from following a route of waypoints or navigating to a selected destination.

Before using either feature, complete [the sensor checks]({{ '/manual/navigation-sensors/' | relative_url }}) and [propulsion commissioning]({{ '/manual/propulsion-fundamentals/' | relative_url }}).

For practical configuration ranges and trial guidance, see [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}).

## The three modes

| Requested mode | Objective | What not to assume |
| --- | --- | --- |
| Free (0) | No Heading Hold or DP request | Not a motor stop; normal routed manual commands may remain active |
| Heading Hold (1) | Maintain a captured heading | Not geographical position hold |
| Full DP (2) | Calculate position and heading corrections | Not proof of automatic translation or heading ownership |

A boat in Heading Hold may drift sideways in wind or current. The controller's objective is orientation, not preventing every displacement. DP has the additional objective of station keeping, but its ability to achieve that depends on sensor quality, available thrust, control tuning and authority.

<figure class="manual-figure">
  <a href="{{ '/assets/images/navigation/dp_axes_freedom.png' | relative_url }}"><img src="{{ '/assets/images/navigation/dp_axes_freedom.png' | relative_url }}" alt="Overhead view of a vessel with arrows pointing fore and aft, sideways, and around the hull" width="1061" height="428" loading="lazy"></a>
  <figcaption>Surge is fore-and-aft motion, sway is sideways motion, and yaw is rotation. Heading Hold corrects yaw. Full DP also calculates surge and sway corrections. <a href="https://seaworks.io/usv/dp">Source</a></figcaption>
</figure>

## Request a mode with your transmitter

Use one three-position switch to request Free on low, Heading Hold in the middle and Full DP on high. In **Functions**, select **NavMode (3-position)**, assign the switch's RC channel and use **Level** mode. Follow [the triggered functions chapter]({{ '/manual/triggered-functions/' | relative_url }}) to set the thresholds and verify that the controller responds to action type 7.

Use measured switch positions rather than guessing pulse widths. Check all three positions in RC Inputs, and confirm the requested mode in DP. Guard bands retain the preceding request, so a switch in a transition region is not a reliable way of leaving assistance. Ensure there is an unambiguous Free position you can reach immediately.

The master navigation parameter `VNAV_ENABLE` and the separate `VNAV_HDG_ENABLE` and `VNAV_DP_ENABLE` settings determine which control calculations are enabled. The effective function gate and firmware supervisor impose further requirements. Selecting a mode does not turn these requirements off.

{% capture callout %}
Returning to Free removes the navigation request, but manual routes and other functions may still command motion. Keep the sticks neutral when changing modes and have an independent means of safely stopping propulsion. Do not rely on a software display or wireless connection as the only way to stop the model.
{% endcapture %}
{% include admonition.html type="caution" title="Free is not an emergency stop" body=callout %}

## Request, calculation, state and ownership

Think of assistance as a sequence of checks, not a single on/off switch:

1. The transmitter or another supported request source selects a navigation mode (`VNAV_MODE`).
2. The corresponding controller requires enabled settings and valid estimates and targets.
3. The navigation supervisor reports the effective state (`NAV_STATE`) and reasons (`NAV_RBITS`).
4. Supported components must accept publication of the requested correction before automatic output authority exists.
5. The physical installation must turn that command into the intended force.

These stages can disagree. A nonzero yaw demand may be displayed while output ownership is unavailable. A software owner may be confirmed while a motor is disconnected. Neither a green calculation indicator nor a map marker substitutes for checking the complete chain.

## Check which drives can make corrections

| Propulsion setup | What to check in Vektor |
| --- | --- |
| Tunnel-thruster Heading Hold | Request Heading and check for **Heading assist** in the bow or stern thruster's state. This control path calculates Full DP demand without sending translation commands to the drives. |
| Coordinated VSP pair in an AFT or VWT layout | Look for `VNAV_VSP_EN` in the connected controller's parameters. After setup, check **Heading ownership confirmed** or **DP translation ownership confirmed** in DP, then check the per-drive authority flags. |
| Azipods, Ferry or an unverified setup | Treat DP readings as diagnostics until you have verified that the controller can command the drives automatically in that layout. |

Use the [commissioning procedure]({{ '/manual/navigation-commissioning/' | relative_url }}) to verify that the drives respond in the expected direction.

## Where to go next

Learn [Heading Hold]({{ '/manual/heading-hold/' | relative_url }}) first, then [Dynamic Positioning]({{ '/manual/dynamic-positioning/' | relative_url }}). Read [control allocation]({{ '/manual/control-allocation/' | relative_url }}) to understand how corrections reach the drives, [navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}) to interpret waiting and fault states, and [navigation commissioning]({{ '/manual/navigation-commissioning/' | relative_url }}) for a staged test procedure. The [DP workspace]({{ '/app/dp/' | relative_url }}) is the reference for monitoring these values.
