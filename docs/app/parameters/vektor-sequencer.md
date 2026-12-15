---
title: Vektor parameters — Sequencer
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/vektor-sequencer/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

Catalog values are not live controller values or recommended tuning settings. **Not supplied** means that the catalog has no default for that field. Reserved and deprecated entries are identified; do not tune them as working features. Availability and valid combinations depend on the installed firmware.

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Module and lane settings

Lane indices refer to storage slots, not the visual order of named tracks. Capability fields are not editable tuning settings.

231 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `SEQ_PWM` | One-based unused physical PWM output for the timed action; 0 unselected. | Default: 0; Range: 0 32 |
| `SEQ_IDLE` | Timed-action idle pulse before and after playback. | Default: 1500; Unit: us; Range: 1000 2000 |
| `SEQ_VALUE` | Timed-action active pulse. | Default: 1700; Unit: us; Range: 1000 2000 |
| `SEQ_MS` | Timed-action duration. | Default: 1000; Unit: ms; Range: 100 60000 |
| `SEQ_START` | Timed-action start mode, independent of lane activation. | Default: 0; Values: 0 Disabled, 1 Function, 2 Autostart at boot |
| `SEQ[1–16]_AUTOSTART` | Starts this enabled, nonempty lane on boot when 1, waiting up to five seconds for any required valid trigger input. Firmware enables playback power when starting. Zero disables boot start. | Default: not supplied |
| `SEQ[1–16]_CLOCK` | Playback clock: 0 shared group, 1 independent lane. Shared lanes use the shared trigger and must have their own EDGE set to 0. | Default: not supplied |
| `SEQ[1–16]_EDGE` | Independent lane trigger: 0 off, 1 entering the inclusive LOW/HIGH interval, 2 leaving it. Shared-clock lanes require 0. | Default: not supplied |
| `SEQ[1–16]_ENABLE` | Includes this lane in playback when 1; excludes it when 0. | Default: not supplied |
| `SEQ[1–16]_HIGH` | Upper bound of this independent lane trigger active interval in microseconds, 800 through 2200. Must be at least LOW. | Default: not supplied |
| `SEQ[1–16]_IDLE` | Output while this lane is idle: 1000 through 2000 microseconds for servo lanes, or 0/1 for binary lanes. | Default: not supplied |
| `SEQ[1–16]_LOW` | Lower bound of this independent lane trigger active interval in microseconds, 800 through 2200. Must not exceed HIGH. | Default: not supplied |
| `SEQ[1–16]_NAME1`, `SEQ[1–16]_NAME2`, `SEQ[1–16]_NAME3`, `SEQ[1–16]_NAME4` | Three packed bytes of the 12-byte lane name, stored least-significant byte first in a 24-bit integer. Edit the name in the Sequencer page. | Default: not supplied |
| `SEQ[1–16]_REPEAT` | Repeats playback when 1. Independent lanes repeat at their own duration; shared playback repeats at the longest participating lane duration, with shorter lanes holding their endpoint. | Default: not supplied |
| `SEQ[1–16]_TYPE` | Lane output type: 0 servo pulses (1000 through 2000 microseconds), 1 binary (0 or 1, routed as 1000 or 2000 microseconds). | Default: not supplied |
| `SEQ_BLOCKS` | Total block storage slots: 48 in the small build or 256 in the large build. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_EDGE` | Shared routed trigger edge: 0 off, 1 entering the inclusive LOW/HIGH interval, 2 leaving it. The input must first establish an inactive state. | Default: not supplied |
| `SEQ_EDGES` | Supported trigger-edge mask: bit 0 off, bit 1 rising, bit 2 falling. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_EDGE_LAT` | Trigger-to-playback latency in control cycles (1). Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_ENABLE` | Master sequencer enable: 0 disables playback, 1 enables the sequencer. Playback power and a start or trigger are also required. | Default: not supplied |
| `SEQ_HIGH` | Upper bound of the shared trigger active interval in microseconds, 800 through 2200. Must be at least SEQ_LOW. | Default: not supplied |
| `SEQ_HZ_TEL` | Sequencer diagnostic telemetry rate in Hz, 0 through 10. Zero disables periodic frames; explicit status requests remain available. | Default: not supplied |
| `SEQ_LANES` | Number of supported lanes: 4 in the small build or 16 in the large build. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_LOW` | Lower bound of the shared trigger active interval in microseconds, 800 through 2200. Must not exceed SEQ_HIGH. | Default: not supplied |
| `SEQ_MS_MAX` | Maximum block duration in milliseconds (60000). Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_MS_MIN` | Minimum block duration in milliseconds (100). Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_OUTPUTS` | Supported output-type mask: bit 0 servo, bit 1 binary. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_PER_LANE` | Maximum blocks per lane: 16 in the small build or 32 in the large build. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_SCHEMA` | Controller capability marker for the stored sequence document format. | Default: not supplied |
| `SEQ_STORE` | Sequence storage interface: 1 uses persistent MAVLink parameters. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_TEL_MAX` | Maximum sequencer diagnostic telemetry rate in Hz (10). Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_TYPES` | Supported block-type mask: bit 0 Set, bit 1 Ramp, bit 2 Wait. Firmware capability; leave unchanged. | Default: not supplied |
| `SEQ_VER` | Controller capability marker for the Sequencer client interface. | Default: not supplied |

## Shared block pool

Each block has six stored fields. The firmware capability profile determines the actual available pool; prefer the editor to manual writes. See [Sequencer — Storage and diagnostics]({{ '/app/sequencer-device/' | relative_url }}).

1536 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `SEQB_[1–256]_DUR` | Block duration in milliseconds, 100 through 60000 for an active block. Zero is permitted for an unused storage slot. | Default: not supplied |
| `SEQB_[1–256]_FROM` | Starting pulse for Ramp blocks, 1000 through 2000 microseconds. Set and Wait blocks require zero. | Default: not supplied |
| `SEQB_[1–256]_LANE` | Owning lane number, starting at 1. Zero marks this storage slot unused. Maximum lane number depends on the firmware build. | Default: not supplied |
| `SEQB_[1–256]_POS` | One-based playback order within the owning lane. Active positions must be unique and contiguous; the per-lane limit depends on the firmware build. | Default: not supplied |
| `SEQB_[1–256]_TO` | Final pulse for Set/Ramp blocks (1000 through 2000 microseconds), or 0/1 for binary Set blocks. Wait blocks require zero. | Default: not supplied |
| `SEQB_[1–256]_TYPE` | Block action: 0 Set holds TO, 1 Ramp interpolates FROM to TO, 2 Wait holds the preceding output. Binary lanes cannot use Ramp. | Default: not supplied |

