---
title: Set up Voith Schneider drives
description: Commission VSP linkages, rod travel, rotor direction and manual thrust-vector control.
permalink: /manual/vsp/
---

A Voith Schneider propeller (VSP) uses a rotating assembly of blades whose pitch changes cyclically. The control mechanism changes the blade pitch pattern to direct the resulting thrust. On a scale installation, two servo-driven rods commonly control this mechanism, while a separate motor turns the rotor. Changing the rods can alter the direction and magnitude of thrust without reversing the rotor itself.

{% include reference-figure.html image="vsp-blades" %}

For RC scale vessels, the [VSP65BM](https://www.bauer-modelle.com/en/Voith-Schneider-Propeller-VSP-65.BM-mit-Brushlessmotor/4.9100) and [eVSP65BE](https://www.bauer-modelle.com/en/Voith-Schneider-Propeller-eVSP65BE/4.9200BE) from [Bauer-Modelle](https://www.bauer-modelle.com/) are very good options to consider. Both are purpose-built model drives with brushless motors. The eVSP65BE has a particularly low-profile direct-drive arrangement, useful in shallow hulls such as double-ended ferries and offshore vessels. The manufacturer's product pages show the actual model units and their installation details. Follow the mechanical installation and linkage instructions for your chosen drive.

<div class="vsp-product-figures">
  <figure class="manual-figure">
    <a href="https://www.bauer-modelle.com/en/Voith-Schneider-Propeller-VSP-65.BM-mit-Brushlessmotor/4.9100"><img src="https://www.gb-modellbau.de/WebRoot/Store6/Shops/61433551/5A81/9813/B785/075F/1D84/0A0C/6D02/03C0/Voith_Schneider_VSP65BM.JPG" alt="Bauer-Modelle VSP65BM with a separate brushless motor and toothed belt driving the five-blade rotor" loading="lazy" decoding="async" referrerpolicy="no-referrer"></a>
    <figcaption><strong>VSP65BM</strong> — Belt-driven model VSP with a separate brushless motor.<span class="reference-credit">Photo source: <a href="https://www.gb-modellbau.de/Voith-Schneider-Propeller-VSP-65BM-mit-Brushlessmotor">GB-Modellbau</a></span></figcaption>
  </figure>
  <figure class="manual-figure">
    <a href="https://www.bauer-modelle.com/en/Voith-Schneider-Propeller-eVSP65BE/4.9200BE"><img src="https://www.gb-modellbau.de/WebRoot/Store6/Shops/61433551/5A81/9C70/20A1/7ECC/2451/0A0C/6D02/2D71/Voith_Schneider_VSP65BE.JPG" alt="Bauer-Modelle eVSP65BE with a flat brushless motor integrated above its blue rotor housing" loading="lazy" decoding="async" referrerpolicy="no-referrer"></a>
    <figcaption><strong>eVSP65BE</strong> — Low-profile direct-drive VSP for shallow hulls.<span class="reference-credit">Photo source: <a href="https://www.gb-modellbau.de/Voith-Schneider-Propeller-VSP65BE-mit-Brushlessmotor">GB-Modellbau</a></span></figcaption>
  </figure>
</div>

## How a VSP produces thrust

Watch how each blade changes its angle as it travels around the rotor. Changing the pitch pattern alters the combined thrust direction and magnitude while the rotor can continue turning in the same direction. This is what allows a VSP-equipped model to manoeuvre sideways or reverse without steering a conventional rudder.

{% include reference-figure.html image="vsp-motion" expanded=true %}

{% include reference-figure.html image="vsp-forces" expanded=true %}

## Understand the three commands

Each VSP component has two control axis inputs and one RPM input. It produces two rod output signals and one motor output signal. The rod outputs control the mechanism; the RPM output controls the motor or ESC. The two jobs must be commissioned separately because correct shaft rotation does not prove correct blade pitch, and correct rod movement does not prove correct shaft speed.

Use `VSPn_VMODE` on controllers that report it to select how each drive interprets IN1 and IN2. Rod mode takes rod-coordinate demands. Manual thrust-vector mode takes forward or reverse demand on IN1 and port or starboard demand on IN2, then calculates rod positions using drive rotation and installation angle.

{% capture callout %}
The rotor speed, blade geometry, linkage and water flow affect the actual force. The circular limiter restricts commanded rod travel. A 50% mapped demand is not a calibrated measurement of 50% of the drive’s maximum force.
{% endcapture %}
{% include admonition.html type="info" title="Rod displacement is not thrust force" body=callout %}


## Identify the arrangement

| Layout | Meaning |
| --- | --- |
| AFT | Both VSP units aft of the vessel reference centre. The documented coordinated allocator can use optional configured bow capacity. |
| VWT | Units positioned towards the centre or forward. The documented coordinated allocator uses nonnegative longitudinal positions and excludes bow capacity. |
| Ferry | App vessel presentation and commissioning preset. Firmware allocation support is not established by the bundled layout metadata. |

VSP1 is port and VSP2 starboard. Record the physical rotation of each rotor viewed from above and the mounting angle relative to the bow. Hull presentation adjustments in Settings are not a substitute for these physical values.

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

## Connect the VSP components

Select the layout that matches your vessel, review the recommended route preset in Routing and apply only after checking your actual wiring. The preset is a local draft, not an automatically installed configuration.

A single drive needs six routes when all three commands and all three outputs are connected. This example uses a stick and a separate RPM control for VSP1. It is illustrative, not a fixed wiring assignment.

| Source | Destination | Purpose |
| --- | --- | --- |
| RC1 | VSP1.IN1 | First axis demand |
| RC2 | VSP1.IN2 | Second axis demand |
| RC3 | VSP1.RPM_IN | Motor or target RPM request |
| VSP1.OUT1 | PWM1 | First rod servo |
| VSP1.OUT2 | PWM2 | Second rod servo |
| VSP1.RPM_OUT | PWM3 | Motor ESC |

Repeat for VSP2 with its actual control and output assignments. Receiver sources can be shared where that matches the intended control scheme, but each destination accepts one producer. Do not route the raw RPM command directly to the motor if you intend to use the governor.

## Establish rod centres and safe travel

With the rotor unable to turn, put the linkage in its mechanical neutral position. Establish the safe physical PWM range of each rod servo first. Open Propulsion → Main Drives and use VSP 1 or VSP 2. **Rod center X** and **Rod center Y** set logical centre pulses before final PWM mapping. Adjust the centre values and physical linkage in accordance with the mechanism's design. They are not necessarily the pulse values measured at the output connector.

The **Limiter size** defines the radius of a circular travel limit in logical PWM microseconds. The component maps each axis into a displacement around its rod centre and limits their combined displacement to this circle. It prevents the two axes from independently demanding full travel in a diagonal direction. Physical calibration still matters: the circular limit is defined in command coordinates, not in millimetres of movement or measured blade angle.

{% capture advanced %}
For an illustrative radius of 50 µs, one axis can request a displacement of 50 µs while the other is centred. If both axes request 50 µs simultaneously, their combined displacement would be about 70.7 µs. Limiting that vector to radius 50 produces approximately 35.4 µs on each axis before rounding and final output mapping. This is a geometric illustration, not a recommendation to set the limiter to 50. Unequal servo scaling or linkage geometry can still produce unequal physical travel.
{% endcapture %}
{% include details.html title="Why the limiter is circular" body=advanced %}

Start with mechanically conservative travel and check the whole intended command range, including diagonal combinations. If a rod approaches a mechanical stop, stop and correct the linkage, pulse range or limiter. Do not tune a running rotor to find its mechanical limits.

## Check rotor rotation and speed

The direction setting describes CW or CCW when viewed from above. It is used in the rod and vector mapping. It does not by itself establish the actual motor wiring or reverse the shaft. Check the physical direction separately with the machinery in a safe test condition.

Begin with the motor control behaviour understood, including the stop pulse after PWM mapping. If you have shaft RPM sensors, use Hardware → RPM to inspect both speed readings and magnet detection. See [Regulate shaft RPM]({{ '/manual/rpm-governor/' | relative_url }}) before enabling closed-loop control.

## Commission manual thrust-vector control

On firmware that reports the vector parameters, the VSP tabs include **Use thrust-vector inputs (VMODE = 1)**. In this mode you request a vessel-relative direction instead of directly requesting rod coordinates. This is particularly useful when the drives are mounted differently or rotate in opposite directions.

Set the rotation correctly and configure the **Installation angle** as the local forward axis clockwise from the vessel bow. This angle (`VSP1_MAP_ANG` for VSP1) is distinct from the older rod-coordinate correction (`VSP1_THR_ANG`). Do not adjust both indiscriminately to correct one observed direction error.

Enable vector mode only with the machinery safe. Centre both inputs after changing modes; the firmware requires a neutral transition. Inspect the reported vector state. Then verify one direction at a time and confirm actual thrust safely on the water. Test longitudinal commands, transverse commands and combinations. If direction is wrong, review rotation, mounting angle, rod assignments and physical PWM inversion before increasing demand.

The vector deadband is the half-width around logical 1500 µs used for neutral and safe transitions. Vector slew sets the maximum rate of change of normalized demand. Neutral or invalid input commands an immediate stop. Use the actual drive geometry to establish correct motion before adjusting slew.

## Understand authority and readiness

The General tab displays vector state, mapped demand and authority where available. MANUAL indicates manual publication ownership. AUTOHDG and DP refer to supported navigation contributions, VRS to roll correction, and GUARD to a protective condition. These flags can appear independently. They describe firmware publication, not measured force or guaranteed movement.

{% capture callout %}
For coordinated Heading Hold, enable `VNAV_VSP_EN`, configure both drives for vector control and verify geometry, rod calibration and rotor readiness. In DP, check **Heading ownership confirmed**. Roll stabilization is inhibited while either drive uses or transitions through vector control. See [control allocation]({{ '/manual/control-allocation/' | relative_url }}).
{% endcapture %}
{% include admonition.html type="compatibility" title="Commission manual thrust before coordinated control" body=callout %}

## Verify the installation

{% capture checks %}
- Port and starboard units and rotation directions are identified.
- All axis, rod and RPM routes are verified.
- Rod centres and the circular limiter keep both mechanisms clear of end stops.
- Physical PWM mappings and ESC stop pulses are verified.
- Each rotor runs in its documented direction.
- If vector mode is used, both axes return to neutral and actual thrust follows the requested direction.
- If RPM feedback is used, both sensors are identified and validated independently.
{% endcapture %}
{% include checklist.html title="VSP commissioning checklist" body=checks %}

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Mechanism binds at diagonal commands | Limiter, physical travel and linkage geometry |
| Rotor turns but thrust direction is wrong | Rotation, rod assignment, mapping angle and actual linkage movement |
| Vector mode waits at centre | Raw routed input values and vector deadband on both axes |
| Motor does not start | RPM_IN route, governor state, target configuration and feedback |
| Displayed vector is present but no motion | Authority, actual PWM, ESC and mechanism; mapped demand is not thrust feedback |

## Related chapters

[VSP application reference]({{ '/app/propulsion-vsp/' | relative_url }}) · [Regulate shaft RPM]({{ '/manual/rpm-governor/' | relative_url }}) · [Propulsion fundamentals]({{ '/manual/propulsion-fundamentals/' | relative_url }}) · [Hold a heading or position]({{ '/manual/navigation/' | relative_url }})
