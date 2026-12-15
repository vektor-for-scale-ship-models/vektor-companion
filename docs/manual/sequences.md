---
title: Time a sequence of movements
description: Build and preview a first servo sequence using tracks, blocks and output curves.
permalink: /manual/sequences/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


The Sequencer lets you describe a movement by specifying where an output should start, where it should go and how long each part should take. You can experiment with the timing without a controller connected. This is particularly useful when building scale mechanisms, because you can plan a movement before the servo or its linkage is installed.

This tutorial uses a single hatch servo. The pulse values are illustrative logical commands, not recommended servo endpoints. The actual values must be established for your mechanism and its physical PWM calibration. For an introduction to choosing the right control method, see [Bring scale functions to life]({{ '/manual/scale-functions/' | relative_url }}).

## Create a track offline

1. Disconnect the app from the controller and open **Sequencer**. The session header should identify the local preview.
2. Open **Settings** within the Sequencer and choose the workspace size matching your intended controller. The four-lane workspace is sufficient for this example.
3. Select **+ Track**. The app enables an unused lane and opens its settings.
4. Name the lane `Hatch`. Lane names can contain up to 12 printable ASCII characters. The hardware slot number identifies the endpoint regardless of the name.
5. Set **Output type** to **Servo** and set **Idle value** to 1200 µs for this example. Confirm the value by leaving the field or pressing Enter.
6. Choose **Shared clock**, leave **Repeat until stopped** and **Start this lane at boot** off, and leave the shared trigger on Manual.

The lane can now produce an output during preview, but nothing has been sent to the controller. The application stores edits locally as a draft. The local settings are retained across app sessions.

## Understand the three block types

A lane is a list of blocks played in order. Each block occupies time, even if it does not change the command during that period.

| Block | Behaviour | Typical use |
| --- | --- | --- |
| Set output | Immediately selects To and holds it for the duration | Switch a lamp on, or hold a servo at a fixed command |
| Ramp output | Interpolates from From to To during the duration | Move a hatch gradually |
| Wait | Holds the preceding output for the duration | Give another mechanism time to move |

A Set is not an instantaneous zero-length event: the value changes at the beginning and the block still consumes its programmed duration. A Ramp explicitly defines its starting value, rather than automatically taking the previous block's final value. A Wait after a Ramp preserves that final value. A Wait at the beginning starts from the lane's idle value in the local preview.

{% capture callout %}
If a Ramp begins at 1600 µs but the preceding block ended at 1200 µs, the programmed command jumps to 1600 µs before ramping. Match consecutive endpoints when continuous movement is intended. A smooth output curve still does not guarantee smooth mechanical movement under load.
{% endcapture %}
{% include admonition.html type="info" title="A ramp has an explicit starting value" body=callout %}

## Programme opening, waiting and closing

Select **+ Block** on the track, choose Ramp output, then select the new block to edit its duration and endpoints. Add a Wait and a second Ramp using the same menu.

| Order | Block | Duration | From | To | Purpose |
| --- | --- | ---: | ---: | ---: | --- |
| 1 | Ramp output | 2000 ms | 1200 µs | 1800 µs | Open slowly |
| 2 | Wait | 3000 ms | — | — | Remain open |
| 3 | Ramp output | 2000 ms | 1800 µs | 1200 µs | Close slowly |

The total duration is 7000 ms, or seven seconds. Every block must have a duration between 100 and 60000 ms (0.1–60 seconds). For a longer hold, add consecutive Wait blocks, allowing for the total block pool.

Use the numeric fields in the block settings or select **Save block** to commit the local values. The timeline recalculates as the blocks change. Drag a block to reorder it, or drag its right edge to adjust its duration using the selected Snap interval. The arrow controls in the block inspector provide an alternative to dragging. Use **Fit** if the complete sequence no longer fits in the visible timeline.

## Read the output curve

The curve is a preview of the programmed output versus time. A rising line represents an increasing command, a falling line represents a decreasing command, and a horizontal line represents a held command. The timeline blocks and time ruler are useful for seeing the overall order, while the curve reveals jumps between commands that are easy to miss in a list of blocks.

For this example the expected logical command is:

| Elapsed time | Command | Explanation |
| --- | ---: | --- |
| Before start | 1200 µs | Idle |
| 1 s | 1500 µs | Halfway through opening |
| 2 s | 1800 µs | Opening ramp ends |
| 4 s | 1800 µs | Waiting |
| 6 s | 1500 µs | Halfway through closing |
| 7 s and after completion | 1200 µs | Closing complete, returns to idle |

These are mathematical values of the planned ramp. An actuator may lag, move nonlinearly or stall. Even the pulse reported by the connected Sequencer is a routed command, not a physical position measurement.

## Preview playback

Check **Activate sequencer** in the Sequencer settings if the offline module has been deactivated. Select **Start shared**. In the offline editor this enables preview playback and starts the available shared lanes. The moving playhead and displayed output should follow the curve. Use **Stop shared** or **Stop all** to interrupt the preview. With this programme the idle value is the same as the final ramp endpoint, so completing normally avoids a command jump at the end.

Try stopping during the opening ramp. The offline output returns to the idle value when the lane stops. This is one reason to decide what idle should mean before attaching equipment. In a connected installation the actual response also depends on output validity, routing and the receiving device.

{% capture callout %}
The offline preview tests the programmed timing, block order and logical values. It cannot verify the servo's travel, power supply, linkage clearance, signal routing, receiver failsafe or firmware readiness. Preview inputs are virtual edge switches, not samples of the real receiver pulses.
{% endcapture %}
{% include admonition.html type="note" title="Preview is not a hardware test" body=callout %}

## Verify your first programme

{% capture checks %}
- The lane is enabled, uses Servo output and has a deliberate idle value.
- Both ramps start and end at the intended logical values.
- The Wait maintains the open command and the total duration is seven seconds.
- The final value matches the desired idle value.
- Repeat and boot start remain disabled during initial commissioning.
- The sequence has been previewed from start to finish and interrupted at least once.
{% endcapture %}
{% include checklist.html title="Offline preview checklist" body=checks %}

Do not connect and press Start as the next step without reviewing the routes and the equipment. Connected Start saves edits and enables the Sequencer. First read [Coordinate several movements]({{ '/manual/sequence-timing/' | relative_url }}) if more than one actuator is involved, then follow [Connect sequences to your equipment]({{ '/manual/sequence-routing/' | relative_url }}) and [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }}).
