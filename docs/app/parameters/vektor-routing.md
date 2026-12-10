---
title: Vektor parameters — Routing and functions
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/vektor-routing/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

Catalog values are not live controller values or recommended tuning settings. **Not supplied** means that the catalog has no default for that field. Reserved and deprecated entries are identified; do not tune them as working features. Availability and valid combinations depend on the installed firmware.

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Route slots

Each slot connects one source to one destination. Use Routing to validate and apply the complete table; a destination can have only one producer. [Routing]({{ '/app/routing/' | relative_url }}) explains the endpoint codes.

64 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `RT[1–32]_DST` | Destination endpoint for this route slot. 0 disables; 1..32 PWM outputs; 101/102 VSP1 axes, 103 VSP1 RPM_IN; 111/112 VSP2 axes, 113 VSP2 RPM_IN; 121 bow and 131 stern thruster; 141/142 AZI1 X/Y; 151/152 AZI2 X/Y; 201..210 function inputs; 401..416 lane triggers; 417 shared trigger. Available lanes depend on build. One producer per destination. | Default: 0 |
| `RT[1–32]_SRC` | Source endpoint for this route slot. 0 disables; 1..18 RC inputs; 101/102 VSP1 rods, 103 VSP1 RPM_OUT; 111/112 VSP2 rods, 113 VSP2 RPM_OUT; 121 bow and 131 stern thruster; 141/142 AZI1 steering/motor; 151/152 AZI2 steering/motor; 301..316 sequencer lanes (available lane count depends on build). Pair with this slot's DST. | Default: 0 |

## Physical PWM outputs

Calibration maps logical pulses to physical pulses. The slot number is a logical output, not proof of a physical connector. See [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}).

96 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `PWM[1–32]_INV` | Reverse the mapping between the routed value and PWM output. | Default: 0; Values: 0:Normal,1:Inverted |
| `PWM[1–32]_MAX` | Pulse width produced for a routed value of 2000 us. | Default: 2000; Unit: us; Range: 500 2500 |
| `PWM[1–32]_MIN` | Pulse width produced for a routed value of 1000 us. | Default: 1000; Unit: us; Range: 500 2500 |

## Triggered functions

A function slot evaluates an assigned routed input. Some actions in the catalog are not offered by the current Functions editor. Use [Functions]({{ '/app/functions/' | relative_url }}) for the supported workflow, including the three-position NavMode selector.

51 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `VFN[1–10]_ENABLE` | Enables evaluation of this slot. A disabled assigned slot contributes no request; selecting TYPE=0 removes its assignment. Toggle state is not saved. | Default: 0; Values: 0:Disabled,1:Enabled |
| `VFN[1–10]_HIGH` | Normal actions: inclusive upper activation bound. NavMode three-position switch: Heading below HIGH-50us, no change from HIGH-50 through HIGH+49, DP from HIGH+50. Example HIGH=1700 for 1000/1500/2000us switch. | Default: 2000; Unit: us; Range: 800 2200 |
| `VFN[1–10]_LOW` | Normal actions: inclusive lower activation bound. NavMode three-position switch: Free below LOW-50us, no change from LOW-50 through LOW+49, Heading from LOW+50. Example LOW=1300 for 1000/1500/2000us switch. | Default: 1700; Unit: us; Range: 800 2200 |
| `VFN[1–10]_MODE` | Standard actions 0=Level (inclusive interval), 1=Toggle. Start Sequence type 8 requires mode 0 and fires once on entry into LOW..HIGH. NavMode type 7 requires 0=Level and a THREE-position switch, not a two-position switch. LOW/HIGH define transition centers; in +/-50us gaps no mode change. RC loss and errors select Free. | Default: 0; Values: 0:Level,1:Toggle on entry |
| `VFN[1–10]_TYPE` | Built-in action. 7=NavMode REQUIRES a three-position RC switch: low Free, middle Heading, high DP. One level-only slot and routed input; +/-50us around LOW/HIGH holds the previous mode (no new action). Old 5/6 actions are retired and fail off. Input via RTn_DST=201..210. | Default: 0; Values: 0:Unused,1:VRS,2:Auto heading enable,3:Bow thruster enable,4:Stern thruster enable,7:NavMode switch,8:Start Sequence |
| `VFN_TEL_HZ` | Rate for VFN slot input/status/error and effective master-gated action enables. Independent of control and existing controller telemetry. Zero disables the stream. No stream is sent until a function is configured. | Default: 1; Unit: Hz; Range: 0 10 |

