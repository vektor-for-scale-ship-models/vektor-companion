---
title: Restore and recover a configuration
description: Recover from partial writes, incorrect settings and controller replacement without losing the known baseline.
permalink: /manual/configuration-recovery/
---

A good backup allows you to return to a known configuration, but recovery is more than loading a file. You need to establish which controller is connected, which firmware is installed, what was actually written and which settings have become active. A replacement board or new firmware may require fresh calibration even when the previous configuration is available.

## Decide what needs recovery

| Situation | First action |
| --- | --- |
| Unapplied route or parameter draft | Review and revert the affected draft if it is not wanted. |
| Incorrect confirmed setting | Record the current value and restore only the identified setting if appropriate. |
| Interrupted Apply or import | Reconnect and obtain a fresh snapshot before planning further writes. |
| Lost local Dashboard or preferences | Restore an application settings export. |
| Lost controller configuration | Compare a suitable parameter backup with the current firmware snapshot. |
| New controller or firmware | Verify compatibility, then selectively restore and recommission. |
| Connection port no longer speaks MAVLink | Use a known alternate configuration path or the board's documented recovery process. |

{% capture box_content %}
Make the equipment safe and preserve the current configuration first. A full reset may remove the route, calibration and port settings needed to diagnose the original fault. A firmware flash is not a factory reset.
{% endcapture %}
{% include admonition.html type="caution" title="Do not use a reset as the first troubleshooting step" body=box_content %}

## Recover an interrupted write

Vektor has separate writers for parameters, routes, receiver telemetry mappings and sequence storage. Each verifies its own operations, but a sequence of writes is not an all-or-nothing transaction. Some earlier writes may succeed before a later one fails.

1. Isolate equipment and restore a stable connection to the intended controller.
2. Record the failure message and any pending change summary. Wait for Ready, refresh Parameters and reload or read the affected workspace from the device using its normal controls. If reading would replace a valuable local sequence draft, preserve its contents first.
3. Compare the confirmed current values with the previous backup and intended final configuration. Do not compare only two local drafts.
4. Check for settings that require reboot. A confirmed stored value may not yet be the active value.
5. Prepare a small deliberate repair through the appropriate editor. For route changes, validate the entire intended table rather than repairing one destination in isolation when another slot owns it.
6. Apply and verify, then repeat the bench checks. Only after a stable baseline has been established should you resume the original commissioning task.

A Revert action discards local changes relative to the editor's known confirmed state. It is not a command to restore the controller to its configuration before the last Apply. When the readback is uncertain, read the device first.

## Restore after replacing a controller

A configuration backup includes values associated with a particular physical installation. Confirm the new board target, output numbering, sensor orientation and supported firmware before importing. A similar board name or the same processor is not enough.

Start with a working communication link and export the replacement controller's own parameter snapshot. Compare the old backup using the JSON import review. Keep unfamiliar or incompatible parameters deselected until their meaning has been checked against the installed firmware. Text imports are reviewed as a batch, so use an explicitly prepared subset if selective restoration is necessary.

Work in dependency order: communication and controller identity, propulsion family, receiver input, component settings, routes and physical outputs, then scale functions and navigation. Do not restore an old serial port assignment until you understand how it affects your current connection. Apply required reboots at appropriate points and verify a new session.

| Configuration family | Why review it separately |
| --- | --- |
| `MAIN_PROP_TYPE`, `AZI_CONF`, `VSP_CONF` | Compare the stored values with the replacement controller's [vessel layout settings]({{ '/app/vessel/' | relative_url }}). After reboot, verify the active drive family and layout. |
| `RT1_SRC`, `RT1_DST` and other route slots | Endpoint availability and ownership must match the installed hardware and firmware. |
| `PWM1_MIN`, `PWM1_MAX`, `PWM1_INV` and other outputs | Physical pulse mapping depends on the servo, ESC and linkage. |
| `SERIAL1_PROTOCOL`, `SERIAL1_BAUD` and other ports | A change can interrupt the configuration connection. |
| Sensor calibration | Offsets depend on the actual sensor, mounting and magnetic environment. |
| Sequence and navigation settings | Stored programmes and assisted control require separate capability, readiness and physical verification. |

{% capture box_content %}
The parameter metadata describes available settings, including inherited and reserved fields. The connected controller’s snapshot establishes which parameters are actually exposed. Even a matching parameter name does not prove that its meaning is unchanged across firmware releases.
{% endcapture %}
{% include admonition.html type="info" title="A catalog entry is not a compatibility guarantee" body=box_content %}

## Recover local preferences and editor state

Use Settings → General → Application settings for local preferences. Restart Vektor after importing. Verify the selected connection endpoint, theme, workspace visibility and Dashboard layout before proceeding.

A controller export is not a copy of every local editor draft, and an application settings export is not a firmware image or an archive of the controller's logs. For sequence recovery, compare the editor document with the stored device revision using the Sequencer workflow. Read device replaces the local editor after a successful read. Saving or starting a connected sequence can write the editor document to the controller; do not use Start simply to discover what is stored.

## Verify the recovered vessel

{% capture check_content %}
- [ ] Original and current backups are kept separately.
- [ ] The intended firmware and board are identified.
- [ ] No unresolved write errors or stale snapshots remain.
- [ ] Required reboots and readbacks are complete.
- [ ] Each control path and physical stop position has been verified.
- [ ] Assisted control and automation are tested only after manual control.
- [ ] The recovered baseline has a new dated export.
{% endcapture %}
{% include checklist.html title="Recovery checklist" body=check_content %}

## Related chapters

- [Save your setup]({{ '/manual/save-your-setup/' | relative_url }})
- [Parameters]({{ '/app/parameters/' | relative_url }})
- [Find a fault]({{ '/manual/faults/' | relative_url }})
- [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }})
