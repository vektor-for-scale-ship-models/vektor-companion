---
title: Send telemetry to your radio
description: Map Vektor readings to FlySky i-BUS and Graupner HoTT telemetry.
permalink: /manual/receiver-telemetry/
---

Return telemetry is optional. Your transmitter can control the ship as long as Vektor receives valid RC channels. Set up return telemetry if you want readings such as battery voltage or shaft speed on the transmitter. Start with one reading you can also check in Vektor.

## View detailed telemetry directly in Vektor

For detailed telemetry and wireless configuration, we recommend **DroneBridge for ESP32** or a **matched pair of bidirectional serial telemetry radios**, such as SiK or a LoRa-based pair configured to carry MAVLink. Both connect the Vektor app directly to the controller so you can monitor live readings, inspect diagnostics, and read or change settings. [DroneBridge for ESP32](https://github.com/DroneBridge/ESP32) · [SiK telemetry radios](https://docs.ardupilot.org/rover/docs/common-sik-telemetry-radio.html) · [LoRa-based mLRS telemetry setup](https://github.com/olliw42/mLRS-docu/blob/main/docs/SETUP_SIK.md)

- **DroneBridge Wi-Fi.** Join the adapter’s Wi-Fi network and select the UDP listener on port `14550` in Vektor. [DroneBridge quickstart]({{ '/getting-started/' | relative_url }}#dronebridge)
- **Paired serial telemetry radios.** Connect the ship-side radio to a controller board UART set to **MAVLink 2** (`SERIALx_PROTOCOL = 2`), then connect the shore-side radio to your computer by USB or a compatible USB serial adapter. In Vektor, select that serial port and match the baud rate of the connected radio. Choose a pair that carries MAVLink in both directions. Start with modest telemetry rates on lower-bandwidth links. [Serial radio setup](https://docs.ardupilot.org/rover/docs/common-sik-telemetry-radio.html#connecting-the-radios)

Keep the transmitter and serial RC receiver link for manual control. The MAVLink link is for the Vektor app, and the optional receiver telemetry setup below puts selected readings on the transmitter.

## Send selected readings to the transmitter

| Receiver telemetry bus | Port role in Hardware → Serial Ports | Supported telemetry |
| --- | --- | --- |
| **FlySky i-BUS** | **FlySky i-BUS** (`49`) at 115200 baud | Virtual sensor addresses **1–15**. The receiver and transmitter determine which sensor types they can display. |
| **Graupner HoTT** | **Graupner HoTT** (`27`) at 19200 baud | **EAM**, **GPS**, and **VARIO** module emulation. **GAM** is unsupported. |

1. Check the receiver’s **sensor or telemetry** pin and electrical requirements. Connect the selected controller UART’s TX pin to that receiver bus, with common ground. The bus is bidirectional and receiver-polled. Use the receiver’s wiring diagram for its signal levels and connector.
2. Assign the telemetry role to that UART, apply, and reboot. Keep the receiver’s serial channel connection on its **RC Input** port (`23`). Use one configured UART per telemetry protocol.
3. Open **Hardware → Telemetry**. Pick a sensor slot, choose a compatible source, and select **Apply changes**. For HoTT, choose the EAM, GPS, or VARIO slot that matches the reading and unit.
4. For i-BUS, begin at address **1** and keep enabled addresses consecutive. A receiver may stop discovering sensors at the first gap. Rediscover sensors after changing the sensor type.
5. Compare the transmitter’s reading and unit with the value reported by Vektor. Check that the source is available on your firmware and changes as expected.

[FlySky receiver connections](https://www.flysky-cn.com/s/FS-iT4S-User-manual-3-11-16.pdf#page=9) · [Graupner HoTT telemetry manual](https://www.manualslib.com/manual/1602957/Graupner-Hott-Mc-16-Series-Programming-Manual.html?page=240)


## Check the value and the units

Begin with a measurement whose identity and normal range you already know. For example, compare one shaft RPM reading with **Hardware → RPM** before assigning it to the radio. A source may be present in the bundled catalog without being available on your firmware. The receiver and transmitter also need to recognize the selected sensor type.

The MAVLink reporting rates on the left side of Hardware → Telemetry and the receiver mapping on the right are independent. Changing a MAVLink rate does not automatically configure a transmitter sensor. A receiver-polled telemetry value can be available even when its app-side stream is disabled. Start the app stream separately when you need to compare the readings.

{% capture callout %}
Each receiver destination has a slot parameter. Its value selects a stable source ID, with zero meaning disabled. Check the source name, unit and destination encoding, particularly for the fixed HoTT fields. Matching a numeric shape is not the same as matching a unit.
{% endcapture %}
{% include admonition.html type="note" title="Slot number is not source ID" body=callout %}

## Related chapters

- [Hardware — Telemetry]({{ '/app/hardware-telemetry/' | relative_url }})
- [Understand telemetry]({{ '/manual/telemetry-basics/' | relative_url }})
- [Monitor vessel health]({{ '/manual/vessel-health/' | relative_url }})
