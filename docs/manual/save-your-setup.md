---
title: Save your setup
description: Back up controller parameters and Vektor preferences, review changes and restore a known configuration safely.
permalink: /manual/save-your-setup/
---

A model ship can represent months of careful adjustment. Once you have found suitable steering limits, assigned the transmitter controls and calibrated the equipment, you should be able to return to that configuration without starting again from memory.

A backup is especially useful before installing new firmware, replacing the controller, changing propulsion settings or experimenting with the Router. Make another backup after a successful commissioning session so that you have a known working configuration as well as the original configuration.

## Understand what you are saving

There are two different kinds of configuration in Vektor. Although both can be exported as JSON files, they serve different purposes and are not interchangeable.

| Configuration | Examples | Where to back it up |
| --- | --- | --- |
| Controller parameters | Route endpoints, serial port roles, propulsion calibration, sensor settings and supported firmware-stored sequence parameters. | **Parameters → Save File...**. |
| Application settings | Theme, language, dashboard arrangements, workspace visibility, connection preferences and local layout preferences. | **Settings → General → Application settings → Export settings…** |
| Your installation records | Wiring, controller board, firmware release, mechanical neutral positions and commissioning observations. | Keep these separately alongside the exports. |

A parameter export is a snapshot of values received from the controller, not an image of its firmware. It does not contain every piece of runtime information, such as a navigation target or a current live sensor reading. Nor does it include local unsent edits. An app settings export is not a replacement for a parameter backup.

{% capture concept %}
A parameter is a named configuration value. For example, `MAIN_PROP_TYPE` selects the main propulsion family at boot, while `RT1_SRC` and `RT1_DST` define the first Router connection. The app supplies descriptions and sometimes a default, range or list of meanings. The value reported by your controller is the one you need to preserve for your particular vessel.
{% endcapture %}
{% include admonition.html type="info" title="Parameters describe the controller configuration" body=concept %}

## Back up the controller

1. Establish a Ready session with the correct controller. Verify its identity and firmware in **Hardware → Overview**.
2. Open **Parameters** and allow the list to synchronize. If necessary, select **Refresh** and wait for it to finish.
3. Check for pending changes or failed writes. Decide whether to finish or discard local edits before making your backup. The export contains the received snapshot, not an unsent draft.
4. Select **Save File...**. Choose a parameter text file (`.param` or `.txt`) or a JSON export (`.json`).
5. Store the file somewhere outside the app, using a name that identifies the model, date and purpose. Confirm that the file exists and is not empty.

The export uses the full received parameter snapshot, not only the group or search results currently displayed. Text exports contain parameter names and values. Vektor's JSON export also records parameter types and an export timestamp.

{% capture tip %}
Keep a dated baseline, for example `harbour-tug-before-routing.param`, and a separate `harbour-tug-commissioned.json`. Record the installed firmware release next to them. JSON is particularly convenient when you later want to compare and selectively restore values in Vektor.
{% endcapture %}
{% include admonition.html type="tip" title="Keep more than one known configuration" body=tip %}

## Back up your application preferences

Open **Settings → General → Application settings** and choose **Export settings…**. Save the JSON file alongside your controller backup, but give it a clearly different name.

This export preserves the local settings store. For native hosts, referenced custom vessel image assets that can be read by the application are included in the export. It is not a backup of all files on your computer, downloaded offline maps or the controller firmware. The current session's Changes history is not a durable configuration record.

## Understand how changes reach the controller

Vektor has several editing workflows. They do not all use the same Apply button.

| Editing area | Typical behaviour |
| --- | --- |
| Parameters table | Committing an ordinary editable value requests a write immediately and checks the result. A staged parameter draft can instead be written or reverted explicitly. |
| Routing | Changes remain local until Apply. |
| Vessel layout | Applying a connected layout requests the relevant propulsion parameter writes. Offline layout selection is local only. |
| Serial Ports | Review and apply the port changes, then reboot when required. |
| Sequencer | Use **Save to device** to store the local draft. Connected Start and turning on Playback power also save edits and activate the module. Apply trigger and output wiring separately in Routing. See [Save and operate sequences]({{ '/manual/sequence-playback/' | relative_url }}). |
| Settings | Preferences are local to the application. |

Use the controls of the relevant workspace and read its status before moving on. The **Pending changes** control opens a review of outstanding changes and provides links back to the affected areas. It is not a universal Save or Apply button for the entire vessel.

{% capture readback %}
A verified write means that the application has confirmed the value reported by the controller after writing. A failed or pending write is not a confirmed configuration change. Some parameters are also boot-latched, meaning the controller reads them when it starts. For those settings, even a successful write must be followed by the required restart before the new behaviour becomes active.

For example, `MAIN_PROP_TYPE` and `AZI_CONF` explicitly require a reboot in the bundled descriptions. Do not confuse reconnecting the app with restarting the firmware.
{% endcapture %}
{% include admonition.html type="info" title="Stored, confirmed and active are different" body=readback %}

## Restore a parameter backup

Restoring a parameter file is a configuration operation. It can change routing, output calibration, the propulsion family and even the port through which you communicate with the controller.

{% capture warning %}
Keep propulsion and moving mechanisms physically safe during a restore. Check that the backup belongs to the intended model and is suitable for the installed firmware. Export the current parameter snapshot before importing anything, even if you believe it is incorrect.

Do not import a complete file from a different vessel simply because the controller board is the same. Mechanical calibration, sensor offsets, connected equipment and supported parameters may differ.
{% endcapture %}
{% include admonition.html type="caution" title="Before restoring controller settings" body=warning %}

1. Connect the intended controller and wait for Ready. Unlock configuration editing if necessary.
2. Open **Parameters** and select **Load File...**. Choose the saved `.param`, `.txt` or `.json` file.
3. Review the proposed changes, matching values, skipped entries and metadata warnings.
4. For JSON, the comparison table shows current and file values and a difference. Deselect values you do not want to write. Entries with metadata warnings start deselected. Select **Apply selected** only after reviewing the remaining rows.
5. For a text file, the review presents a summary of the changed values and asks for confirmation of the proposed batch. If only some values are appropriate, cancel and use a deliberately prepared subset or a JSON comparison instead.
6. Wait for the import result. Inspect the numbers of applied, unchanged, skipped and failed values. Resolve failures rather than assuming that a partially successful import restored everything.
7. Complete any required reboot, reconnect, refresh the parameter list and check the relevant workspaces again.

The import uses the current controller's available parameters and MAVLink value types. Unknown, read-only or invalid entries can be skipped. Metadata range warnings are advisory, but should not be overridden casually. The controller's acceptance and readback are still checked. An import is a series of writes, not an atomic transaction: a failure does not roll back earlier successful changes.

{% capture recovery %}
If an import is interrupted, restore a stable connection first. Read the actual current values, identify which changes succeeded and compare them with your backup. Avoid immediately applying a second full import to an uncertain or degraded session.
{% endcapture %}
{% include admonition.html type="tip" title="Recover from a partial import" body=recovery %}

## Restore application settings

Open **Settings → General → Application settings → Import settings…** and select a Vektor application settings export. This replaces the local preference store. After a successful import, restart the native application or reload Vektor Companion in the browser to apply all restored preferences.

Check the connection endpoint, dashboard arrangement, workspace visibility and configuration lock preferences before returning to work. Importing local preferences does not restore the controller's parameter values. If you also need to restore those, use the Parameters workflow separately.

## Use the change history during commissioning

In **Settings → History**, select **Enable Changes history** if you want to inspect changes during the current session. The log shows the time, area, item, previous and new values and result. It is useful when comparing several adjustments or identifying a failed write.

The history is session-only and is cleared when Vektor closes. Keep your own commissioning notes for adjustments you need to reproduce later. A successful configuration backup remains the more useful long-term record.

## Verify the restored setup

{% capture checks %}
- The backup belongs to the intended vessel and firmware.
- Controller parameters and application preferences were restored separately.
- No unexpected skipped or failed parameter writes remain unresolved.
- Required firmware reboots are complete.
- Routes, receiver channels, calibration and output stop positions match the installation.
- Actual mechanical movement and safe operation have been checked again at the bench.
- A new dated backup records the verified configuration.
{% endcapture %}
{% include checklist.html title="Restoration checklist" body=checks %}

For the detailed table controls and metadata, see [Parameters]({{ '/app/parameters/' | relative_url }}). For local preferences, see [Settings]({{ '/app/settings/' | relative_url }}). Return to [Check your boat]({{ '/manual/meet-your-boat/' | relative_url }}) after substantial configuration changes.

## Further recovery guidance

- [Restore and recover a configuration]({{ '/manual/configuration-recovery/' | relative_url }})
- [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }})
