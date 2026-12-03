---
title: Inherited parameters — Receiver
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/ardupilot-radio/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

{% capture context %}
These are inherited ArduPilot library descriptions from the bundled Rover reference. They are lookup information, not Vektor commissioning instructions. The catalog deliberately omits inherited defaults, advisory limits, units and enumerations because the library revision is not established. Aircraft, Rover and simulator references in the original descriptions may not apply. Check that the connected controller actually advertises the parameter, and use the Vektor procedure for the task.
{% endcapture %}
{% include admonition.html type="compatibility" title="Inherited does not mean active" body=context %}

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## RC input and overrides

Vektor routes raw receiver pulses. Inherited channel calibration, reversal and RC auxiliary options are not substitutes for Router, Functions or component configuration. See [Find your sticks and switches]({{ '/manual/radio/' | relative_url }}) and [Virtual RC]({{ '/manual/virtual-rc/' | relative_url }}).

100 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `RC[1–16]_DZ` | PWM dead zone in microseconds around trim or bottom Vektor routing consumes raw receiver pulses; this does not rescale the raw Router input. |
| `RC[1–16]_MAX` | RC maximum PWM pulse width in microseconds. Typically 1000 is lower limit, 1500 is neutral and 2000 is upper limit. Vektor routing consumes raw receiver pulses; this does not rescale the raw Router input. |
| `RC[1–16]_MIN` | RC minimum PWM pulse width in microseconds. Typically 1000 is lower limit, 1500 is neutral and 2000 is upper limit. Vektor routing consumes raw receiver pulses; this does not rescale the raw Router input. |
| `RC[1–16]_OPTION` | Inherited RC auxiliary-function setting. Vektor routes raw channel pulses to VFN slots for actions; configure those actions with VFNn_TYPE and RTn_SRC/DST. |
| `RC[1–16]_REVERSED` | Reverse channel input. Set to 0 for normal operation. Set to 1 to reverse this input channel. Vektor routing consumes raw receiver pulses; this does not rescale the raw Router input. |
| `RC[1–16]_TRIM` | RC trim (neutral) PWM pulse width in microseconds. Typically 1000 is lower limit, 1500 is neutral and 2000 is upper limit. Vektor routing consumes raw receiver pulses; this does not rescale the raw Router input. |
| `RC_FS_TIMEOUT` | RC failsafe will trigger this many seconds after loss of RC |
| `RC_OPTIONS` | RC input options |
| `RC_OVERRIDE_TIME` | Timeout after which RC overrides will no longer be used, and RC input will resume, 0 will disable RC overrides, -1 will never timeout, and continue using overrides until they are disabled |
| `RC_PROTOCOLS` | Bitmask of enabled RC protocols. Allows narrowing the protocol detection to only specific types of RC receivers which can avoid issues with incorrect detection. Set to 1 to enable all protocols. |

