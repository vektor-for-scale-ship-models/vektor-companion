---
title: Find a fault
description: Trace a problem through power, communication, routing, components and physical equipment.
permalink: /manual/faults/
---

A fault is easier to find when you know where the expected behaviour stops. On a Vektor vessel a receiver, the Router, a propulsion component and the final output are separate stages. Changing the calibration of a servo will not fix a missing receiver signal, and replacing a receiver will not fix an unapplied route.

This chapter provides a method for investigating a problem without changing several unrelated settings. It is suitable for a new build that has never worked and an established model that has developed a fault after a change, transport or a sailing session.

## Make the model safe first

Recover the boat if control is uncertain. At the workbench, isolate propulsion and any mechanisms that could move unexpectedly. Support moving equipment and remove propellers or disconnect motor power as appropriate to the installation. Keep the controller and receiver powered only if their electrical condition is safe and measurements are required. If a battery, connector or component is hot, damaged or smells abnormal, disconnect power safely before continuing.

{% capture box_content %}
Disconnecting the MAVLink link, switching configuration lock on, closing the Dashboard or losing telemetry does not establish that physical outputs have stopped. Use the independent means of stopping or isolating the equipment provided by your installation.
{% endcapture %}
{% include admonition.html type="danger" title="Do not use the app as the only means of stopping a mechanism" body=box_content %}

## Preserve the starting point

Write down what you expected, what happened, when it began and which changes preceded it. Record the controller board, firmware image filename, app platform and connection method. If the session is healthy, export the current controller parameters and local preferences. A configuration that contains a fault is still valuable evidence: it shows the state in which the problem occurred.

Avoid reloading a preset, resetting the controller or updating firmware simply because a symptom appears. Those actions can change several variables at once and remove evidence. Save the original logs and note the relevant time in the session. See [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }}) for a suggested record.

## Follow the signal

Start at the first stage that can be observed independently, and move downstream only after confirming it. For direct control, there may be no intermediate propulsion component. For a VSP or azipod installation, check both the routes into the component and the routes out of it.

| Stage | What to establish | Where to investigate |
| --- | --- | --- |
| Supply | The receiver, controller and equipment have suitable power. | Measure voltage at the equipment. Compare it with fresh **Hardware → Energy** readings when available. |
| Communication | The correct vehicle is identified and parameter synchronization is complete. | Connection status, Hardware → Overview, MAVLink. |
| Pilot input | The intended channel changes when its control moves. | Hardware → RC Input. |
| Applied input route | The confirmed destination is the component you intend. | Routing and its device snapshot. |
| Component | The command is accepted and a plausible output is calculated. | Propulsion, Functions, Sequencer or navigation diagnostics. |
| Applied output route | The calculated output reaches the intended logical PWM destination. | Routing. |
| Output mapping | The reported pulse lies within the intended calibration. | Hardware → PWM Output. |
| Physical response | The attached equipment receives power and moves correctly. | Safe physical inspection and testing. |

{% capture box_content %}
Do not assume it is the failed part. A component that inhibits its output may be responding correctly to an invalid upstream input. A missing diagnostic report may indicate a disabled stream rather than a failed component.
{% endcapture %}
{% include admonition.html type="info" title="The first failed stage is your next investigation" body=box_content %}

## The controller will not connect

Distinguish a missing serial device, an open transport with no heartbeat and a heartbeat without a complete parameter snapshot. They are different problems.

| Symptom | Investigate | Expected result |
| --- | --- | --- |
| No USB device | Data cable, board power, OS driver, Android USB permission. | The intended port is available. |
| Device busy | Another ground station or a serial terminal using the port. | Only the intended app owns the connection. |
| UDP listener opens, no heartbeat | Sender address, destination port, network and bridge configuration. | Incoming HEARTBEAT from the intended system. |
| Serial transport opens, no heartbeat | Baud rate, UART role, wiring and board operating mode. | Correctly decoded MAVLink messages. |
| Heartbeat but no complete settings | Bidirectional communication, link quality and parameter responses. | A Ready session with a current parameter list. |
| Unexpected vehicle | Another sender or wrong endpoint. | Confirm system/component identity before editing. |

If a serial role was changed just before the fault, the controller may be working but no longer speaking MAVLink on that connector. The inherited `SERIAL1_PROTOCOL` and `SERIAL1_BAUD` entries describe the role and speed of a representative port; the correct port number depends on the board. Preserve another known configuration connection when making port changes. Follow the board's documented recovery procedure if no normal connection remains. Do not select another port by trial and write to an unidentified vehicle.

See [Connect to your boat]({{ '/getting-started/' | relative_url }}) and [Serial Ports]({{ '/app/hardware-serial/' | relative_url }}).

## A stick moves but nothing happens

First observe the actual receiver channel, not its alias or the drawing of the transmitter. If it does not change, investigate the transmitter model memory, receiver binding, receiver output protocol, wiring and the firmware port role. For a physical receiver, confirm the transmitter and receiver operate together without assuming the app is part of that radio link.

When the input is present, follow the confirmed route. An edited row with the desired endpoints is not evidence that the controller has accepted it. Read any Router warnings and resolve an incomplete route or conflicting destination. If an Apply failed, refresh the device snapshot before repeating the operation.

With component-mediated control, check its enable conditions, actual input pulses and output state. A thruster may wait for neutral, an azipod may inhibit thrust during alignment, and a governor may require shaft feedback. Do not remove these conditions to make a motor move. The dedicated component references explain the reported reasons.

Finally observe the output. A reported PWM pulse cannot establish that the servo has supply voltage, a common reference, an intact signal wire or a functioning linkage. If it is plausible, stop changing software settings and examine the installation safely. A wrong logical endpoint or a connector numbering mistake can make the correct pulse appear on the wrong equipment.

If all PWM signals disappear together, investigate receiver-loss detection as well as electrical supplies and controller status. The default response to detected receiver loss is to disable all PWM outputs, so adjusting individual routes or servo limits may not address the cause. Follow the [receiver-loss and recovery procedure]({{ '/manual/radio/' | relative_url }}#receiver-loss-and-failsafe-behaviour) before restoring normal operation.

### Worked example: a bow thruster that stopped responding

Suppose RC3 still changes from about 1000 to 2000 µs, but the bow thruster no longer runs. These are illustrative values, not calibration recommendations.

1. Check that the applied input route is RC3 to THRBOW.IN and that THRBOW.OUT reaches the intended PWM destination.
2. Check the thruster's reported state and reasons. A fresh waiting-for-neutral indication points towards the command and neutral configuration, not a defective motor.
3. With the equipment isolated, return the command to the configured neutral and verify that the state responds as expected. Check the component enable gate.
4. Observe the reported output and compare the logical neutral with the physical mapping and ESC stop requirement.
5. If the reported output is plausible but the equipment is unresponsive, investigate the ESC supply, signal wiring and equipment manufacturer's procedure.

Do not change both the thruster inversion and the physical PWM inversion together while investigating direction. Change one deliberate setting, record it, and verify the resulting response before proceeding.

## A value disappears or freezes

Telemetry is a report from the controller, not the control process itself. Check whether the session is Ready, whether other messages remain fresh and whether the specific report is enabled. For instance, `VRPM_TEL_HZ` controls RPM diagnostic transmission and `MP_TEL_HZ` controls the board measurement reports. A setting of zero can disable the corresponding reports without stopping the physical process.

The dedicated RPM and Energy pages expire readings after three seconds. Generic Dashboard Value tiles can retain an earlier registry value. Use the MAVLink inspector to verify the identity, receipt time and rate of the relevant stream. Compare against an independent measurement if the result matters to safety.

## Assistance or automation behaves unexpectedly

For unexpected navigation behavior, select Free and recover manual control. In DP, check **Requested mode**, **Reported state** and **Reasons**. If the calculation is valid but the drives do not respond, check thruster or VSP ownership and drive readiness before changing gains or rearming.

For sequences, confirm the stored revision, module and playback state, trigger wiring and lane output separately. A dirty editor may suppress the live playhead. Stopping a sequence may change the output to idle without a controlled return trajectory. Inspect the mechanism before restarting.

Use the detailed [navigation readiness guide]({{ '/manual/navigation-readiness/' | relative_url }}) or [sequence fault guide]({{ '/manual/sequence-troubleshooting/' | relative_url }}) rather than bypassing an interlock.

## Make one change and verify it

Record the confirmed value before editing. Explain the intended effect in one sentence, apply the change through the correct workspace, read the result, and complete any required reboot. Then repeat the same observation under equivalent safe conditions. If a change fails, compare actual current values before attempting to restore it. A write failure is not an automatic rollback.

{% capture check_content %}
- [ ] The model is safe and the original symptom is recorded.
- [ ] The expected controller and firmware have been identified.
- [ ] The original configuration and available evidence have been preserved.
- [ ] The signal path has been followed to the first unexpected observation.
- [ ] Changes have been made individually and confirmed.
- [ ] Manual operation and safe stop have been tested again before use.
{% endcapture %}
{% include checklist.html title="Fault isolation checklist" body=check_content %}

## Related chapters

- [Restore and recover a configuration]({{ '/manual/configuration-recovery/' | relative_url }})
- [Monitor vessel health]({{ '/manual/vessel-health/' | relative_url }})
- [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }})
- [Routing]({{ '/app/routing/' | relative_url }})
