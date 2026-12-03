---
title: Choose the right Vektor platform
description: Understand desktop and Android feature differences before choosing a commissioning workflow.
permalink: /manual/platforms/
---

Vektor shares much of its interface between desktop computers and Android tablets. This makes it possible to configure a model at the bench and monitor it on a portable device. The hosts do not offer identical access to USB, local files, network sockets or background processing. Choose a host according to the job rather than assuming that a visible feature is available everywhere.

## Connection and feature comparison

| Capability | Desktop | Android |
| --- | --- | --- |
| Serial connection | OS serial port | Compatible USB CDC ACM with permission |
| UDP listener | Supported | Supported |
| Controller parameters and routing | Parameters and Routing | Parameters and Routing |
| Virtual RC transmission | Native host feature | Native host feature |
| RC/PWM monitors | Native monitor tools | Native tools, touch layout |
| Map | Native map tools, offline support | Native map tools, offline support |
| Integrated firmware update | Windows only | No |
| MCP | Desktop only | No |
| Local preferences | Native settings store | Native settings store |

After connecting, check the relevant workspace for the controls you need. For example, confirm that **Parameters** lists the installed controller's settings and that **Routing** loads its route table.

## Desktop: the main workshop environment

You can build the desktop app from source on Windows, macOS (OS X), and Linux. It supports serial and UDP, native file selection, local settings, offline map tools and the optional MCP interface. Windows also provides the integrated STM32 USB DFU update workflow. A desktop app on another operating system does not acquire the Windows updater simply because the remaining application features are present.

Use the desktop for backups, deliberate route changes, firmware-dependent diagnostic work and recording configuration evidence. A native connection can still fail or lose its heartbeat; Ready is not a substitute for checking physical equipment.

## Android: a portable instrument and configuration tool

Android can listen for UDP MAVLink or communicate with a compatible USB CDC ACM device. A physical USB connection needs a suitable cable and host capability, plus the Android permission grant. If permission is refused or lost after reconnecting, select the device again through the supported connection workflow.

Touch layouts can present the same underlying settings through a different navigation control. Use the actual labels in the app rather than expecting every desktop panel to occupy the same screen location. Native preferences and the controller's parameters remain separate. Export both before replacing or reinstalling the device when possible.

## Move between hosts without changing the model

Switching from desktop to tablet does not itself require changing the vessel configuration. Disconnect the first configuration session, establish the second one and check its vehicle identity and confirmed parameters. Restore compatible local preferences only where needed. Avoid running multiple editors that could make overlapping configuration writes to the same controller. Save your changes and verify readback before moving to another host.

## Related chapters

- [Connect to your boat]({{ '/getting-started/' | relative_url }})
- [Settings]({{ '/app/settings/' | relative_url }})
- [Update the controller]({{ '/manual/updates/' | relative_url }})
- [Save your setup]({{ '/manual/save-your-setup/' | relative_url }})
