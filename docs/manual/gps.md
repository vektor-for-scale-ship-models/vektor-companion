---
title: Connect and check a GPS receiver
description: Wire a serial GNSS receiver and verify the GPS fix and navigation estimate in Vektor.
permalink: /manual/gps/
---

Vektor uses **GPS** for the receiver and its on-screen readings. Many receivers also use Galileo, BeiDou, or GLONASS. The broader term is **GNSS**. A receiver reports where the ship is. The controller combines that with other sensors to estimate the ship’s motion and heading.

## Choose a receiver

| Receiver example | What to expect |
| --- | --- |
| **u-blox M8N** | An older standard-precision receiver. If you already have a compatible serial unit, use the GPS screen to check the fix and position stability before deciding whether to upgrade. [u-blox NEO-M8](https://www.u-blox.com/en/product/neo-m8-series) |
| **u-blox M10**, such as MAX-M10S | A newer standard-precision option with multi-constellation reception. It’s a practical starting point for ordinary position reporting. [u-blox MAX-M10](https://www.u-blox.com/en/product/max-m10-series) |
| **u-blox F9**, such as ZED-F9P | Choose an RTK-capable model when you plan to use a correction source. For an F9P, RTK requires a suitable antenna, open sky, and compatible correction data from a base station or service. Mounting an F9P by itself does not give an RTK fix. [u-blox ZED-F9P integration manual](https://content.u-blox.com/sites/default/files/documents/ZED-F9P_IntegrationManual_UBX-18010802.pdf) |

Check the exact module and carrier board. The wiring below is for **UART GPS**. A DroneCAN module uses the controller board’s CAN interface and its own setup. GPS course over ground tells you the direction the ship is moving. A stationary ship gets its heading from its configured heading source, typically the calibrated compass in this setup. A dual-antenna GPS heading system is a separate installation. [ArduPilot GPS setup](https://docs.ardupilot.org/rover/docs/common-positioning-landing-page.html) · [GPS for yaw](https://ardupilot.org/rover/docs/common-gps-for-yaw.html)

## What sets DP precision {#dp-precision}

{% capture context %}

**Dynamic Positioning depends on both a usable position estimate and a valid heading estimate.** In a compass-based installation, accurate compass heading is essential. GPS tells the controller how far and in which direction the ship has drifted. Heading tells it how to aim thrust relative to the hull. Position noise can make DP chase a moving estimate, and a heading error can send the correction in the wrong direction. [Compass calibration]({{ '/manual/compass-calibration/' | relative_url }})

**Expect metre-scale accuracy from common quadcopter GPS modules.** Around **1–2 m** of horizontal position accuracy is possible in good conditions with standard-precision receivers such as the M10. For comparison, u-blox lists **1.5 m CEP** for the MAX-M10S and **2.5 m CEP** for the older NEO-M8 series under its test conditions. CEP is a radius that contains about half of the position fixes. Actual errors can be larger, and the receiver’s accuracy figure does not specify how tightly the ship will hold position. [MAX-M10S data sheet](https://content.u-blox.com/sites/default/files/MAX-M10S_DataSheet_UBX-20035208.pdf#page=5) · [NEO-M8 product summary](https://content.u-blox.com/sites/default/files/products/documents/NEO-M8_ProductSummary_UBX-16000345.pdf#page=2)

The **u-blox ZED-F9P** is a common higher-precision choice for **position**. Pair it with a dedicated GNSS antenna matched to its frequency bands, a clear view of the sky, and compatible RTK corrections. The **PNI RM3100** is a common higher-precision external compass choice for **heading**. Mount it away from magnetic interference and calibrate it in the ship. Check the carrier’s interface and compatibility with your controller board and firmware before connecting either module. [ArduPilot GPS and compass examples](https://docs.ardupilot.org/rover/docs/common-positioning-landing-page.html) · [ZED-F9P integration manual](https://content.u-blox.com/sites/default/files/documents/ZED-F9P_IntegrationManual_UBX-18010802.pdf) · [PNI RM3100](https://www.pnisensor.com/rm3100/)

{% endcapture %}
{% include admonition.html type="info" title="Position and heading quality" body=context %}

## Wire and configure the GPS

1. Switch off power. Use the pinouts for your controller board and GPS carrier. Check the carrier’s supply and signal levels. Mount the antenna with a clear view of the sky, away from motor wiring and other sources of interference.
2. Connect **GPS TX → controller RX** and **GPS RX → controller TX** on the same UART, plus power and common ground. The controller uses the return wire to configure the GPS at startup. A combined GPS and compass module may have separate **SDA/SCL** wires for the compass. Follow the module pinout for those wires and [calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }}) once it’s mounted.
3. In **Hardware → Serial Ports**, set the port you wired to **GPS** (`SERIALx_PROTOCOL = 5`).
4. For a standard u-blox UART setup, check **Parameters** for `GPS1_TYPE = 1` (**Auto**) and `GPS_AUTO_CONFIG = 1`. Apply port or GPS type changes and reboot. The driver probes and configures the serial rate, so leave the default baud setting in place for the first check. For a receiver that outputs only NMEA, select `GPS1_TYPE = 5` (**NMEA**). [ArduPilot GPS type and auto-configuration](https://docs.ardupilot.org/rover/docs/common-positioning-landing-page.html)

## Check GPS in Vektor {#check-gps-in-vektor}

<figure class="manual-figure">
  <a href="{{ '/assets/images/hardware-gps.png' | relative_url }}"><img src="{{ '/assets/images/hardware-gps.png' | relative_url }}" alt="GPS tab with No GPS and zero satellites above separate fused-position and accuracy panels" width="1480" height="870" loading="lazy"></a>
  <figcaption>The bench controller reported No GPS and zero satellites. The fused-position panel and accuracy fields appear separately below the receiver readings.</figcaption>
</figure>

1. Put the ship outside with a clear view of the sky. Open **Hardware → GPS** and check **Fix** and **Satellites** under **GPS telemetry**. Give a cold start time to acquire satellites. A **3D fix** with plausible coordinates is the starting check for a standard receiver. A working RTK setup can report **RTK float** while resolving corrections and **RTK fixed** once it has resolved them.
2. Check the position and reported horizontal accuracy with the ship still. Then move the ship a short distance and check that the position updates in the right direction.
3. Check **Fused vessel position**, then **Hardware → EKF Status** and **DP** for navigation readiness. The GPS fix describes the receiver. DP uses the controller’s position estimate and also needs a valid heading before you can rely on the controls.

| What you see | Where to check |
| --- | --- |
| **No GPS**, or **Status Text** reports **no RX** | Check receiver power, ground, crossed TX/RX, the controller board’s UART mapping, and the **GPS** role after reboot. |
| **No fix** with a receiver detected | Move to open sky, allow time after power-up, and check the antenna and its connection. |
| **NMEA** traffic with no u-blox receiver detected | Check the controller TX wire to the GPS RX pin and the receiver’s output settings. Select **NMEA** explicitly for a true NMEA-only receiver. |
| **3D fix** with an empty fused position or DP waiting | Check **EKF Status**, live heading, and navigation readiness after startup. |
| **RTK float** persists | Check that matching corrections reach the F9P and that the antenna has clear sky. [u-blox ZED-F9P integration manual](https://content.u-blox.com/sites/default/files/documents/ZED-F9P_IntegrationManual_UBX-18010802.pdf) |

{% capture checks %}
- The receiver has a suitable fix and reports plausible coordinates.
- Stationary position variation and accuracy have been observed.
- Fused position and EKF validity have been checked separately.
- The heading estimate follows the hull orientation.
- Navigation authority has not been inferred from the GPS fix alone.
{% endcapture %}
{% include checklist.html title="GPS installation verification" body=checks %}

## Continue with navigation

After verifying the sensor installation, read [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }}) and [Commission navigation assistance]({{ '/manual/navigation-commissioning/' | relative_url }}).
