---
title: Vektor parameters — Telemetry and system
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/vektor-system/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

Catalog values are not live controller values or recommended tuning settings. **Not supplied** means that the catalog has no default for that field. Reserved and deprecated entries are identified; do not tune them as working features. Availability and valid combinations depend on the installed firmware.

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Receiver telemetry destinations

The slot number selects an i-BUS or HoTT destination; the value selects a source ID. Defaults differ between destinations. The application adds a 0–32767 advisory ID range from its telemetry catalog. This does not mean every integer is a defined source. See [Telemetry]({{ '/app/hardware-telemetry/' | relative_url }}).

65 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `VTEL_SLT[1–65]` | Stable receiver telemetry source ID for this field. Zero disables the field. i-BUS addresses must be contiguous from 1; HoTT fields require a compatible source shape. | Defaults by destination below; app advisory range 0–32767. |

### Destination labels

The dedicated receiver telemetry catalog supplies the field identifiers and default source IDs used by the app.

| Slot | Destination field | Default source ID |
| --- | --- | ---: |
| `VTEL_SLT1` | IBUS_01 | 18 |
| `VTEL_SLT2` | IBUS_02 | 100 |
| `VTEL_SLT3` | IBUS_03 | 1 |
| `VTEL_SLT4` | IBUS_04 | 10 |
| `VTEL_SLT5` | IBUS_05 | 11 |
| `VTEL_SLT6` | IBUS_06 | 12 |
| `VTEL_SLT7` | IBUS_07 | 9 |
| `VTEL_SLT8` | IBUS_08 | 3 |
| `VTEL_SLT9` | IBUS_09 | 8 |
| `VTEL_SLT10` | IBUS_10 | 6 |
| `VTEL_SLT11` | IBUS_11 | 7 |
| `VTEL_SLT12` | IBUS_12 | 90 |
| `VTEL_SLT13` | IBUS_13 | 91 |
| `VTEL_SLT14` | IBUS_14 | 2 |
| `VTEL_SLT15` | IBUS_15 | 101 |
| `VTEL_SLT16` | EAM_CELL1_LOW | 0 |
| `VTEL_SLT17` | EAM_CELL2_LOW | 0 |
| `VTEL_SLT18` | EAM_CELL3_LOW | 0 |
| `VTEL_SLT19` | EAM_CELL4_LOW | 0 |
| `VTEL_SLT20` | EAM_CELL5_LOW | 0 |
| `VTEL_SLT21` | EAM_CELL6_LOW | 0 |
| `VTEL_SLT22` | EAM_CELL7_LOW | 0 |
| `VTEL_SLT23` | EAM_CELL1_HIGH | 0 |
| `VTEL_SLT24` | EAM_CELL2_HIGH | 0 |
| `VTEL_SLT25` | EAM_CELL3_HIGH | 0 |
| `VTEL_SLT26` | EAM_CELL4_HIGH | 0 |
| `VTEL_SLT27` | EAM_CELL5_HIGH | 0 |
| `VTEL_SLT28` | EAM_CELL6_HIGH | 0 |
| `VTEL_SLT29` | EAM_CELL7_HIGH | 0 |
| `VTEL_SLT30` | EAM_BATT1 | 100 |
| `VTEL_SLT31` | EAM_BATT2 | 101 |
| `VTEL_SLT32` | EAM_TEMP1 | 0 |
| `VTEL_SLT33` | EAM_TEMP2 | 0 |
| `VTEL_SLT34` | EAM_ALT | 8 |
| `VTEL_SLT35` | EAM_CURRENT | 0 |
| `VTEL_SLT36` | EAM_VOLT | 100 |
| `VTEL_SLT37` | EAM_CAPACITY | 0 |
| `VTEL_SLT38` | EAM_CLIMB | 9 |
| `VTEL_SLT39` | EAM_CLIMB3 | 0 |
| `VTEL_SLT40` | EAM_RPM | 90 |
| `VTEL_SLT41` | EAM_MIN | 0 |
| `VTEL_SLT42` | EAM_SEC | 0 |
| `VTEL_SLT43` | EAM_SPEED | 2 |
| `VTEL_SLT44` | GPS_DIR | 3 |
| `VTEL_SLT45` | GPS_SPEED | 2 |
| `VTEL_SLT46` | GPS_LAT | 6 |
| `VTEL_SLT47` | GPS_LON | 7 |
| `VTEL_SLT48` | GPS_DISTANCE | 0 |
| `VTEL_SLT49` | GPS_ALT | 8 |
| `VTEL_SLT50` | GPS_CLIMB | 9 |
| `VTEL_SLT51` | GPS_CLIMB3 | 0 |
| `VTEL_SLT52` | GPS_SATS | 4 |
| `VTEL_SLT53` | GPS_FIX | 5 |
| `VTEL_SLT54` | GPS_HOME_DIR | 0 |
| `VTEL_SLT55` | GPS_VN | 13 |
| `VTEL_SLT56` | GPS_SACC | 15 |
| `VTEL_SLT57` | GPS_VE | 14 |
| `VTEL_SLT58` | GPS_HACC | 16 |
| `VTEL_SLT59` | VARIO_ALT | 8 |
| `VTEL_SLT60` | VARIO_MAX | 0 |
| `VTEL_SLT61` | VARIO_MIN | 0 |
| `VTEL_SLT62` | VARIO_CLIMB | 9 |
| `VTEL_SLT63` | VARIO_CLIMB3 | 0 |
| `VTEL_SLT64` | VARIO_CLIMB10 | 0 |
| `VTEL_SLT65` | VARIO_YAW | 12 |

## Measurements and logging

These settings control Vektor-specific reporting, log records and configuration format. `LOG_BITMASK` is classified here by its Vektor-specific description, despite its familiar ArduPilot name. Do not edit the format marker as a normal setting.

4 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `FORMAT_VERSION` | **System.** Internal marker for the stored parameter format. Reserved for configuration compatibility. | Default: 0 |
| `LOG_BITMASK` | Selects Vektor records in standard binary logs. Use LOG_DISARMED=0 to stop recording and close the current file before formatting the card. Native library metadata and events are controlled by the standard logger. | Default: 63 |
| `MP_TEL_HZ` | Rate per ADC measurement point in NAMED_VALUE_FLOAT messages, in volts. Zero disables measurement telemetry. Requires board-defined measurement points. Values above 50 are limited to 50 Hz. | Default: 0; Unit: Hz; Range: 0 50 |
| `VLOG_HZ` | Rate for Vektor sensor, command and controller records. Independent of MAVLink telemetry rates. Zero stops Vektor samples; LOG_DISARMED controls the recording session. | Default: 10 |

