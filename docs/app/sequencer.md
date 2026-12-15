---
title: Sequencer
description: Reference for tracks, timeline editing, output curves, setup and playback controls.
permalink: /app/sequencer/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


For a single fixed pulse, expand **Timed PWM action** above the timeline. It selects a free output, idle and active values, duration, and Function or next-boot Autostart. See [timed-action setup]({{ '/app/sequencer-device/' | relative_url }}) for routing and save behavior. This action is independent of the advanced lane programme below.

The **Sequencer** workspace edits timed output programmes for scale features. It combines a timeline editor, track and block settings, local preview and device playback controls. A sequence describes output values over time; the Router separately connects its triggers and outputs to other components. For a first practical example, follow [Time a sequence of movements]({{ '/manual/sequences/' | relative_url }}).

## Workspace overview

The session header reports the connection, device revision and playback status. **Local changes** marks a draft that still needs to be saved to the controller. If the header reports an unsupported controller, check the [required capabilities and limits]({{ '/app/sequencer-device/' | relative_url }}). While disconnected, the timeline previews your local draft.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-sequencer.png' | relative_url }}"><img src="{{ '/assets/images/live-sequencer.png' | relative_url }}" alt="Sequencer timeline with ordered blocks, an output curve, selected track settings and playback power off" width="1480" height="870" loading="lazy"></a>
  <figcaption>The editor shows a local draft with playback power off. Select a track to open its settings beside the timeline.</figcaption>
</figure>

| Area | Purpose |
| --- | --- |
| Transport | Preview or playback power, Start shared, Stop shared, Stop all |
| Device tools (connected) | Save to device, Read device, Refresh status |
| Settings | Module activation, shared trigger, workspace size (offline), curve display and telemetry |
| Lane tools | + Track and Manage tracks |
| Timeline tools | Snap, zoom in/out, Fit |
| Timeline | Track labels, state, ordered blocks, time ruler, curves and playback marker |
| Details | Track settings or selected block settings |
| Preview inputs | Disconnected virtual switches for testing triggers |

The editor adapts to narrow displays: Details can open in a separate area, and the Back to track control returns from a selected block to its track settings. On a wide display the details panel can be resized using the splitter. Closing Details does not discard the track. Select a track or block again to reopen its settings.

## Track management

**+ Track** enables the first unused slot and selects it. **Manage tracks** lists every supported slot with its number, name and enabled, disabled or unused state. Configured but disabled tracks remain in the document and can be collapsed in the timeline. They are not necessarily unused. An unused slot must have no meaningful configuration, including name, blocks, nondefault output, independent clock, repeat or boot start.

Track numbers correspond to stable hardware slots, not the visible order of a filtered list. Renaming a track updates the label without changing `SEQn.OUT` or `SEQn.TRIGGER`. To reuse a configured disabled track, select it in Manage tracks and review its existing blocks and settings. There is no need to change the slot number to rename a function.

## Track settings

| Control | Meaning |
| --- | --- |
| Lane name | Up to 12 printable ASCII characters, excluding control characters and non-ASCII text |
| Enable track | Includes this track in eligible playback |
| Output type | Servo (logical 1000–2000 µs) or On/off (logical 0/1) |
| Idle value | Output when idle, within the selected output type's range |
| Repeat until stopped | Repeats at the appropriate clock boundary |
| Clock | Shared clock or Independent clock |
| Trigger | Manual or a configured edge; independent lanes only |
| Open shared trigger | Opens the shared trigger settings for a shared lane |
| Start this lane at boot | Persistent boot-start selection for an enabled, nonempty lane |

The settings map to the `SEQn_*` parameters. See [Storage and diagnostics]({{ '/app/sequencer-device/' | relative_url }}) for the complete parameter reference. Valid name and idle edits are committed locally on Enter or leaving the field; invalid entries are not committed. The name is not a routing assignment. Turning off Enable track does not clear the track's blocks or output route.

### Changing output type

Changing an existing Servo lane into an On/off lane changes how its commands are interpreted. If the lane has blocks that change the output, the editor asks for confirmation with Convert blocks. The conversion changes Ramp blocks to Set, converts values greater than 1500 µs to On, and values of 1500 µs or below to Off. Idle resets to Off. Wait blocks remain waits. Converting On/off back to Servo maps Off to 1000 µs and On to 2000 µs, and resets idle to 1500 µs. The original ramps are not reconstructed. For lanes containing only Wait blocks, conversion does not need the same confirmation because no block endpoint needs conversion.

{% capture callout %}
Review every block and the idle value after conversion. A converted programme may have abrupt output changes and different physical behaviour. The lane's existing Router connections remain separate; check the type of the attached equipment before saving or starting.
{% endcapture %}
{% include admonition.html type="caution" title="Output conversion changes the programme" body=callout %}

## Timeline and block editor

Blocks are contiguous within each track. The horizontal position of a block is the sum of all preceding block durations; a gap is represented by a Wait, not empty timeline space. Select **+ Block** to append a block, or **Insert block after** in the block settings to insert one after the selected block.

| Block | Duration | From | To |
| --- | --- | --- | --- |
| Set output | 100–60000 ms | Not used | Servo pulse or Off/On |
| Ramp output | 100–60000 ms | Servo pulse | Servo pulse |
| Wait | 100–60000 ms | Not used | Not used |

Ramp is unavailable for On/off lanes. The editor initially creates a block with duration 1000 ms, using the lane idle as the Ramp starting value and a default destination (1600 µs or On). Adjust these values deliberately; they are editor defaults, not safe mechanical settings. Numeric fields and selection changes update the local draft, and **Save block** commits the selected fields. It is not the same as Save to device.

Drag the body of a block to reorder it within its lane. Drag the right edge to resize it. Following blocks move automatically as the duration changes. Snap offers 100, 250, 500 or 1000 ms steps for duration resizing; the duration remains bounded by the allowed minimum and maximum. The numeric duration field offers more precise editing. The earlier/later arrows move a block by one position, Duplicate inserts a copy if capacity permits, and Delete removes the selected block. Use the time ruler and horizontal scrollbar to inspect long programmes. Zoom changes the view, not the programme's durations; Fit scales the visible timeline to the longest displayed track. 

### Output curves and playhead

Settings → Output curves selects Selected track, All tracks or Hidden. The curve expander provides a closer view of a track's programmed output. These curves represent the local document. Connected output and elapsed markers come from the firmware rather than being inferred from the draft. The marker is available only with fresh telemetry and a matching device document. If an edit is made while the connected controller is running, the edited curve can cease to represent the device programme, even while the state or output readout remains available.

## Sequencer settings

| Setting | Purpose |
| --- | --- |
| Activate sequencer | Master enable (`SEQ_ENABLE`) when connected, local activation when offline |
| Shared trigger | Manual or shared edge/window configuration |
| Output curves | Local curve display preference |
| Workspace size | Offline 4 or 16 lanes; unavailable as a capacity selector when connected |
| Block usage | Used blocks, total capacity and maximum per lane |
| Playback telemetry (Hz) | Requested frame rate, 0–10 Hz; Set rate stages `SEQ_HZ_TEL` |

The connected device reports its own lane and block limits. The standard Light profile has four lanes, sixteen blocks per lane and forty-eight total; Expanded has sixteen lanes, thirty-two per lane and 256 total. These are separate limits. The editor can retain a document exceeding the connected capacity, but the device save validator rejects it. Reducing the offline profile does not automatically clear hidden configured lanes. Select the larger offline profile again to inspect or remove those settings if necessary. Count blocks on disabled tracks as part of the stored programme.

### Trigger picker

While connected, Manual disables the edge configuration. Rising and Falling configure entry into or exit from an inclusive interval. Select a Route source and Set window after adjusting Low and High (800–2200 µs, Low no greater than High). The route source is staged in the Router, not the sequence document. Open routing to review and Apply the wiring. Selecting Manual does not clear a previously applied trigger route. Changing clock mode from Independent to Shared removes the individual trigger setting, but also requires a separate wiring review.

While disconnected, the picker selects Manual or a numbered virtual input, and Rising/Falling determines which virtual transition starts playback. The offline profiles provide sixteen such inputs. The connected capability model supports receiver sources through Router endpoints rather than these simulated checkboxes. Offline input numbers and edge tests are not physical receiver assignments and do not test Low/High pulse thresholds.

## Transport controls

| Control | Offline | Connected |
| --- | --- | --- |
| Activate sequencer | Local module state | Verified master enable write |
| Preview playback / Playback power | Local playback gate | On saves, activates and requests power; Off requests power off |
| Start shared | Starts enabled, nonempty shared tracks in preview | Saves, activates, powers and requests shared start |
| Start lane | Starts an enabled independent lane while preview is powered | Saves, activates, powers and requests lane start; can enable a disabled lane |
| Stop shared | Ends shared preview | Requests shared stop |
| Stop lane | Ends independent preview | Requests independent stop |
| Stop all | Ends all preview runs | Requests all playback stop |
| Save to device | Not available | Validates and writes sequence parameters |
| Read device | Not available | Replaces the local document with device configuration |
| Refresh status | Not available | Requests a complete device frame |

{% capture callout %}
Connected transport commands can operate the real vessel. In particular, turning Playback power on and using Start write local sequence changes and activate the module before requesting playback. Router Apply is still required separately. Make all connected equipment safe before using these controls, and keep a physical means of isolation. Do not infer safety from button availability or from the application's editing lock.
{% endcapture %}
{% include admonition.html type="danger" title="Connected playback is not a preview" body=callout %}

The workspace permits local editing even while connected, including during an asynchronous save. Commands queue in order. Newer edits are retained if made during a save, so wait for confirmation and check Local changes before assuming the timeline matches the device. Read device explicitly replaces the local draft. For storage behaviour, diagnostic states, firmware support and parameter details, continue with [Storage and diagnostics]({{ '/app/sequencer-device/' | relative_url }}).

Related manual chapters: [Coordinate several movements]({{ '/manual/sequence-timing/' | relative_url }}) · [Connect sequences to your equipment]({{ '/manual/sequence-routing/' | relative_url }}) · [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }}).
