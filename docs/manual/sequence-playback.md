---
title: Save and operate sequences
description: Understand device storage, playback controls, boot start and connected verification.
permalink: /manual/sequence-playback/
---

> **Firmware v4 update:** This page describes the earlier sequencer. For the SimpleSequencer firmware, follow the `SEQUENCER_V4.md` guide in the Companion source root. Legacy power/start/stop commands and direct trigger routes are no longer supported.


To run a programme on the controller, save it in Sequencer and apply its trigger and output routes in Routing. The controller then evaluates playback and routed triggers independently of the app preview.

## Check the connected firmware

Connect and wait for parameter discovery. If the Sequencer header reports an unsupported controller, check for `SEQ_VER = 2`, `SEQ_SCHEMA = 3` and the lane, block, action and output limits in [Storage and diagnostics]({{ '/app/sequencer-device/' | relative_url }}). The offline workspace size only sets the editing capacity while disconnected.

The controller's capacity replaces the offline capacity. The app attempts to load the controller's existing sequence from the discovered parameters. If a valid local draft contains unapplied changes, it retains that draft rather than replacing it automatically. If the device configuration cannot be reconstructed, the local draft also remains available. Do not treat the presence of tracks on screen as proof that the connected controller contains those tracks.

## Read, save and protect your work

**Read device** loads the sequence configuration from the controller and replaces the local document, including its unsaved edits. Before reading, record any draft work that you want to keep. A connected controller backup captures confirmed parameters rather than a local, unsent sequence draft. See [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}) for backup procedures.

**Save to device** validates the draft against the connected capacity, converts it to the firmware's persistent sequence parameters and writes changed values with confirmation. A successful save updates the local document to the saved form, unless you have edited it again during the operation. In that case the newer local changes are retained. The app serializes device actions, so avoid clicking several commands while an operation is pending.

{% capture callout %}
Sequence saving writes individual parameters, not an all-or-nothing transaction. If a write fails, some earlier settings may already have changed. Keep actuator power isolated, inspect the reported error, read the controller state when safe, and review the intended programme before retrying. Do not assume the previous programme was restored. Routing changes have their own Apply workflow and are not included in the sequence Save.
{% endcapture %}
{% include admonition.html type="caution" title="A failed save can leave partial changes" body=callout %}

## Understand activation and playback power

There are three separate requirements for ordinary triggered playback: the module must be enabled, playback power must be on, and a valid start event must occur. The module enable is the persistent parameter `SEQ_ENABLE`. Playback power is a runtime control of the Sequencer, not the physical supply to the servo rail. An enabled module with playback power off is not ready to accept ordinary triggers.

| Control | Connected behaviour |
| --- | --- |
| Activate sequencer | Writes and verifies the master enable parameter |
| Save to device | Saves sequence configuration without issuing a manual start command |
| Playback power on | Saves edits, activates the module, requests runtime power on |
| Start shared | Saves edits, activates the module, requests power on, starts the shared group |
| Start lane | Saves edits, activates the module, requests power on, starts the independent lane (the app can enable a disabled lane as part of this action) |
| Stop shared / Stop lane | Requests stopping the corresponding playback |
| Stop all | Requests stopping all playback |
| Playback power off | Requests runtime playback power off |
| Refresh status | Requests a fresh complete diagnostic frame |

{% capture callout %}
Connected Start and enabling Playback power are not preview commands. They can write your local changes to the controller and activate the module, even if it was previously inactive. They do not apply pending Router edits. Check both drafts before using these controls. Saving a programme or activating the module is not a guarantee of harmless outputs, especially if other playback or boot start is already configured.
{% endcapture %}
{% include admonition.html type="danger" title="Start and Playback power can change the live controller" body=callout %}

## First connected test

Keep repeat and boot start off. Isolate actuator power and verify the actual wiring and safe output limits. Review the intended sequence and applied routes, then Save to device. Confirm that there are no unexpected local changes or device-change warnings. Request fresh status. With the equipment still isolated, start the intended lane or shared group and inspect the output values and the progress marker. Compare these with the planned programme and the available PWM output telemetry.

Stop playback and verify the command after stopping. Only then arrange a deliberate supervised actuator test, preferably with mechanical loads disconnected initially. Test a single mechanism over its verified range before coordinating several. Keep a physical means of cutting power within reach, and stop if motion differs from the intended programme. Test interrupted playback, input loss and power restoration safely; do not rely on an assumed automatic return to a harmless position.

## Start a sequence from the transmitter

After manual tests, configure the trigger using [Connect sequences to your equipment]({{ '/manual/sequence-routing/' | relative_url }}). Apply the route and save the edge/window settings separately. With the switch at the inactive position, activate playback power, then deliberately move the switch into the intended trigger region (or leave it for a configured Falling edge, after the appropriate preceding state). Watch for the expected state change and lane output. Check that the other switch positions do not start playback unexpectedly.

The controller owns connected playback. Closing the workspace, closing the app or losing the communication link must not be used as a stop procedure. Use the supported stop or power-off controls while communication is available and verify the effect, or isolate equipment physically when the controller cannot be reached. Receiver-signal loss is a separate condition from loss of the app connection. By default, detected receiver loss disables all PWM outputs, including those driven by sequences. This does not establish that the internal playback state has stopped or that a mechanism has returned to a safe position. Verify both the playback state and physical output behaviour before restoring normal operation.

## Configure boot start only when necessary

**Start this lane at boot** (`SEQn_AUTOSTART`) is persistent. If the master module is active, the controller starts enabled, nonempty lanes marked for boot start. If a routed trigger input is required, the controller waits up to five seconds for it to become valid. It enables playback power on start. Repeat governs subsequent cycles. Use Stop or turn playback power off to cancel a pending start. Check the header for pending boot start.

Boot start can move equipment as soon as the controller and actuators become operational after a restart. Leave it off while commissioning equipment that could move unexpectedly. With equipment isolated, verify which shared lanes start and whether the trigger input is valid at startup.

{% capture checks %}
- The complete sequence and wiring are saved and verified.
- The feature has been tested with manual start and intentional stops.
- Idle behaviour and interrupted motion are physically safe.
- Repeat and boot start are disabled unless required for the intended effect.
- If boot start is used, power restoration and pending-start cancellation have been tested under controlled conditions.
- The controller parameters and wiring record have been backed up after commissioning.
{% endcapture %}
{% include checklist.html title="Connected playback commissioning" body=checks %}

If a start request fails or the playhead is absent, consult [Find a sequence fault]({{ '/manual/sequence-troubleshooting/' | relative_url }}) before changing parameters. The [Storage and diagnostics reference]({{ '/app/sequencer-device/' | relative_url }}) explains the reported revision, device parameters and status values.
