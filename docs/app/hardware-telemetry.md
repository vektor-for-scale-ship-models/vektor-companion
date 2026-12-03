---
title: Hardware — Telemetry
description: Configure MAVLink reporting rates and map supported readings to receiver telemetry fields.
permalink: /app/hardware-telemetry/
---

Hardware → Telemetry combines two independent functions. The MAVLink section controls advertised named-value reporting rates for the app. The iBus / HoTT configurator assigns controller readings to the optional receiver telemetry bus. The former does not assign radio sensors, and the latter does not start MAVLink streams.

## MAVLink stream rates

The rate editor lists discovered parameters whose names end in `_TEL_HZ`. Enter a rate in Hz and press Enter to request a verified parameter write. Start or Stop controls operate on each stream. Stop writes zero and remembers the previous confirmed rate in the view. Start uses the entered nonzero rate, or restores the remembered rate (1 Hz if none is remembered) when the field contains zero. Presets fill the editable fields, but do not apply every rate automatically; press Enter in each field to commit or Start a stopped stream. Check the feedback and actual received rate.

The following table covers the representative advertised parameters in the bundled metadata. Catalog defaults describe the source snapshot, not the live controller's saved values. The Long range and Fast update columns are the app's preset input values, not guaranteed achievable rates.

| Parameter | Default (Hz) | Catalog range (Hz) | Long range | Fast update | Purpose |
| --- | --- | --- | --- | --- | --- | --- |
| `AZI_TEL_HZ` | 5 | 0–10 | 1 | 5 | Rate for each installed azipod MAVLink named float. Zero disables diagnostics. Takes effect immediately. |
| `DP_TEL_HZ` | 0 | 0–50 | 2 | 10 | Requested MAVLink diagnostic rate. Zero stops diagnostic snapshots. Navigation supervisor status has its own transmission cadence. |
| `MP_TEL_HZ` | 0 | 0–50 | 1 | 1 | Rate per ADC measurement point in NAMED_VALUE_FLOAT messages, in volts. Zero disables measurement telemetry. Requires board-defined measurement points. Values above 50 are limited to 50 Hz. |
| `THR_TEL_HZ` | 0 | 0–50 | 3 | 25 | Rate for each thruster output named float. Zero disables it. |
| `VFN_TEL_HZ` | 1 | 0–10 | 2 | 10 | Rate for VFN slot input/status/error and effective master-gated action enables. Independent of control and existing controller telemetry. Zero disables the stream. No stream is sent until a function is configured. |
| `VRPM_TEL_HZ` | 0 | 0–50 | 3 | 25 | Rate for shaft RPM, magnet detection and VSP governor status. Zero disables transmission. |
| `VSP_TEL_HZ` | 5 | 0–50 | 3 | 25 | Rate for each VSP named-value telemetry key. Zero disables it. |

{% capture callout %}
Start with the Long range preset or individual low rates when using a low-bandwidth radio. Review each pending field before committing. Faster diagnostic streams may contain many separate values per reporting interval. Increase rates only when the additional detail is useful and the measured link remains usable.
{% endcapture %}
{% include admonition.html type="tip" title="Adjust for the link you actually use" body=callout %}

The list is based on the parameters the controller advertises. Other reporting controls, such as the sequencer diagnostic rate `SEQ_HZ_TEL` with a different naming convention, may be exposed in their own workspace or Parameters instead. `VLOG_HZ` controls Vektor log sampling independently of MAVLink reporting, according to its metadata. It is not a general stream-rate setting.

## Receiver telemetry configurator

The bundled source catalog contains 196 source definitions and 65 destination slots. Their presence in the catalog does not establish that every source is available on the installed controller or displayable by a particular transmitter. The four protocol sections represent these slots:

| Section | Destination slots | Count |
| --- | --- | ---: |
| FlySky i-BUS | 1–15 | 15 |
| HoTT EAM | 16–43 | 28 |
| HoTT GPS | 44–58 | 15 |
| HoTT VARIO | 59–65 | 7 |

EAM includes fourteen cell-voltage fields that can be shown using the cell-voltage option. These are protocol destinations, not fourteen physical cell taps on the board. GAM is not included in the supported catalog.

Select a protocol section and then a destination. Use the compatible source list, category and search filters to choose a reading, or disable the field. The `VTEL_SLT1` parameter represents slot 1; each subsequent slot has its own stable source ID. A value of zero disables the field. Do not confuse the slot number with the source ID: source 90 is the first shaft RPM reading, not destination 90. The source definitions include number or coordinate shape, unit, encoded width, scale and bias.

The app accepts catalog sources for i-BUS and filters HoTT sources by shape. Matching the shape does not guarantee matching units or sensible range. A numeric shaft speed assigned to a temperature field would be misleading. Prefer the naturally compatible field and confirm the actual displayed units. HoTT fixed fields have their own encoding, while i-BUS virtual sensors use source type information. Receiver and transmitter support varies.

## Apply and verify the mapping

1. Configure the UART role in Serial Ports and reboot as required. The **UART TX setup** section explains the selected protocol's requirements and shows port status.
2. Select the protocol and field. Choose a suitable source that you can verify independently in Vektor.
3. Review the changed assignments. **Apply changes** requests verified writes to the controller. An offline preview is not a stored configuration.
4. Use **Refresh** to inspect controller values. Revert field or Revert all discards applicable local edits. **Stage defaults** stages the catalog defaults for the selected protocol section; review before applying.
5. If a write fails or readback conflicts, do not assume automatic rollback. Refresh and compare confirmed assignments before continuing.
6. Rediscover sensors on the transmitter when necessary and check the displayed value and unit against the corresponding source.

For i-BUS, start at address 1 and keep the enabled addresses consecutive; a receiver may stop discovery at the first gap. Changing a sensor type can require rediscovery. For HoTT, choose the correct EAM, GPS or VARIO field rather than merely the first numeric destination.

## Example source assignments

| Source ID | Catalog name | Meaning |
| --- | --- | --- |
| 1 | GPS_SPEED_MS | Receiver speed in m/s. |
| 2 | GPS_SPEED_KMH | Receiver speed in km/h. |
| 12 | AHRS_HEADING | Estimated heading in degrees. |
| 90 | VRPM1_RPM | First shaft RPM. |
| 91 | VRPM2_RPM | Second shaft RPM. |
| 100–103 | MP1_VOLT–MP4_VOLT | Board measurement source IDs. |

The VTEL measurement names are not the same keys as the Energy MAVLink messages. Verify the actual board measurement-point mapping and the transmitter's unit; do not infer a physical connector or battery cell from the source number. The bundled catalog's defaults include GPS status, voltage, motion and RPM sources, but may not suit every installation.

{% capture callout %}
Check that the controller advertises the slot, verify its value by readback, and confirm the sensor reading on the receiver.
{% endcapture %}
{% include admonition.html type="compatibility" title="Catalog versus installed firmware" body=callout %}

## Related chapters

- [Send telemetry to your radio]({{ '/manual/receiver-telemetry/' | relative_url }})
- [Understand telemetry]({{ '/manual/telemetry-basics/' | relative_url }})
- [Serial Ports]({{ '/app/hardware-serial/' | relative_url }})
