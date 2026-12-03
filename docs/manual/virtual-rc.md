---
title: Virtual RC controller
description: Use Vektor as a software transmitter to test routes and functions on the workbench.
permalink: /manual/virtual-rc/
---

**Virtual RC** turns the Vektor app into a software transmitter for the workbench. It’s useful when you’re adjusting routes, checking switch thresholds, or trying a sequencer trigger without setting up a physical transmitter each time. The app sends channel overrides to Vektor over an active **MAVLink 2** connection. That connection can be wired or wireless.

{% capture context %}
Virtual RC is available on desktop and Android. The feature sends commands to the connected controller rather than simulating a receiver locally. An offline Sequencer preview is a separate feature.
{% endcapture %}
{% include admonition.html type="compatibility" title="Desktop and Android only" body=context %}

## Open Virtual RC

On Desktop or Android, go to **Hardware → RC Input** and select **Virtual RC controller**. Desktop opens a separate window. Android opens an on-screen panel.

<figure class="manual-figure">
  <a href="{{ '/assets/images/virtual-rc-entry.png' | relative_url }}"><img src="{{ '/assets/images/virtual-rc-entry.png' | relative_url }}" alt="RC Input tab showing the Virtual RC and RC monitor buttons above the channel table" width="1480" height="870" loading="lazy"></a>
  <figcaption>Hardware → RC Input shows the Virtual RC button above the channel list. This bench controller reported no active receiver.</figcaption>
</figure>

The controller provides two sticks, four analog sliders, and eight switches. Use the channel selectors to match the controls to the RC channels used in your routes.

<figure class="manual-figure">
  <a href="{{ '/assets/images/virtual-rc-controller.png' | relative_url }}"><img src="{{ '/assets/images/virtual-rc-controller.png' | relative_url }}" alt="Virtual RC window showing Not transmitting, sticks, sliders, switches and channel assignments" width="796" height="775" loading="lazy"></a>
  <figcaption>The desktop Virtual RC controller is open with transmission stopped.</figcaption>
</figure>

## Map the virtual controls

The default assignment uses RC1–RC4 for the two stick axes, RC5–RC8 for the sliders and RC9–RC16 for the switches. You can assign controls to channels within RC1–RC18. If a selected channel is already occupied, the editor swaps the assignments instead of allowing two controls to drive the same channel. Inspect the complete mapping before sending: the collapsed extra switches still have assigned values.

The app sends logical pulses between 1000 and 2000 µs, with 1500 µs at the midpoint. This is not a guarantee of safe neutral for the equipment. **Settings → RC & PWM** contains the Virtual RC preferences, including transmission rate (2–100 Hz, initial default 10 Hz), stick self-centring, background transmission on focus loss and remembered slider positions. The defaults centre the sticks and stop transmission on Desktop focus loss. A saved slider position can be away from neutral if remembering positions is enabled.

{% capture context %}
Isolate propulsion and any mechanisms that could injure someone or damage the model. Check all assigned controls, not just the one you intend to move. A green indicator confirms a successful local transmission, not a receiver acknowledgement or a safe actuator state.
{% endcapture %}
{% include admonition.html type="danger" title="Virtual controls can move real equipment" body=context %}

## Run a workbench test

1. Keep propulsion and unrelated mechanisms physically unable to move. Connect Vektor to the controller over MAVLink 2 and wait for a heartbeat.
2. Assign a control to the channel you want to test. For example, assign a virtual switch to the RC channel that triggers a sequence. Check the positions of the other controls before sending.
3. Select **Start sending**, operate the control, and check the response. A green indicator confirms that Vektor sent an override. Check the reported channel or function status to confirm the controller accepted it.
4. Select **Stop & release** when finished. On Desktop, the window stops sending when it loses focus by default. Keep the Virtual RC window focused while testing and use the readouts in the main window to observe the result.

## Release and recover control

**Stop & release** stops periodic transmission and attempts a final release message if the connection is still available. If the link is already lost, that release cannot be guaranteed to reach the controller. Check the actual RC and PWM values and the attached equipment after releasing. Do not use the app as the only emergency stop.

`RC_OVERRIDE_TIME` controls when ordinary RC input resumes. Zero disables overrides and -1 disables the timeout. Use a finite positive timeout and verify the return to ordinary RC input with propulsion isolated. If the controller ignores overrides, check `RC_OPTIONS` and whether the app's MAVLink system ID falls within the accepted `MAV_GCS_SYSID` and `MAV_GCS_SYSID_HI` range. Keep the system-ID restriction in place.

Test radio binding, transmitter loss and manual recovery separately with the physical receiver. The app cannot establish these behaviours by sending virtual inputs.

## Troubleshooting

| Symptom | Investigate |
| --- | --- |
| Start unavailable | Native host support, connection, heartbeat and MAVLink 2 compatibility. |
| Green indicator but no RC change | Accepted GCS system IDs, override settings and received RC telemetry. |
| Sending stops when switching windows | Desktop focus-loss preference and current link state. |
| Wrong channel moves | Check the complete channel map, including swapped assignments. |
| Equipment does not return to neutral after Stop | Confirm actual RC input, downstream routes and the physical response; do not infer safety from the local status. |

{% capture checks %}
- Stop transmission and verify release on the controller.
- Check that the physical receiver has resumed the expected control.
- Verify downstream commands and safe equipment state.
{% endcapture %}
{% include checklist.html title="Before finishing the test" body=checks %}

[Connect and check a physical receiver]({{ '/manual/radio/' | relative_url }})
