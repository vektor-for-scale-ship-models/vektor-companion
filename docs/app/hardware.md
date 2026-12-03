---
title: Hardware
description: Understand the controller overview and choose the diagnostic workspace for each job.
permalink: /app/hardware/
---

Hardware is the main workspace for inspecting the controller and the information it sends. It includes both read-only instruments and configuration tools. The distinction matters: examining a GPS position does not change settings, but applying a serial role or editing a PWM limit does.

## Overview

Start here when investigating a new problem. The overview brings together device identity, reported health, operating state and communication statistics. Expand **Device details** for the raw identity and capability fields when recording a firmware or hardware problem.

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-reported-sensors.png' | relative_url }}"><img src="{{ '/assets/images/compass-reported-sensors.png' | relative_url }}" alt="Hardware Overview with firmware identity, MAVLink rates, and health flags for each sensor" width="1480" height="870" loading="lazy"></a>
  <figcaption>Hardware → Overview shows firmware, link activity and subsystem health. In this bench session, the magnetometer and AHRS both reported unhealthy.</figcaption>
</figure>

The sensor table reports **Present**, **Enabled** and **Healthy** from SYS_STATUS. A sensor can be present without being enabled or healthy. These are reported flags, not independent electrical measurements made by the app. Overall health is an overview, not a certification of navigation readiness or safe operation.

The System and link sections show system state, load, battery information, communication summaries, received and transmitted packets per second, throughput, packet totals, CRC errors and estimated sequence-gap loss. Compare these with the measured message rates for ATT, IMU, RC, PWM, GPS and EKF. A missing rate is a reason to check message delivery, not proof that the underlying hardware is absent.

{% capture callout %}
MAVLink sequence gaps are useful evidence on a simple point-to-point connection. Routers, multiple sources or links, reordered packets and component restarts can distort the estimate. Do not interpret it as a precise radio packet-loss measurement.
{% endcapture %}
{% include admonition.html type="note" title="Sequence-gap loss is an estimate" body=callout %}

## Find the right tab

The tabs appear in a selector on narrower screens. Availability can depend on platform, controller capabilities and session state.

| Tab | What to inspect |
| --- | --- |
| Overview | Controller identity, reported sensor health and link activity. |
| Bus Devices | Hardware identities derived from controller-reported device information. |
| IMU / Attitude | Raw sensors, orientation and trends. |
| Calibration | [Compass and six-position accelerometer calibration]({{ '/app/hardware-calibration/' | relative_url }}). |
| EKF Status | Validity flags and estimator metrics. |
| Serial Ports | Discovered UART roles and baud configuration. |
| RC Input | Receiver protocol and individual incoming channel values. |
| PWM Output | Output pulses, physical output indication and calibration. |
| GPS | Receiver fix and fused vessel position. |
| Status Text | Recent controller messages with severity and receipt time. |
| Storage | Browse and transfer supported controller files. |
| MAVLink | Inspect incoming message streams and fields. |
| CAN Bus | Monitor CAN traffic and inspect DroneCAN nodes. |
| Energy | Board-defined voltage measurement points. |
| RPM | Shaft speed and sampled magnet detection. |
| Telemetry | Named-value stream rates and receiver telemetry mapping. |
| Firmware | Flash supported STM32 controllers over USB DFU on Windows. |

## Bus Devices and Status Text

Bus Devices lists reported device, model, bus, address, device type and source. This inventory is not the same as the live CAN Bus Explorer. A row is evidence of reported device identity, not proof of current data flow. Check the specific sensor page or CAN activity for live evidence.

Status Text retains up to 100 received nonempty STATUSTEXT messages, newest first. It records local reception time and severity. Copy or record the relevant messages before reconnecting. This list is a short session history, not a permanent event log. Absence of a message does not establish that no fault occurred.

## Storage and maintenance

The Storage tab provides a file browser with Root, Logs and Parameters locations, path navigation, refresh and supported file operations. It can open directories, download or upload files, create directories and delete selected entries when permitted. Preserve existing files before making changes. Do not delete unknown controller files or upload a configuration to an arbitrary path. Storage access and firmware update compatibility depend on the controller and platform; see [Storage]({{ '/app/hardware-storage/' | relative_url }}) and [Firmware]({{ '/app/hardware-firmware/' | relative_url }}) for the detailed controls and safe procedures.

## Diagnostic references

- [Calibration]({{ '/app/hardware-calibration/' | relative_url }})
- [GPS]({{ '/app/hardware-gps/' | relative_url }})
- [IMU / Attitude and EKF Status]({{ '/app/hardware-imu/' | relative_url }})
- [Energy]({{ '/app/hardware-energy/' | relative_url }})
- [RPM]({{ '/app/hardware-rpm/' | relative_url }})
- [RC Input]({{ '/app/hardware-rc/' | relative_url }})
- [PWM Output]({{ '/app/hardware-pwm/' | relative_url }})
- [Serial Ports]({{ '/app/hardware-serial/' | relative_url }})
- [MAVLink]({{ '/app/hardware-mavlink/' | relative_url }})
- [CAN Bus and DroneCAN]({{ '/app/hardware-can/' | relative_url }})
- [Telemetry]({{ '/app/hardware-telemetry/' | relative_url }})
## Related chapters

- [Calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }})
- [Monitor vessel health]({{ '/manual/vessel-health/' | relative_url }})
- [Update the controller]({{ '/manual/updates/' | relative_url }})
