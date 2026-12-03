---
title: Hardware — Firmware
description: Reference for Windows USB DFU discovery, image validation, programming and verification.
permalink: /app/hardware-firmware/
---

Open **Hardware → Firmware** on Windows to update a compatible STM32 controller through USB DFU. For the operator procedure and safety preparation, read [Update the controller]({{ '/manual/updates/' | relative_url }}) first.

## Controls and status

| Control | Purpose |
| --- | --- |
| USB DFU device | Lists discovered compatible USB interfaces. A sole device is selected automatically; multiple devices require a deliberate selection. |
| Load firmware | Opens an Intel HEX file and validates its contents. Loading does not program the board. |
| I selected the correct firmware for my controller. | Records the operator's confirmation of the file and target. Changing the device or loading another file clears confirmation. |
| Flash firmware | Starts preparation and programming when the file and device are ready and confirmed. |
| Progress bar | Shows the combined erase, write and verification progress while flashing. |
| Operation status | Reports validation, progress, completion or a failure reason. |

Device discovery and operation status are separate. **USB DFU connected** only establishes that a supported interface has been discovered. **Firmware file ready** indicates successful file parsing, not a completed update. The control is not a MAVLink parameter editor.

## What the updater validates

The firmware parser checks Intel HEX records and the application vectors, including stack and reset addresses. The programming service checks that the USB DFU device exposes the expected flash sector layout and tests read access before the first erase. These checks reduce the risk of using an incompatible image, but do not prove that the correct hardware-specific release has been selected.

{% capture box_content %}
Different boards may use the same processor but assign different signals to pins. The confirmation checkbox remains an operator responsibility.
{% endcapture %}
{% include admonition.html type="caution" title="Do not treat a matching processor as a matching board" body=box_content %}

## Flash profiles and protected regions

The following table describes the profiles implemented in this app snapshot. Addresses are shown for identification and technical reference, not as instructions for manual erasing.

| Profile | Bootloader region | Application region | Other protected region |
| --- | --- | --- | --- |
| STM32F405 | First 32 KiB | 64 KiB offset to the 1 MiB boundary | 32–64 KiB reserved for parameter storage |
| STM32H743 | First 128 KiB | 128 KiB offset to the 14 × 128 KiB boundary | Final two 128 KiB sectors |

The flash base is `0x08000000`. The updater writes the sectors prepared for the selected application image, not the entire chip. It adds validated bootloader sectors only when the bootloader region is completely erased. A blank bootloader with an application-only image is rejected before programming. A nonblank region is preserved, not repaired or independently verified as bootable by this workflow.

## Preparation and progress

The app checks for pending changes and an ongoing connection attempt. If preparation succeeds, auto-reconnect is cancelled and the normal connection is closed. The selected DFU device is rediscovered before opening it. Another Vektor session already programming a device prevents a concurrent flash operation.

The progress bar allocates the first 20% to erase, the next 40% to write and the final 40% to readback verification. These are phase weights, not a prediction of time remaining. An apparently slow progress bar does not justify disconnecting the board.

| Status | Meaning and action |
| --- | --- |
| Waiting for an STM32 DFU device… | No usable DFU device is selected. Verify board mode and data cable. |
| STM32 DFU detected. Install or repair Vektor’s USB DFU driver… | Device detected, but the required interface is unavailable. Follow the driver instruction. |
| Multiple STM32 devices found | Select the correct device; remove other devices if uncertain. |
| Could not load firmware | File access or format validation failed. Obtain the proper HEX release. |
| Apply or discard pending changes before flashing | Resolve outstanding edits in their own workspaces. |
| Wait for the connection attempt to finish | A connection attempt prevents preparation. |
| Flashing stopped | Preserve the error, do not operate the model, and follow the recovery procedure. |
| Firmware verified | Programmed sectors match expected contents. Restart normally and reconnect. |

{% capture box_content %}
The updater is designed to preserve protected storage. Export configuration anyway. A firmware update can change the meaning or availability of parameters, independently of whether storage bytes were preserved.
{% endcapture %}
{% include admonition.html type="note" title="Verification is not a configuration backup" body=box_content %}

## Related chapters

- [Update the controller]({{ '/manual/updates/' | relative_url }})
- [Restore and recover a configuration]({{ '/manual/configuration-recovery/' | relative_url }})
- [Hardware Overview]({{ '/app/hardware/' | relative_url }})
