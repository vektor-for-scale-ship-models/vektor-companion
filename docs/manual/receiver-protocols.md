---
title: Compare receiver protocols
description: Compare serial RC channel protocols, wiring, and telemetry support.
permalink: /manual/receiver-protocols/
---

## What goes down the wire

| Receiver output | How it represents the controls | Where it fits |
| --- | --- | --- |
| **Individual servo PWM** | Each signal pin carries repeated pulses for one channel. The pulse width represents the commanded position. | Connects directly to a servo or compatible speed controller. Each additional channel needs its own signal line. |
| **PPM sum / SUMO** | One signal line sends a timed sequence of pulses representing several channels. | Requires a PPM-capable input. It sits outside Vektor’s documented serial UART setup. |
| **Serial RC** | A digital frame carries several numbered channel values on a data connection. Some formats also include link status or support return data. | Feeds Vektor’s **RC Input** decoder. Vektor can use the decoded channels for routing, drive control, and switched functions. |

For example, the receiver can send throttle, steering, bow thruster, and a sound trigger together in its serial frames. Vektor sees them as channel numbers and applies your routing. The controller can still generate individual PWM pulses on its **output** pins for the connected servos and speed controllers. In the **RC Input** monitor, a reading such as **1500 µs** is the decoded channel’s pulse-width equivalent, even when it arrived in a digital frame. [ArduPilot receiver connections](https://ardupilot.org/plane/docs/common-rc-systems.html#connecting-the-receiver) · [ArduPilot channel value reference](https://docs.ardupilot.org/dev/docs/mavlink-rcinput.html)

If you already own a receiver with individual PWM sockets, check for a switchable serial mode first. Some ExpressLRS receivers can assign serial TX and RX to pins that normally serve as PWM outputs. The receiver’s configuration determines which pins are available and which servo outputs that assignment uses. [ExpressLRS receiver serial protocols](https://www.expresslrs.org/software/serial-protocols/)

## Configure a serial RC port

**Every supported serial RC channel protocol in the table uses the same Vektor port role, RC Input (`SERIALx_PROTOCOL = 23`).** Select the output protocol on the receiver where it offers a choice. Once the hardware is wired correctly, the controller detects the serial format and wire speed. On **H7 controller boards**, use an available hardware UART. On **F405 controller boards**, use the dedicated **RC Input** pins. Match your controller board’s pinout and use both RX and TX where the protocol requires them.

Check three things before connecting a receiver. The **supply voltage** powers the device. **Signal levels and inversion** determine what the input can read. The **direction of the data** determines whether you need receiver TX alone, a separate RX and TX pair, or a single line shared in both directions. A port labeled SBUS may contain inversion circuitry, so check the controller board’s pinout before using it for non-inverted CRSF. [ArduPilot serial RC connections](https://ardupilot.org/plane/docs/common-rc-systems.html#rc-input-to-serial-port) · [ExpressLRS receiver wiring](https://www.expresslrs.org/quick-start/receivers/wiring-up/)

{% capture context %}
The upstream decoder list is a starting point, not a guarantee of Vektor firmware support. Confirm the installed build, the board’s receiver-capable pins and the actual decoded values. Do not select an arbitrary baud or inversion setting merely because a channel is missing. See [Serial Ports]({{ '/app/hardware-serial/' | relative_url }}).
{% endcapture %}
{% include admonition.html type="compatibility" title="A protocol name is not a board pinout" body=context %}

## Protocol comparison

The table covers upstream ArduPilot serial decoder families. Decoder availability and wiring depend on the firmware build and controller board. Check the detected protocol and moving channels for your combination. [ArduPilot receiver protocol reference](https://ardupilot.org/blimp/docs/common-rc-systems.html)

| Receiver output | What it can carry | Wiring or limitation |
| --- | --- | --- |
| **CRSF** | Channel data and a return path for telemetry. Used by many ExpressLRS UART receivers and Crossfire equipment. | Normally uses RX and TX with a common ground. Verify which telemetry the controller actually provides. |
| **SBUS / Fast SBUS** | Multiple control channels. | SBUS commonly uses inverted signaling. Check the receiver mode and the controller board’s inversion support. Return telemetry uses a separate path. |
| **SUMD** | Graupner digital channel data. | Use the configured SUMD output. HoTT telemetry uses its own connection. |
| **i-BUS channel output** | FlySky digital channel data. | Use i-BUS OUT or SERVO in the correct mode. i-BUS SENS is for the separate telemetry bus. |
| **F.Port** | RC channels and telemetry on a shared serial connection. | Check half-duplex wiring and inversion for your controller board and receiver. Vektor’s telemetry pages cover HoTT and i-BUS. |
| **DSM / DSM2 / DSMX satellite serial** | Channels from a compatible satellite receiver. | Check the specific serial output and receiver supply voltage. |
| **SRXL / SRXL2** | Channel data. SRXL2 also provides a bidirectional link. | Match the exact family and wiring. Multiplex SRXL and Spektrum SRXL2 have different requirements. |
| **IRC Ghost** | Serial control channels from compatible Ghost hardware. | ArduPilot documents a half-duplex connection on the UART TX pin. Check decoder availability and electrical requirements for the exact build. |

## CRSF and ExpressLRS

**ExpressLRS** is the over-the-air radio system in this setup. **CRSF** is the wired protocol between the receiver and controller. For standard non-inverted CRSF, connect receiver **TX → controller RX**, receiver **RX → controller TX**, and common ground. Use a suitable receiver supply and the controller board’s receiver-capable pins. Check **Hardware → RC Input** for **CRSF** and confirm the channels move. Receiver link statistics and Vektor boat readings are different data. A working CRSF control link alone does not establish which boat readings will appear on the radio. [ExpressLRS receiver wiring](https://www.expresslrs.org/3.0/quick-start/receivers/wiring-up/)

<figure class="manual-figure">
  <img src="{{ '/assets/images/rc/expresslrs-receiver-wiring.png' | relative_url }}" alt="Receiver TX wired to controller RX, receiver RX wired to controller TX, with separate power and ground wires" width="750" height="280" loading="lazy">
  <figcaption>Example CRSF wiring from the ExpressLRS documentation. Use your controller board’s diagram to identify the pads and verify the receiver’s supply voltage. <a href="https://www.expresslrs.org/quick-start/receivers/wiring-up/#connecting-a-receiver">Source</a> · <a href="{{ '/assets/images/rc/expresslrs-license.txt' | relative_url }}">GPL 3.0</a></figcaption>
</figure>

For native **ExpressLRS MAVLink**, set the port to **MAVLink 2** (`SERIALx_PROTOCOL = 2`) and match the receiver’s baud rate. **460800 baud** corresponds to `SERIALx_BAUD = 460`. Verify in **Hardware → RC Input** that moving a stick updates its channel. For a receiver using CRSF, select **RC Input** (`23`). [ExpressLRS MAVLink](https://www.expresslrs.org/software/mavlink/)

[Connect the receiver and check its channels]({{ '/manual/radio/' | relative_url }})

## Keep control and telemetry separate

If the radio link works but no battery or RPM readings appear on the transmitter, first establish whether the installation uses a supported return telemetry path. HoTT and i-BUS sensor mappings are configured separately from the receiver input. A working RC connection does not automatically configure those mappings. See [Send telemetry to your radio]({{ '/manual/receiver-telemetry/' | relative_url }}).
