---
title: Use bow and stern thrusters
description: Set up independent transverse thrusters for manual control and supported heading assistance.
permalink: /manual/thrusters/
---

A tunnel thruster produces a sideways force through the hull. A bow thruster is particularly useful when approaching a berth or turning at low speed. A stern thruster can help control the other end of the hull. Vektor treats these as separate components, even when the main drive is a VSP or azipod arrangement.

{% include reference-figure.html image="bow-thruster" %}

## Understand the manual signal path

The thruster component receives a routed input, applies its neutral interval, manual travel limit and slew behaviour, then publishes a logical output. The Router connects that output to the physical PWM channel, where the output mapping applies. Connecting the receiver directly to the ESC bypasses these component behaviours.

| Thruster | Input destination | Output source |
| --- | --- | --- |
| Bow | THRBOW.IN | THRBOW.OUT |
| Stern | THRSTN.IN | THRSTN.OUT |

For example, RC5 → THRBOW.IN and THRBOW.OUT → PWM7 provide a two-route signal path for one bow thruster. Use the correct connector and receiver assignment on your model, not necessarily RC5 and PWM7.

## Establish neutral and travel

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

Open Propulsion → Tunnel Thrusters, then Bow or Stern. Keep the master enable off while preparing the route and physical output mapping. The **Neutral / stop pulse** (`THR_BOW_MID` or `THR_STN_MID`) is the logical stop and neutral reference in the component. It must result in the physical ESC stop after PWM mapping and inversion. Do not assume that a logical 1500 µs always produces exactly 1500 µs at the connector.

The inclusive neutral deadband is a range around MID. With an illustrative MID of 1500 µs and DB of 30 µs, pulses from 1470 through 1530 µs are treated as neutral. A wider range can tolerate small receiver fluctuations but reduces sensitivity around the centre.

Travel is calculated symmetrically around MID, using the smaller distance from MID to either logical endpoint (1000 or 2000 µs). MAX is a fraction of that travel. This avoids allowing more command displacement on one side merely because the stop pulse is off-centre.

{% capture advanced %}
Suppose MID is 1450 µs. The available symmetric travel is min(1450 − 1000, 2000 − 1450) = 450 µs. With MAX = 0.6, the maximum displacement is 270 µs, giving logical limits of 1180 and 1720 µs. These values are illustrative and do not establish safe ESC pulses. The final physical PWM mapping is still applied.
{% endcapture %}
{% include details.html title="Worked example: a non-centred stop pulse" body=advanced %}

SLEW limits manual acceleration in symmetric travel fractions per second and also bounds automatic heading slew. Returning the input to neutral commands MID immediately. Verify that MID stops the ESC.

## Enable and check manual control

Apply the input and output routes and review their readback. With the machinery safe, check the raw input around neutral, then enable the component. A valid neutral input is required after enabling, input loss, route or configuration changes, or a loop gap over 100 ms. A disabled component or lost component input requests MID. By default, system-wide receiver loss disables all physical PWM signals. Verify that the equipment stops both on MID and when PWM disappears.

An existing function assignment of type 3 (bow) or type 4 (stern) can control the thruster gate. If the gate is blocked, check the saved assignment and its routed input. The Functions editor cannot create these assignments.

Test each thruster individually, first with the other drives safe. Verify which direction the bow or stern is pushed for each input direction. Use small demands and confirm that returning to neutral stops the drive. If movement is opposite to the intended command, isolate power and review transmitter direction and final PWM convention before changing heading sign settings.

## Participation in Heading Hold

A transverse thruster can also create a yaw moment because it is positioned away from the vessel centre. A bow and stern thruster can contribute differently to a requested turn depending on where they are mounted and the direction in which they push.

Set `HDG_EN` to let the thruster participate in Heading Hold. Enter `DST` as the positive distance from the vessel centre in centimetres, measured forward for bow or aft for stern. Calibrate `HDG_SIGN` for the pulse direction that produces a positive yaw correction. `HDG_MAX` caps automatic heading travel and must be at most `MAX`.

{% capture callout %}
Do not enable heading participation just to test a thruster. Establish reliable manual neutral, direction, output limits and the correct physical distance first. Supported heading control checks input, geometry, configuration and output conditions; manual override and other authority losses can prevent automatic operation. Select Free before attempting to rearm automatic authority after loss.
{% endcapture %}
{% include admonition.html type="caution" title="Manual commissioning comes first" body=callout %}

In Heading mode, a configured tunnel thruster can correct yaw. Check for **Heading assist** in the thruster state. The independent thruster path calculates Full DP demand without publishing translation commands. See [control allocation]({{ '/manual/control-allocation/' | relative_url }}) for VSP installations.

## Read the live status

The General page shows both actuator summaries; the Bow and Stern pages provide routes, settings and detailed reason flags. The Live command is the component pulse before final PWM scaling. The gate indicates whether master/function enable conditions allow operation, not whether an actuator actually moves or owns automatic control. Each status field can become stale independently after two seconds.

A Waiting for neutral state is an interlock, not necessarily a failure. Return the corresponding valid input to neutral. A heading-disabled reason can be entirely normal for a manually operated thruster. A manual-override reason describes heading availability and does not necessarily mean manual operation is faulty.

{% capture checks %}
- Bow and stern route assignments match the installed equipment.
- The physical ESC stop corresponds to the logical MID.
- Valid neutral permits motion after enabling.
- Each thruster pushes in the intended direction with a bounded manual command.
- Returning to neutral and disabling physically stop the thruster.
- Heading participation remains off until geometry, direction and navigation readiness have been commissioned.
- Diagnostic readings are fresh when used for troubleshooting.
{% endcapture %}
{% include checklist.html title="Thruster commissioning checklist" body=checks %}

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Waiting for neutral | Input route, raw pulse and configured neutral interval |
| Gate disabled | Master enable and any matching configured function slots |
| Output pulse changes but thruster does not move | Final PWM mapping, physical connector, ESC, motor supply and mechanical condition |
| Invalid heading geometry | Positive distance, heading sign, travel limits and compatible navigation setup |
| Manual works but heading does not | HDG_EN, neutral, authority, supervisor reasons and Free rearm |
| No fresh telemetry | Set `THR_TEL_HZ` above zero and check the connection. In the MAVLink inspector, look for fresh `THRBOW_` or `THRSTN_` samples. |

## Related chapters

[Tunnel Thrusters application reference]({{ '/app/propulsion-thrusters/' | relative_url }}) · [Propulsion fundamentals]({{ '/manual/propulsion-fundamentals/' | relative_url }}) · [Hold a heading or position]({{ '/manual/navigation/' | relative_url }})
