---
title: Propulsion
description: Find the configuration and live diagnostic controls for the installed drives and thrusters.
permalink: /app/propulsion/
---

The Propulsion workspace brings together configuration and diagnostics for the equipment that moves the vessel. Use **Main Drives** for the selected main propulsion family and **Tunnel Thrusters** for the independent bow and stern components. These pages work with the controller's parameters and telemetry. They are not a substitute for the Routing workspace, which connects the inputs and calculated outputs to the installed equipment.

## Choose the reference for your equipment

| Reference | What it covers |
| --- | --- |
| [Azipods (AZI)]({{ '/app/propulsion-azipods/' | relative_url }}) | General, port and starboard tabs, visual calibration, saved and boot-active settings, live pod status |
| [Voith Schneider drives (VSP)]({{ '/app/propulsion-vsp/' | relative_url }}) | General, VSP 1 and VSP 2, rod travel, vector inputs, authority, Auto heading and Roll stabilization |
| [RPM governor]({{ '/app/propulsion-rpm/' | relative_url }}) | Shared VSP tuning, individual shaft status, target conversion and fault stop |
| [Tunnel Thrusters]({{ '/app/propulsion-thrusters/' | relative_url }}) | General, Bow and Stern, independent actuator settings and live diagnostic reasons |

These are documentation pages for groups of controls in the workspace, not additional app workspaces.

## Configuration and live status

When configuration editing is enabled, use the VSP, governor and thruster controls to write a value and verify its readback. For Azipod visual calibration use **Save calibration**. For a staged route use **Apply** in Routing.

{% capture callout %}
Do not assume that leaving a tab commits its edits, or that all propulsion edits wait for a global Apply. Read the corresponding reference before editing a connected controller. In particular, PWM mapping can take effect immediately, while AZI calibration and propulsion family changes can require a reboot.
{% endcapture %}
{% include admonition.html type="caution" title="The controls do not all use the same save procedure" body=callout %}

If a setting is absent, establish the firmware and the parameter snapshot first. Bundled metadata supplies descriptions but does not create missing controller parameters. Similarly, a reported command or authority flag is not an actuator position, physical thrust or proof of readiness. A dash or expired value must be interpreted as unknown rather than zero.

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

## Related manual chapters

Start with [Understanding propulsion and manoeuvring]({{ '/manual/propulsion-fundamentals/' | relative_url }}), then choose [Steer with azipods]({{ '/manual/azipods/' | relative_url }}), [Set up Voith Schneider drives]({{ '/manual/vsp/' | relative_url }}), [Regulate shaft RPM]({{ '/manual/rpm-governor/' | relative_url }}) or [Use bow and stern thrusters]({{ '/manual/thrusters/' | relative_url }}) for a practical commissioning procedure.
