---
title: Collect diagnostic evidence
description: Preserve enough context to reproduce a fault and compare the controller before and after a repair.
permalink: /manual/diagnostic-evidence/
---

A useful fault report explains what happened, under which conditions and what the controller actually reported. A photograph of a single number or a list of settings without the controller and connection details often leaves the important questions unanswered. This chapter explains how to preserve evidence using the instruments already available in Vektor.

## Record the incident

If the model behaves unexpectedly on the water, recover it safely first. Do not continue a trial just to obtain a better diagnostic trace. At the bench, record the symptom in plain language. Note whether it occurs at power-up, after a mode change, after an Apply, only under load or only after communication has been interrupted.

Use the following record as a starting point. Values and times should come from your own observations.

| Record | Example of useful detail |
| --- | --- |
| Model and equipment | Hull, drive arrangement, controller board, receiver and affected actuator. |
| Software identity | Application details from About and controller details from Hardware → Overview. Include the firmware image filename if known. |
| Connection | Host, serial or UDP, vehicle system/component IDs, connection state. |
| Expected behaviour | The bow thruster should remain stopped with its stick centred. |
| Observed behaviour | Output remained active after returning the stick to centre. |
| Preconditions | Manual mode, propulsion configuration, relevant routes, supply condition. |
| Timing | Local time of observation, whether the reading was fresh, and order of events. |
| Changes | Last adjustment, update, connection change or wiring change. |

Avoid presenting an example symptom as a measured result. If you did not observe a field or do not know the installed firmware image, mark it unknown.

## Capture the configuration

Export the controller's complete received parameter snapshot and the application settings separately. If a route or other setting was only a draft, record the pending state as well. A parameter export records the confirmed received snapshot, not an unsent local change. Include the relevant actual endpoints, not just aliases. Keep a copy of the pre-fault baseline if available so changes can be compared.

## Preserve live observations

Hardware → Status Text shows recent received status messages; copy the relevant text and record its timing. The current view retains up to 100 messages. Older entries can disappear as new messages arrive. Settings → History can show changes made in the current app session when enabled, but is not persistent after the app closes.

Hardware → MAVLink provides incoming message inspection, pinned history, decoded fields, raw packet information and bounded export. Select the stream belonging to the intended system and component. Record the specific message or named value, receipt time and rate. A verified packet checksum does not establish that the sender is the intended vehicle or that the sensor measurement is correct.

The inspector retains up to 40 packets per stream and up to 512 streams. It is not a complete flight or voyage recorder. RPM trend history is similarly bounded to 30 seconds and 1,600 samples per series. Preserve a relevant observation before it ages out, rather than expecting to reconstruct an entire sailing session later.

{% capture box_content %}
RPM, voltage, navigation status and PWM may arrive at different times. Record their individual freshness and avoid claiming that a set of displayed values represents a simultaneous measurement. An expired value must remain unknown rather than being replaced with zero.
{% endcapture %}
{% include admonition.html type="note" title="Independently reported fields are not a synchronized recording" body=box_content %}

## Download controller logs

If the controller advertises MAVLink FTP capability, Hardware → Storage can request the Logs virtual path and download files the firmware exposes. Record the original path and save a separate local copy. Do not delete the original as part of evidence collection. If FTP is unavailable, consult the supported board and firmware logging procedure; the app cannot create a missing controller log retrospectively.

A controller log, the bounded MAVLink inspector capture and the app's Changes history are different evidence sources. A log file may need a separate compatible reader. This documentation does not assume all firmware builds log the same fields or expose a standard log directory.

## Prepare a reproducible report

Include a small number of safe reproduction steps, the expected and observed result, and the original evidence. If the fault happens only with motors loaded, describe the conditions without repeating a hazardous test. Identify any changes already attempted and whether they helped. Keep the report factual and distinguish an interpretation from a confirmed observation.

Before sharing exports, inspect them for network details, identifying information, coordinates and other data you do not want to disclose. Use copies for sharing so the original evidence remains intact. Do not post passwords or access credentials. If an AI client will inspect live data through MCP, use the same care with its conversation and data settings.

{% capture check_content %}
- [ ] App, firmware and board identity recorded.
- [ ] Expected and actual behaviour described.
- [ ] Relevant confirmed parameters and pending changes distinguished.
- [ ] Relevant message times and freshness recorded.
- [ ] Original logs or captures preserved where available.
- [ ] Shared copies reviewed for private information.
{% endcapture %}
{% include checklist.html title="Evidence checklist" body=check_content %}

## Related chapters

- [Hardware — Storage]({{ '/app/hardware-storage/' | relative_url }})
- [Hardware — MAVLink]({{ '/app/hardware-mavlink/' | relative_url }})
- [Find a fault]({{ '/manual/faults/' | relative_url }})
- [Use AI-assisted diagnostics]({{ '/manual/ai-assistance/' | relative_url }})
