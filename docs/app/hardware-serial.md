---
title: Hardware — Serial Ports
description: Assign discovered UART roles and baud rates without confusing logical port numbers with connectors.
permalink: /app/hardware-serial/
---

A serial port is a communication interface. Its role determines what the controller expects to receive or send, while its baud rate determines the signalling speed. A GPS receiver, an RC receiver and a MAVLink radio may all use serial wiring, but they are not interchangeable protocols.

## Discover the ports

The Serial Ports page discovers available interfaces from the connected controller's parameters. Select an interface to see its `SERIALx_PROTOCOL` and `SERIALx_BAUD` fields, confirmed function and baud, draft settings and synchronization state. SERIAL numbering follows the firmware rather than necessarily matching a physical connector label. Consult the board's wiring documentation.

| Function | Protocol value | Purpose |
| --- | --- | --- |
| Disabled | -1 | Do not assign a serial protocol. |
| MAVLink 2 | 2 | Bidirectional communication with Vektor or a suitable telemetry link. |
| GPS | 5 | Compatible serial GPS receiver. |
| RC Input | 23 | Supported serial receiver channel input. |
| Graupner HoTT | 27 | Receiver-polled HoTT telemetry. |
| FlySky i-BUS | 49 | Receiver-polled i-BUS telemetry. |
| Other / Advanced… | Numeric code | Other firmware-defined protocols. Verify support before using. |

The selectable baud values include common speeds from 9600 to 2 Mbit/s, plus a custom parameter value. The encoded ArduPilot baud parameter is not necessarily the literal baud rate. For example, the preset for 115200 baud uses parameter value 115, and 19200 uses 19. Select the displayed speed unless a documented custom value is required. A supported dropdown option is not a guarantee that every board or peripheral can communicate at that speed.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-serial-ports.png' | relative_url }}"><img src="{{ '/assets/images/live-serial-ports.png' | relative_url }}" alt="Serial Ports tab with configured MAVLink and GPS interfaces and an RC input waiting for a receiver" width="1480" height="870" loading="lazy"></a>
  <figcaption>Select an interface to inspect its function and baud rate. The roles shown are from the connected controller.</figcaption>
</figure>

## Change a role

1. Save a configuration backup and identify the physical UART and connected device.
2. Establish an alternative working connection to Vektor before changing the port you currently use. Make propulsion safe.
3. Select the intended port, choose the function and matching speed if required, and review the draft against the confirmed values.
4. Check any validation messages or warnings. Select **Apply** to request the verified parameter writes. Revert discards pending edits to that port.
5. Reboot the controller after the changes have been confirmed. Reconnect and verify that the device and the new role work.

{% capture callout %}
Changing the role or baud of the active communication port can make it impossible to reconnect after reboot. Keep a known working recovery connection. A saved value is not proof that the new configuration is active until after the required reboot.
{% endcapture %}
{% include admonition.html type="caution" title="Do not disconnect your only configuration path" body=callout %}

## Signal wiring and protocol compatibility

Serial wires have electrical requirements as well as a protocol. Verify signal voltage, ground, TX/RX direction, inversion and whether a bus is half-duplex. The inherited `SERIAL1_OPTIONS` description, for example, describes inversion, half-duplex and pin swapping options. These are board-dependent controls and should not be changed merely because a device fails to respond. Some receiver buses need specific electrical connections or converters. A serial port is not a power output simply because its connector also carries a supply pin.

For receiver telemetry, the supported i-BUS and HoTT roles use receiver-polled buses connected according to their respective wiring requirements. Keep their configuration separate from the RC Input connection. Use a single configured UART per receiver telemetry protocol. Follow the receiver telemetry chapter for the required speeds and source mapping.

## Troubleshooting

If a device is absent after reboot, first verify power and common ground, the correct physical UART, the firmware's confirmed role and the expected baud. Then inspect the relevant Hardware page for live reports. Avoid repeated random changes to protocol and baud; record one change at a time so that you can return to the last known working configuration.

## Related chapters

- [Connect to your boat]({{ '/getting-started/' | relative_url }})
- [Compare receiver protocols]({{ '/manual/receiver-protocols/' | relative_url }})
- [Hardware — Telemetry]({{ '/app/hardware-telemetry/' | relative_url }})
