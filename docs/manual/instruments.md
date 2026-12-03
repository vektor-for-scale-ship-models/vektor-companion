---
title: Read your instruments
description: Choose meaningful readings and arrange an operational Dashboard.
permalink: /manual/instruments/
---

The most useful instruments are the ones that help you decide what to do next. During a sailing session you may want to glance at battery voltage, shaft speed and navigation state without leaving the vessel unattended for long periods. During commissioning you may instead need individual receiver channels, output pulses and detailed diagnostic messages.

Vektor separates those jobs. The Dashboard is a configurable overview, while Hardware contains the more detailed readings and configuration tools. The DP and Propulsion workspaces show information specific to navigation and the installed drives.

## Choose readings for the job

| Situation | Useful readings | Why they matter |
| --- | --- | --- |
| Ordinary sailing | Battery voltage, link state, RPM, heading | Observe energy reserve and whether the boat responds normally. |
| Workbench test | RC inputs, PWM outputs, component demand | Follow a command from the transmitter through the Router to the equipment. |
| Assisted manoeuvring | Effective navigation state, ownership, heading and position error | Establish whether assistance has actually been accepted. |
| Investigating an intermittent fault | Actual message rates, last receipt, status text, sensor trends | Separate an equipment fault from a missing report. |

Do not try to display every available reading at once. A large number of rapidly changing values makes an important change harder to notice. Keep a second layout for diagnosis rather than crowding the sailing layout.

## Arrange a sailing layout

1. Open **Settings → Dashboard** and enable **Show Dashboard in main navigation** if the page is not visible. It is disabled at first start.
2. Open Dashboard. Choose the Overview layout or duplicate an existing layout to create one for your boat.
3. Select **Customize dashboard**. Keep the vessel overview and the few readings you need most often. Add Value tiles for the individual sources you want to monitor.
4. Arrange the tiles so the most important readings are visible without scrolling. Give detailed channel tables or vessel graphics more space only when you need it.
5. Select **Done** to keep the arrangement. Cancel, or leaving Settings without completing the edit, discards the layout draft.
6. Connect the controller and compare the selected values with the corresponding Hardware or Propulsion pages. Check their units and confirm that the values change as expected.

{% capture callout %}
Duplicate your sailing layout and name it Workbench. Add RC Input, PWM Output, system information and the detailed propulsion values there. This keeps the familiar operational layout intact.
{% endcapture %}
{% include admonition.html type="tip" title="A second layout for the workshop" body=callout %}

## Interpret the display rather than just the number

A shaft reading of 600 rpm means ten measured revolutions per second. It says nothing about thrust without knowing the propeller and the water conditions. A PWM value of 1600 µs is an electrical command, not a measured servo position. A heading of 270° describes a direction, not a direction of travel. These readings belong to different stages of the system.

Watch for trends as well as instantaneous values. A falling battery voltage under load that recovers when the motor stops may indicate voltage sag. If one shaft repeatedly slows while the other is steady, compare their commanded speeds, measured feedback, drive loads and power supplies before adjusting a governor. A temporary reduction in the displayed message rate can instead indicate a congested telemetry link.

{% capture callout %}
The generic Value tile can retain its last decoded MAVLink reading. It does not impose its own age limit on every source. Compare it with the dedicated Hardware page or the MAVLink inspector, especially after changing a telemetry rate or losing communication. A dash, a valid zero and an old number have different meanings.
{% endcapture %}
{% include admonition.html type="caution" title="A displayed value is not necessarily fresh" body=callout %}

## Watch the boat, not only the screen

Keep visual contact with the vessel. Do not rely on the Dashboard as an alarm system, battery protection circuit or emergency stop. Check that the normal transmitter controls remain available and that you know how to stop the equipment safely without using the app. A shore-side telemetry interruption does not by itself establish the state of the receiver or the physical propulsion system.

If a reading becomes implausible, return to a safe manual operating condition if possible and investigate at the workbench. Avoid trying to diagnose a complex fault while continuing an assisted manoeuvre.

{% capture checks %}
- [ ] The operational layout displays only useful readings.
- [ ] Values and units agree with their dedicated Hardware pages.
- [ ] Telemetry remains readable at the intended operating distance.
- [ ] The transmitter and independent means of stopping the model have been checked.
{% endcapture %}
{% include checklist.html title="Before leaving the workshop" body=checks %}

## Related chapters

- [Dashboard reference]({{ '/app/dashboard/' | relative_url }})
- [Understand telemetry]({{ '/manual/telemetry-basics/' | relative_url }})
- [Monitor vessel health]({{ '/manual/vessel-health/' | relative_url }})
