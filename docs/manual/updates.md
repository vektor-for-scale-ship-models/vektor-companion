---
title: Update the controller
description: Prepare, flash and verify a compatible controller firmware release using USB DFU.
permalink: /manual/updates/
---

The controller firmware is the software running inside the boat. It reads the receiver, evaluates routes, calculates drive commands and controls the equipment. Updating the Vektor application on your computer does not update that firmware. Similarly, installing new firmware does not automatically update the app or commission the model for you.

Update when you have a specific reason, such as a required feature or a documented fix. Check the release notes and confirm that the app and firmware support the features you intend to use. Keep the previous known working release if it is available and appropriate for recovery.

## Choose the correct file

The integrated update workflow is available in Vektor on Windows. It uses STM32 USB DFU (Device Firmware Upgrade), a special programming mode separate from normal MAVLink communication. Select an Intel HEX firmware image that matches your board.

| Supported flash profile | Application offset | Typical file selection |
| --- | --- | --- |
| STM32F405 | 64 KiB | Board-specific Intel HEX release. |
| STM32H743 | 128 KiB | Board-specific Intel HEX release. |

A supported processor family does not establish that a particular release is correct for every board with that processor. Identify the [controller board]({{ '/manual/supported-boards/' | relative_url }}) and its firmware target. Use the published release for that target. The app validates firmware structure and flash layout but cannot identify every board-specific wiring difference.

{% capture box_content %}
The integrated Firmware workspace is available on Windows. Follow the board vendor’s documented update process or use a supported Windows installation.
{% endcapture %}
{% include admonition.html type="compatibility" title="Windows USB DFU only" body=box_content %}

## Prepare the boat and back up configuration

Before putting the controller in DFU, record the installed firmware, controller identification, routes, sensor calibration and mechanical settings. Export the complete received parameter snapshot and application preferences as described in [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}). Save any local Sequencer programme you need and settle pending changes through the appropriate editor. Do not assume the parameter export contains an unsaved sequence or route draft.

{% capture box_content %}
Isolate propulsion and moving mechanisms before restarting or programming the controller. Use stable power and a reliable USB data cable. Do not depend on the receiver, software configuration lock or a particular output pulse during a firmware restart.
{% endcapture %}
{% include admonition.html type="danger" title="Prevent unintended movement during the update" body=box_content %}

## Enter DFU and load firmware

1. Close other programming utilities and identify the physical controller you intend to update.
2. Follow the board documentation to put that controller into STM32 USB DFU mode. The required button or jumper procedure varies by board; do not assume a universal pin or button sequence.
3. Connect it to the Windows computer with a USB data cable.
4. Open **Hardware → Firmware**. Wait for **USB DFU connected**. If multiple devices are present, explicitly select the intended controller. Disconnect other DFU devices where practical.
5. Choose **Load firmware**, select the extracted matching `.hex` file, and wait for **Firmware file ready**.
6. Check the filename, target board and selected device again. Tick **I selected the correct firmware for my controller.**

The application validates the HEX records and firmware layout before allowing programming. A rejected file has not established compatibility; do not rename, edit or convert it to bypass the validation. The Windows installer supplies the USB DFU driver. If the device is detected but not usable, install or repair the driver as instructed by the application.

## Flash and verify

Choose **Flash firmware** only after the device and file have been checked. The app refuses to start while a connection attempt or pending configuration changes remain. It cancels auto-reconnect and disconnects the normal MAVLink session before programming.

The progress indicator represents three distinct operations:

| Operation | What happens |
| --- | --- |
| Erasing | The selected flash sectors are erased. This removes their previous contents. |
| Writing | The new firmware contents are programmed. |
| Verifying | The programmed sectors are read back and compared with the expected contents. |

Keep the board connected and powered until the app reports **Firmware verified**. Do not unplug the USB cable because the writing phase appears complete. Verification is part of the update, not an optional final step.

{% capture box_content %}
Successful readback establishes that the programmed bytes match the prepared image. It does not establish that your parameters are compatible with the new firmware or that the vessel is ready for operation.
{% endcapture %}
{% include admonition.html type="info" title="Firmware verification has a limited meaning" body=box_content %}

## Restart and recommission

Return the board to normal operating mode using its documented procedure. Reconnect over MAVLink and wait for a fresh Ready session. Check the controller information in **Hardware → Overview**. Export the post-update snapshot before importing any values. The supported updater preserves existing bootloader and protected parameter sectors, but a new firmware may interpret stored parameters differently or introduce new defaults.

Review changes to parameter availability, route endpoint definitions and feature compatibility. Verify the propulsion family and layout, applied routes, receiver channels, physical PWM mapping and neutral positions. Confirm sensor calibration, shaft feedback, enable gates and navigation readiness where applicable. Treat the first trial like a commissioning session, not a continuation of the last sailing session.

## Application-only and combined firmware

The bootloader is a small program that prepares the controller to start the main application. The updater normally leaves an existing bootloader untouched. A combined `_with_bl.hex` image includes bootloader data as well as the application. On a controller whose entire bootloader region is erased, the updater requires a valid combined image and installs and verifies the included bootloader.

A combined image does not mean the existing bootloader is replaced on every update. Conversely, an application-only image cannot recover a completely blank bootloader region. A damaged but nonblank bootloader is not necessarily detected as blank. Use the board's supported recovery procedure rather than attempting to erase protected regions yourself.

## If the update is interrupted

If flashing stops or verification fails, the application region may be incomplete. Do not run the vessel. Re-enter DFU using the board instructions, identify the correct device and retry with the correct release after resolving the reported cause. If the device cannot be discovered or validation continues to fail, preserve the error text and seek board-specific assistance. Do not use a whole-chip erase as a routine recovery step; it could destroy the configuration and bootloader this workflow is designed to preserve.

{% capture check_content %}
- [ ] The correct board and release were selected.
- [ ] The app reported Firmware verified.
- [ ] The controller restarted normally and a Ready session was established.
- [ ] The new firmware identity and parameter snapshot are recorded.
- [ ] Routes, neutral, output directions, mechanical limits and sensors have been checked.
- [ ] Manual control and independent stop work safely before any assisted operation.
- [ ] A new dated backup is stored separately from the pre-update backup.
{% endcapture %}
{% include checklist.html title="Post-update checklist" body=check_content %}

## Related chapters

- [Firmware reference]({{ '/app/hardware-firmware/' | relative_url }})
- [Restore and recover a configuration]({{ '/manual/configuration-recovery/' | relative_url }})
- [Check your boat]({{ '/manual/meet-your-boat/' | relative_url }})
