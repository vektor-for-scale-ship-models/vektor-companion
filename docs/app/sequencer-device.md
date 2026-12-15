---
title: Sequencer — Storage and diagnostics
description: Firmware compatibility, persistent parameters, revisions, playback status and fault reasons.
permalink: /app/sequencer-device/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


This reference describes the device side of the [Sequencer workspace]({{ '/app/sequencer/' | relative_url }}). The timeline is the local editor's representation of a programme. A connected controller stores its own configuration and executes playback independently of the preview. The app uses parameters to store sequences and receives diagnostic frames to show the controller's actual progress.

## Firmware compatibility and capacity

### Timed PWM action (Vektor2 1.1.2)

The **Timed PWM action** panel provides a single output pulse independently of the advanced lane programme and `SEQ_ENABLE`. It appears as available only when all five parameters below are advertised. Configuration must be unlocked to save.

| Parameter | Meaning | Default |
| --- | --- | --- |
| `SEQ_PWM` | One-based unused physical PWM output; 0 means unselected | 0 |
| `SEQ_IDLE` | Value before and after the action, 1000–2000 µs | 1500 |
| `SEQ_VALUE` | Active value, 1000–2000 µs | 1700 |
| `SEQ_MS` | Active duration, 100–60000 ms | 1000 |
| `SEQ_START` | 0 Disabled, 1 Function, 2 Autostart at boot | 0 |

Choose an output with no confirmed route or pending routing assignment. Output discovery must establish that it exists. Save checks current settings against the last readback, disables the action, writes its settings, enables the selected mode last, and reads all five values back. A failed save can leave the action disabled or partially configured; read again before operating. Autostart runs once at the next boot, not when selected in the editor.

For Function mode, configure a free Functions slot as **Start Sequence** (type 8), mode 0, enabled, and route an RC input to `FUNCn.IN`. The action fires once on entry into its inclusive input window after a valid sample outside it. Holding the switch, or booting/recovering inside the window, does not create another start. Return outside and enter again to retrigger. This function starts the simple timed action; advanced lanes use their own trigger routes.

Lane `VS_*` telemetry does not report this action's runtime state. Inspect actual PWM and controller status messages for unavailable outputs and route conflicts. On this firmware, Stop All and playback power off also stop a running timed action, but do not disable its function or future boot start. Turning advanced lane activation off does not disable the timed action. Set `SEQ_START=0` to disable it.

The app checks for `SEQ_VER = 2`, `SEQ_SCHEMA = 3` and the lane, block, action and output limits listed below. The controller reports these values. If the editor reports an unsupported controller, compare the first seven values with the table.

| Parameter | Reported value or app requirement |
| --- | --- |
| `SEQ_VER` | Controller capability marker for the client interface |
| `SEQ_SCHEMA` | Controller capability marker for the stored document format |
| `SEQ_LANES` | Number of lanes; app accepts 4 or 16 |
| `SEQ_PER_LANE` | Block limit per lane; positive, at most 32 |
| `SEQ_BLOCKS` | Total block pool; positive, at most 256 |
| `SEQ_TYPES` | Block type mask; app requires 7 (Set, Ramp, Wait) |
| `SEQ_OUTPUTS` | Output type mask; app requires 3 (Servo, Binary) |
| `SEQ_STORE` | Storage interface; 1 denotes persistent MAVLink parameters |
| `SEQ_EDGES` | Edge capability mask: bits 0/1/2 denote Off/Rising/Falling |
| `SEQ_EDGE_LAT` | Documented trigger-to-playback delay in control cycles (1) |
| `SEQ_MS_MIN` | Minimum block duration, 100 ms |
| `SEQ_MS_MAX` | Maximum block duration, 60000 ms |
| `SEQ_TEL_MAX` | Maximum telemetry rate, 10 Hz |

The last six entries describe device behaviour. A 4-lane build typically holds 16 blocks per lane and 48 total. A 16-lane build holds 32 per lane and 256 total. If the draft exceeds the connected limits, the app retains it for editing and blocks Save until it fits.

{% capture callout %}
With the equipment isolated, use [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }}) to verify saved playback and any boot-start behaviour you intend to use. Check chained triggers one transition at a time.
{% endcapture %}
{% include admonition.html type="compatibility" title="Verify playback on the controller" body=callout %}

## Global settings

The following parameter meanings and units follow the bundled Vektor parameter descriptions. Initial editor values are stated only where established by the application; they are not claims about the firmware's factory defaults.

| Parameter | Values / units | Purpose |
| --- | --- | --- |
| `SEQ_ENABLE` | 0 / 1 | Persistent master module activation; runtime power and a start event are also needed for normal playback |
| `SEQ_EDGE` | 0 Off, 1 Rising, 2 Falling | Shared trigger edge; entering or leaving the inclusive interval |
| `SEQ_LOW` | 800–2200 µs | Lower bound of shared active interval |
| `SEQ_HIGH` | 800–2200 µs | Upper bound; must be at least Low |
| `SEQ_HZ_TEL` | 0–10 Hz | Periodic playback diagnostic frame rate; 0 disables periodic transmission |

A new offline document uses Manual trigger, a stored trigger window of 1500–2000 µs and a telemetry setting of 5 Hz. The initial local preview module is activated but preview playback is not powered. The actual controller state is established from the connection and fresh status, not from these initial editor values. Changing the telemetry setting with Set rate modifies the local draft; it is sent with Save to device or a connected operation that saves the document.

## Lane settings

In the following table, `SEQn_` means the prefix for hardware slot n. For example, `SEQ1_IDLE` is the idle command for slot 1. The lane count reported by the controller determines the available instances.

| Suffix | Values / units | Meaning |
| --- | --- | --- |
| `ENABLE` | 0 / 1 | Exclude or include the lane in playback |
| `TYPE` | 0 Servo, 1 Binary | Select logical output interpretation |
| `CLOCK` | 0 Shared, 1 Independent | Select the playback clock |
| `IDLE` | 1000–2000 µs or 0/1 | Output in idle state; depends on TYPE |
| `EDGE` | 0 Off, 1 Rising, 2 Falling | Independent trigger edge; shared lanes require 0 |
| `LOW` | 800–2200 µs | Lower active interval bound |
| `HIGH` | 800–2200 µs | Upper bound, at least LOW |
| `AUTOSTART` | 0 / 1 | Start this enabled, nonempty lane at boot when module is active |
| `REPEAT` | 0 / 1 | Repeat at independent or shared cycle boundary |
| `NAME1`–`NAME4` | Four 24-bit integers | Packed 12-byte lane name; edit in Sequencer |

A blank local track starts with Servo output, 1500 µs idle, shared clock, disabled, no blocks, no trigger, no repeat and no autostart. The supported lane name consists of up to twelve printable ASCII characters. Do not edit the packed name integers manually; they store three character bytes per parameter, least-significant byte first.

### Boot start and repeat

Boot start requires a saved programme, an active master module and an enabled lane with blocks. If a valid routed trigger is required, the controller can wait up to five seconds for it. It enables playback power when starting. Repeat governs subsequent cycles. Use Stop or turn playback power off to cancel a pending start. Boot start persists across restarts. See [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }}).

Independent repeats wrap at their own duration. Shared repeats wrap at the original longest participating lane duration, with shorter lanes holding their endpoint until the boundary. Once-only lanes complete and return to idle after the first group cycle. The offline implementation uses the same timing model. Do not infer the physical position of any mechanism from this timing.

## Block storage

Blocks are stored in a common pool, not in a separate parameter array for each lane. The pool index is represented here by b in `SEQB_b_`. For example, `SEQB_1_LANE` identifies the owner of the first storage slot. A block's storage slot and its position within a lane are different numbers.

| Suffix | Values / units | Meaning |
| --- | --- | --- |
| `LANE` | 0 or a supported lane number | 0 marks a free slot; otherwise identifies owning lane |
| `POS` | One-based position in lane | Playback order; active positions must be unique and contiguous |
| `TYPE` | 0 Set, 1 Ramp, 2 Wait | Block action |
| `DUR` | 100–60000 ms active; 0 allowed unused | Duration |
| `FROM` | 1000–2000 µs for Ramp | Ramp start; zero for Set and Wait |
| `TO` | 1000–2000 µs or 0/1 | Set/Ramp destination; zero for Wait |

The app preserves surviving storage identifiers where possible and assigns free slots to new blocks. A block can move earlier or later in the timeline without requiring its storage identifier to change. New slots are initialized with all their fields; unused slot fields other than LANE need not be rewritten. A disabled lane with blocks still occupies storage. Edit through the Sequencer rather than independently changing owner and position parameters, which can create an inconsistent document.

{% capture details %}
The persistent document is reconstructed into its canonical storage representation. Unused block slots do not participate in its content revision. Fields irrelevant to a block type are normalized (for example, FROM is zero for a Set). The revision is derived from a CRC of the effective document, including the saved trigger windows, lane settings and active block storage. Identical sequence contents have the same revision even when the physical routes differ.
{% endcapture %}
{% include details.html title="Advanced: block identity and document revision" body=details %}

## Router endpoints

| Endpoint | Encoding | Direction |
| --- | --- | --- |
| `SEQn.OUT` | 301–316 | Source, lane command |
| `SEQn.TRIGGER` | 401–416 | Destination, individual lane trigger |
| `SEQ.TRIGGER` | 417 | Destination, shared trigger |

Only slots supported by the active controller should be used. Binary values are translated to logical routed pulses (0 → 1000 µs, 1 → 2000 µs). Physical PWM mapping happens downstream. Trigger source selection changes `RTn_SRC` / `RTn_DST` in the same local Router draft as table and graph editing. Sequence Save does not apply those routes. A separate [Routing Apply]({{ '/app/routing/' | relative_url }}) is necessary.

## Device read and save

At connection the app reuses the downloaded parameter snapshot, tries to reconstruct a valid document and retains existing dirty local changes. Read device explicitly obtains status, checks the cached sequence fields against the reported content revision and requests individual fields by name if the cache cannot establish the matching document. It then requests status again and requires the device revision to match the reconstructed document and the configuration-valid flag. A successful read replaces the local draft. If configuration changes during the read or is invalid, the read fails rather than deliberately replacing the local draft with an inconsistent configuration.

Save to device canonicalizes and validates the document, writes changed parameters and confirms each returned value. It then requires a complete firmware snapshot with the intended revision and configuration-valid flag before reporting success. Individual parameter confirmations are not an atomic transaction or a physical test of an actuator. The sequence document does not contain its Router connections, timed PWM action or runtime playback state. The master enable is separately written when activation is requested.

Connected Start first saves, writes `SEQ_ENABLE = 1`, requests playback power on with the expected revision, and then requests shared or independent start. Playback power on uses the same first three steps without the final manual start. Device operations queue; a subsequent error does not undo the preceding steps. New local edits during a save are retained. Keep equipment isolated during configuration and use deliberate, supervised playback only after checking both configuration and wiring.

## Session header and playback states

| Display | Interpretation |
| --- | --- |
| Disconnected · local preview | The editor uses local simulation |
| Sequencer unavailable on this firmware | Capability detection did not establish support |
| Connected · r… | Fresh frame and reported content revision |
| Device telemetry stale | No complete fresh frame within the freshness window |
| Local changes | Local document has unapplied sequence edits |
| Device parameters changed | Reported device revision differs from local base revision |
| Loading sequence | Firmware configuration state 0 |
| Invalid saved sequence | Firmware configuration state 3 |
| Parameter storage full | Firmware storage-available flag is clear |
| Boot start waiting for trigger | Fresh frame reports boot-start pending |
| Sequencer inactive | Module not activated |

Other configuration states can be displayed as unsupported; state 2 is the accepted configuration state in the header. The text may combine several conditions. The controller's storage flag is distinct from the draft editor's block pool count. A stale frame can leave last-known header indicators visible; refresh before drawing conclusions.

| Lane state (decoded value) | Meaning |
| --- | --- |
| Off (0) | Disabled / not participating |
| Idle (1) | Not running |
| Armed (2) | Waiting for the configured playback event |
| Running (3) | Firmware reports active playback |
| Complete (4) | Playback completed |

The view displays a lane's clock, state and logical output. The selected lane readout includes playback position, block storage slot, PWM pulse when valid, elapsed seconds, and block elapsed/total milliseconds. A tooltip on the track header can show Hold and a diagnostic reason. Do not treat the absence of a reason as proof of healthy mechanical operation.

| Reason code | Display | What to investigate |
| --- | --- | --- |
| 1 | Stopped | Deliberate stop request or reported stop |
| 2 | Power off | Runtime playback power |
| 3 | Input lost | Trigger source validity and receiver or upstream component |
| 4 | Route changed | Actual confirmed wiring and recent Router changes |
| 5 | Loop gap | Firmware control-loop interruption or timing issue |
| 6 | Configuration | Saved document and configuration validity |
| 7 | Deactivated | Master module state |

These are decoded labels, not a complete firmware fault-recovery specification. Other reason values are not given a named label by this app. Investigate the condition before reattempting motion. Invalid output is displayed as a dash; it is not a measured zero or a confirmed safe actuator position.

## Frame freshness and revision matching

The app accepts complete frames delimited by `VS_BEGIN` and `VS_END`, with matching serial and boot timestamp, global fields and all expected lane fields. It ignores incomplete frames and rejects older or duplicate frame serials. Frames older than five seconds are treated as stale. With `SEQ_HZ_TEL = 0`, use Refresh status when needed; the frame will still age out after five seconds. The selected track's live block highlight and elapsed playhead additionally require a clean local draft whose base revision matches the reported device revision. Fresh device values may still be available when the draft differs. The output curve always depicts the edited document.

{% capture details %}
For diagnostic inspection, global fields include `VS_REV` (effective revision), `VS_STATE` (module and runtime state), and `VS_SHARED` (shared run identifier). Per-lane names use a two-digit lane index, such as `VSL01_OUT`, `VSL01_BLK`, `VSL01_TIME`, `VSL01_EL` and `VSL01_RUN`. OUT packs the logical value in the lower 16 bits and the routed pulse in the upper 16 bits. BLK carries the storage slot, position, hold indicator, state, validity and reason. TIME packs block elapsed and total milliseconds. EL is the lane elapsed time in milliseconds; RUN is its run identifier. The app assembles the fields into a complete frame before accepting it. These are command and state reports, not sensor readings of the attached actuator.
{% endcapture %}
{% include details.html title="Advanced: diagnostic frame fields" body=details %}

## Command rejections

The device service interprets the following rejection reason numbers reported with control-command acknowledgements. A transport timeout or an unexpected acknowledgement can instead produce a generic communication or rejection error.

| Reason | Meaning | Suggested first check |
| --- | --- | --- |
| 1 | Locked | Controller configuration/operation restrictions |
| 2 | Busy | Current device operation |
| 3 | Stale revision or operation token | Read/refresh and confirm current sequence |
| 4 | Invalid document | Capacity, valid fields and consistent stored blocks |
| 5 | Unsupported | Check the reported Sequencer capabilities and whether the controller supports the requested action. |
| 6 | Storage error | Parameter storage and prior write errors |
| 7 | Unavailable | Device/module conditions and requested target |
| 8 | Inhibited | Read diagnostic state and resolve the underlying condition |

An accepted command acknowledgement does not prove that the attached machinery moved. A rejected Start may have already saved a document or enabled runtime power before the final command failed. Read the resulting state instead of repeatedly issuing Start. The app issues stop/power-off commands without requiring the same expected revision used for starts; communication and firmware acceptance are still necessary.

## Backups and advanced configuration

Use the Parameters workspace to retain a confirmed controller backup after commissioning, including sequence parameters and Router parameters that are present in the device snapshot. A local unsent sequence draft is not represented by that backup. On restoration, review the target controller's capacities and stored configuration before any playback, particularly if the backup enables autostart. The Sequencer has no standalone sequence-file import/export controls in its current toolbar. Use the supported controller backup workflow and retain a separate movement/wiring record.

The desktop MCP interface can inspect and stage a validated local sequence document. Staging is not a Save or Start and does not apply Router trigger wiring. Review the draft in the Sequencer and apply wiring separately. The [Settings reference]({{ '/app/settings/' | relative_url }}) describes the MCP interface; the maintenance section will cover its diagnostic workflow in greater depth.

For practical diagnosis, follow [Find a sequence fault]({{ '/manual/sequence-troubleshooting/' | relative_url }}).
