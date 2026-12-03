---
title: Parameters
description: Read and edit firmware parameters, understand metadata and verified writes, and review configuration imports.
permalink: /app/parameters/
---

The **Parameters** workspace gives you direct access to the named configuration values reported by your controller. It is useful for advanced configuration, checking the settings behind other workspaces and making backups. For ordinary setup, prefer the dedicated controls in Routing, Propulsion, Hardware and the other specialist workspaces when they expose the setting you need. Those controls can explain relationships between several parameters and validate the proposed configuration together.

For a complete grouped lookup, use the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}). It separates Vektor-specific settings from inherited ArduPilot library descriptions and explains repeated slots only once.

## Read and find parameters

Connect to the intended controller and wait for parameter synchronization. **Refresh** requests the parameter list again. The table contains the parameters advertised by the connected firmware, not a list of every parameter known to the app. A parameter that appears in a manual or bundled description may therefore be absent on your controller.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-parameters.png' | relative_url }}"><img src="{{ '/assets/images/live-parameters.png' | relative_url }}" alt="Parameters workspace with group filters, search controls, synced rows and 797 of 797 parameters loaded" width="1480" height="870" loading="lazy"></a>
  <figcaption>After synchronization, the Parameters workspace shows the received count and each row’s sync status. The count depends on the connected firmware.</figcaption>
</figure>

Use the group list to narrow the table by parameter family, or select **All Parameters** to search across the complete list. The search matches parameter identifiers, display names, descriptions and types. For example, searching `PWM1_` narrows the list to the first physical PWM output's settings; searching `invert` can find settings whose descriptions mention inversion.

Select the star in a row to mark it as a favorite. The **Favorites** filter displays only marked parameters, subject to the other active filters. Favorites help you return to frequently used settings without changing their values.

{% capture tip %}
If a parameter seems to be missing, clear the search, select All Parameters and turn off the Favorites filter before drawing conclusions about firmware support. Check that synchronization has finished and that you are connected to the expected controller.
{% endcapture %}
{% include admonition.html type="tip" title="When a search returns no results" body=tip %}

## Understand the table

Select **Columns…** to show or hide optional columns and rearrange their order. Column headers can also be dragged to change the order. The more detailed layout settings are available through Settings. The visible columns depend on your preferences.

| Column | Meaning |
| --- | --- |
| Name | The exact firmware identifier. Use it when looking up a setting or comparing configuration files. |
| Value | The editable presentation value. During a pending or failed change it may differ from the last confirmed controller value. |
| Type | The reported MAVLink parameter type, which determines how the value must be represented when transmitted. |
| Default | The bundled metadata's documented default, where available. It is not a reading from the controller. |
| Units | The unit supplied by metadata, such as microseconds or hertz. An empty field does not imply a particular unit. |
| Metadata range / values | The documented numeric limits or named choices, if known. |
| Meaning | A readable description of an enumerated value, where one is defined. |
| Level | The metadata's user level, such as Standard or Advanced. |
| Firmware | A metadata indicator (Active, Reserved or unavailable). It is not live actuator status or proof that a feature is enabled. |
| Status | The state of the edit or confirmed value. Inspect its detail if a write fails. |
| Description | The bundled explanation of the parameter, or an available fallback description. |

### Where the descriptions come from

Vektor includes descriptions from its own firmware parameter catalog and a reference catalog of inherited ArduPilot parameters. The Vektor-specific catalog takes precedence where both describe the same identifier. The catalogs are associated with particular source snapshots and are not an automatic download of documentation from the connected board.

Parameter descriptions are an important part of the manual because they establish units, documented defaults, dependencies and the intended effect of settings. However, the controller's actual advertised parameters determine what is available to edit. Some metadata may be reserved, inherited, deprecated or incomplete. An absent description or default should not be interpreted as a zero value.

Here are examples of how to interpret the descriptions in practice.

| Parameter | What the description establishes | Practical consequence |
| --- | --- | --- |
| `MAIN_PROP_TYPE` | 0 = VSP, 1 = Azipod; selection is made at boot. | A confirmed new value does not change the running family until reboot. |
| `AZI_CONF` | 0 = unspecified, 1 = AFT; boot-latched. | Choose the supported layout and restart after changing it. |
| `PWM1_MIN` | The physical pulse for a routed value of 1000 µs; metadata default 1000 µs, range 500–2500 µs. | Choose a mechanically safe output limit, not simply the widest available range. |
| `PWM1_MAX` | The physical pulse for a routed value of 2000 µs; metadata default 2000 µs, range 500–2500 µs. | The physical output endpoint can differ from the transmitter's endpoint. |
| `PWM1_INV` | 0 = normal, 1 = inverted. | Reverses the output mapping; verify the real direction under safe conditions. |
| `RT1_SRC` / `RT1_DST` | Source and destination endpoint codes; 0 disables the respective endpoint. | Both settings form one route. Use Routing to avoid conflicting assignments. |
| `RC1_MIN` / `RC1_MAX` | Inherited RC minimum/maximum descriptions explicitly state that raw Router input is not rescaled. | Changing ordinary RC calibration is not a replacement for checking actual raw channel values. |

{% capture router %}
The Router is where Vektor differs most from common ArduPilot workflows. Editing `RTn_SRC` and `RTn_DST` individually bypasses the route table's normal editing and review workflow. Prefer [Routing]({{ '/app/routing/' | relative_url }}) for these changes. The destination codes and supported endpoints depend on the firmware and must be considered together.
{% endcapture %}
{% include admonition.html type="note" title="Use specialist editors when available" body=router %}

## Change an individual value

{% capture safety %}
Parameter writes can alter the vessel's behaviour immediately, or at the next controller restart. Before changing routing, propulsion or output settings, isolate propulsion power where practical and secure moving equipment. Keep a backup of the current values.
{% endcapture %}
{% include admonition.html type="caution" title="A parameter edit can affect real equipment" body=safety %}

1. Check that the session is Ready and configuration editing is unlocked.
2. Locate the parameter and read its description, unit, current value and applicable limits. Use the specialist editor instead if it provides the required control.
3. Edit the Value cell and commit the edit. An ordinary committed table edit requests the device write immediately; there is no further global Apply step.
4. Observe the status until the write finishes. A confirmed value is shown after successful readback. A failed edit may retain the attempted value and a status explaining the problem.
5. For a setting that requires reboot, complete the restart under safe conditions and verify the resulting configuration again.

The selected draft controls **Write selected draft** and **Revert selected draft** are for outstanding local parameter edits, including drafts staged by the desktop MCP interface. Writing a draft requests the same verified device write. Reverting a draft restores the displayed value to the last confirmed value without sending that proposed change. It does not undo a write that has already succeeded.

### Understand validation and write results

A value must be representable using the parameter's actual MAVLink type. For example, an integer parameter cannot represent arbitrary fractional values. Metadata may additionally define a recommended range or allowed choices. If a value violates metadata guidance, the app may offer **Write anyway** after showing an override warning. The warning is advisory, but the wire-type checks and device verification still apply.

{% capture advanced %}
The firmware describes each parameter using a MAVLink parameter type. Vektor encodes the requested numeric value using that type and the applicable transport encoding, sends it to the selected controller and checks the value reported back. This distinguishes a confirmed write from a local edit or an unverified transmission. A correct readback proves the reported parameter value, not that the equipment is calibrated or that a boot-latched setting is active.
{% endcapture %}
{% include details.html title="Advanced: What a verified parameter write means" body=advanced %}

Do not override metadata warnings merely to make a value fit. If a setting is rejected, check the exact name, supported type, controller support and intended units. Read the status detail, correct the value or revert the draft.

## Import and export

**Save File...** exports the complete received parameter snapshot, independently of the visible filters. The file dialog offers text and JSON choices. Local unsent edits are excluded.

**Load File...** accepts `.param`, `.txt` and `.json` parameter files. It checks the entries against the current snapshot before presenting a review.

| Format | Review workflow |
| --- | --- |
| JSON | Comparison table with Current, JSON and Difference columns and per-row Apply checkboxes. Metadata warnings start deselected. |
| Parameter text | Summary of changes and warnings with a batch confirmation. Metadata overrides require the explicit override confirmation. |

The import reports changed, already matching and skipped values before writing. It then applies the selected or confirmed batch as a sequence of writes. Unsupported, read-only and invalid entries are skipped; a failure can leave other writes successfully applied. Do not treat the file as a complete restoration until the reported results and relevant workspaces have been checked.

For the full backup and recovery procedure, see [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}).

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No parameters visible | Wait for synchronization, clear filters and check the connection. |
| Table is read-only | The session must be Ready, configuration unlocked and the parameter editable. Some identifiers are intentionally read-only. |
| Value fails validation | Check numeric type, metadata range, enumeration and units. |
| Value remains pending or failed | Inspect the status detail; do not assume the attempted value reached the controller. |
| New value confirmed but behaviour unchanged | Check reboot requirements, routes, component dependencies and the actual hardware. |
| Imported file contains skipped entries | Check firmware compatibility, parameter names and reported types. |

Use [Vessel]({{ '/app/vessel/' | relative_url }}) for layout settings, [Routing]({{ '/app/routing/' | relative_url }}) for route assignments and [Settings]({{ '/app/settings/' | relative_url }}) for local app preferences.
