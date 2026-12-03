---
title: Hardware — RC Input
description: Inspect reported receiver channels and identify transmitter controls.
permalink: /app/hardware-rc/
---

Open **RC Input** to check transmitter commands. `RC_CHANNELS` reports the received channel count and RSSI (received signal strength indication). If the controller sends `RC_PROTO`, the app also shows the receiver protocol. Move a stick and check for fresh channel values when protocol or RSSI is unknown.

## Channel table

The table displays channel number, label or alias, received value, a pulse bar and state. The bar spans the conventional 1000–2000 µs range. The numerical value is more useful than the bar when checking unusual endpoints or thresholds. A channel beyond the reported count or with the invalid value 65535 is treated as unavailable by the receive handler.

Channel aliases help identify functions such as Port throttle or Crane switch. They are labels, not route assignments. Editing the label does not change the receiver channel or configure the transmitter. Use the Routing workspace to establish the actual signal connection.

Check the receiver documentation for the units of any raw RSSI value. To verify channel assignments, move one control at a time and watch which channel responds.

<figure class="manual-figure">
  <a href="{{ '/assets/images/virtual-rc-entry.png' | relative_url }}"><img src="{{ '/assets/images/virtual-rc-entry.png' | relative_url }}" alt="RC Input tab showing the Virtual RC and RC monitor buttons above the channel table" width="1480" height="870" loading="lazy"></a>
  <figcaption>Hardware → RC Input shows the Virtual RC button above the channel list. This bench controller reported no active receiver.</figcaption>
</figure>

## Identify a control

1. Make the model safe against unintended movement.
2. Open RC Input and ensure that new RC_CHANNELS packets are arriving.
3. Move one transmitter control at a time. Observe which channel changes.
4. Record the neutral and endpoint values. For a switch, record the value at each position.
5. Assign an alias if helpful and compare the channel with the confirmed route in Routing.

Vektor's Router consumes raw receiver pulse values. Inherited `RC1_MIN`, `RC1_MAX` and other channel calibration fields do not automatically rescale those raw values. Use the actual observed pulse when choosing a function threshold or assessing a component deadband.

## Monitor and Virtual RC

Supported platforms offer an RC monitor and Virtual RC controls. The monitor is another presentation of channel data; Virtual RC is a command source used for supported tests, not simply a passive display. Read its dedicated chapter before using it with connected equipment. Verify the physical transmitter separately when commissioning the real receiver.

{% capture callout %}
The general RC table is updated on received messages. Check RC message rate and last arrival in the MAVLink inspector if values appear frozen. Do not infer failsafe behaviour from an old channel value or from the app link alone.
{% endcapture %}
{% include admonition.html type="caution" title="Last reported is not necessarily current" body=callout %}

## Receiver-loss checks

The default firmware response to detected receiver loss is to disable all PWM outputs. A receiver that continues reporting apparently valid preset or held channel values may prevent the controller from recognising loss of the radio link. A frozen RC table is also not a reliable indication of the firmware's current input validity.

Use the [receiver-loss workbench procedure]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour) to verify detection, output signal removal and recovery. Keep the physical equipment isolated during this check.

## Trace a missing command

If no channels are reported, check receiver power, wiring, protocol, transmitter binding and the UART's RC Input role. If channels arrive but the expected stick is absent, verify transmitter mixing and mapping. If the correct RC value changes but equipment does not respond, inspect the applied Router route, component readiness and PWM output rather than changing the receiver protocol at random.

## Related chapters

- [Find your sticks and switches]({{ '/manual/radio/' | relative_url }})
- [Virtual RC controller]({{ '/manual/virtual-rc/' | relative_url }})
- [Understanding control signals]({{ '/manual/control-signals/' | relative_url }})
- [PWM Output]({{ '/app/hardware-pwm/' | relative_url }})
