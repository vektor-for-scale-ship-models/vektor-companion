---
title: Settings
description: Customize the Vektor application, organize workspaces, manage connection preferences and back up local settings.
permalink: /app/settings/
---

The **Settings** workspace controls how Vektor looks, how you find its tools and how the application behaves. Use it to adapt the ground station to your workbench, tablet or preferred operating display. It is separate from the Parameters workspace, which contains the controller's firmware configuration.

Many settings affect only presentation. For example, changing the display of a PWM value does not change the electrical pulse sent to a servo. Other preferences influence app behaviour, such as automatic reconnection or Virtual RC controls. Treat those as operational choices even though they are not ordinary firmware parameters.

## Find a setting

Settings groups related preferences into categories. Select a category to see its sections, or use the search to find a setting by name or associated terms. Favorites and recently changed settings provide shortcuts to frequently used controls. The optional **Changed only** filter helps identify preferences that differ from their defaults. It is not the pending controller changes list.

If a setting is not visible, clear search and filters and check the relevant category. Some preferences are specific to a platform or display mode. The **Navigation** category can enable the optional Changed-only control in the Settings header.

## Settings categories

| Category | Main purpose |
| --- | --- |
| General | Language, configuration lock, guidance and application settings backup. |
| Appearance & layout | Theme, text size, density, windows, status bar and notifications. |
| Navigation | Workspace visibility, order, starting page and placement of interface elements. |
| Connection | Remembered endpoint and reconnect behaviour. |
| Workspaces | Dashboard, Router, function telemetry, parameter table, serial and sensor displays, and vessel visualization. |
| Maps & DP | Map appearance, native map layout and offline cache options, with platform-specific alternatives. |
| RC & PWM | Signal display and, where available, Virtual RC preferences. |
| History | Enable and inspect the session-only Changes history. |
| MCP | Desktop AI assistance setup and session control. |
| About | Application, platform and MAVLink information. |

The exact visible controls depend on your platform, enabled workspaces and selected display mode. Settings search resolves to the same preference as the category navigation.

## General and safety

The language preference changes the application interface. The available guidance options include context help, parameter hover hints and restarting the introductory tour. These are useful during commissioning, when the meaning of an unfamiliar setting matters more than fitting the largest number of instruments on screen.

### Configuration lock

**General → Safety** contains preferences for showing the configuration lock and starting with configuration locked. The lock prevents ordinary controller configuration editing while active. It is useful when using Vektor to monitor a commissioned model rather than adjust it.

{% capture lock %}
The configuration lock is an app editing safeguard, not an electrical safety switch or a controller arming control. Locking configuration does not isolate a motor or prevent the radio from commanding the vessel. Always secure equipment independently before working on it.
{% endcapture %}
{% include admonition.html type="caution" title="Configuration lock is not an emergency stop" body=lock %}

If the Parameters or specialist configuration controls are disabled, check both the configuration lock and the Ready state of the connected vehicle. When the control is visible, **Edit** means configuration is unlocked; select it to lock editing, or select **Locked** to unlock for the session. Vektor refuses to lock while there are pending changes. Disabling the preference that shows the lock also releases an active lock, so keep the control enabled if you rely on it to prevent accidental edits.

The exit warning preference provides an additional reminder when closing the application with an active connection or pending changes. Review outstanding changes in their own workspaces before ending a commissioning session.

## Appearance & layout

Choose the theme and accent preferences that work for your lighting conditions. The MFD (multi-function display) mode presents the application with an instrument-oriented interface. Standard light and dark themes offer their own accent choices. Text scaling, font family, interface density and compact page headers help adapt the available space to the screen.

| Preference area | When it is useful |
| --- | --- |
| Text scale and density | Make small labels easier to read on a tablet, or fit more information on a large desktop display. |
| Window and display preferences | Restore window arrangements or start fullscreen on desktop. |
| Status bar | Choose which connection, packet, heartbeat, protocol, system and parameter information remains visible. |
| Notifications | Adjust how notifications appear, how long they remain visible and whether important ones persist. |
| Reset layout | Recover the default UI layout when arrangements have become difficult to use. |

Retain enough connection and status information to recognise a degraded session. Hiding an indicator does not remove the condition it reports.

## Navigation

Use Navigation to control which workspaces appear, their order, the startup page, sidebar size and the placement of the navigation and connection bars. The MFD sidebar has additional mode-specific preferences.

For a dedicated operating display, you might prefer Dashboard as the starting page. For a workbench setup, retaining Vessel, Hardware, Routing, Propulsion and Parameters makes it easier to follow the configuration process. A workspace hidden by a preference can generally be enabled again here, subject to the platform and feature availability.

{% capture tip %}
If a manual refers to a workspace that is missing from your navigation, check the Navigation preferences before assuming your firmware lacks the feature. Conversely, enabling a workspace does not install firmware support for the functions it displays.
{% endcapture %}
{% include admonition.html type="tip" title="Recover a missing workspace" body=tip %}

## Connection

The connection preferences include remembering the last endpoint and automatically reconnecting after an unexpected disconnect. When automatic reconnection runs, it retries the same endpoint with increasing delay. Manual Disconnect, closing Vektor or disabling the preference cancels the retry.

Reconnection is not confirmation that the original configuration operation succeeded. After a lost session, wait for Ready and inspect the controller's actual values before continuing.

See [Connect to your boat]({{ '/getting-started/' | relative_url }}) for serial and UDP setup.

## Workspaces

This category collects local preferences for several application screens.

| Section | Purpose |
| --- | --- |
| Dashboard | Manage the arrangement and appearance of instrument tiles. The dashboard layout editor previews changes and commits the arrangement on Done. |
| Router | Adjust local graph and presentation preferences. This is separate from applying firmware routes in Routing. |
| Function telemetry | Configure local presentation of function information. Use the relevant firmware controls for device-side behaviour. |
| Parameter table | Choose displayed columns and their order, or reset column layout and widths. The Columns… action in Parameters offers quick access to the same layout. |
| Serial display | Adjust the way serial-port information is presented. Port protocol and baud changes belong in Hardware → Serial Ports. |
| IMU / attitude | Adjust sensor and attitude presentation. This is not sensor calibration. |
| VSP & vessel visualization | Customize how the propulsion arrangement and its indicators are displayed. |

### Vessel Layout Configurator

On native hosts, choose **Edit vessel layout…** under **Workspaces → VSP & vessel visualization**. The Vessel Layout Configurator lets you adapt the visual arrangement to your model. Choose a VSP layout (AFT, VWT or Ferry), select a VSP or thruster symbol, and use the inspector to adjust its position, size, rotation or opacity. You can also adjust the caption position, the hull image scale and offset, and the optional component visibility. Save layouts to retain the appearance, or cancel to abandon the edit.

{% capture visual %}
Positions in this editor are relative to the preview. Moving a marker, hiding an optional symbol or changing a hull picture does not change firmware parameters, output routing, installed equipment or the thrust geometry used for navigation. Use the Vessel and Propulsion workspaces for actual vessel configuration.
{% endcapture %}
{% include admonition.html type="info" title="Visualization is not physical geometry" body=visual %}

## Maps & DP

Map preferences affect the presentation and local map resources used by the navigation display. Native hosts provide offline map and cache management tools, including cache limits and supported map providers. This is useful at a pond where internet access may be unreliable.

Map appearance, display positioning and caching do not improve the controller's GPS accuracy or enable a navigation mode. See [Hold a heading or position]({{ '/manual/navigation/' | relative_url }}) for the distinction between navigation information and control.

## RC & PWM

Signal display settings affect how the received RC and reported output values are presented. The transmitter's channel assignment and the controller's physical output mapping remain separate. Use the Hardware monitors to identify and verify the actual values.

Virtual RC preferences configure the app's virtual transmitter. Virtual RC is not simply another visual preference: its input can represent control commands when the feature is active. Follow the [Virtual RC controller]({{ '/manual/virtual-rc/' | relative_url }}) chapter and keep propulsion safely isolated during setup.

## History

**Enable Changes history** adds a session-only log. Open **Changes history** to inspect recorded adjustments, including their time, area, item, previous value, new value and result. **Clear session history** removes the current log. Closing Vektor also clears it.

Use the history to help trace what changed while tuning or commissioning. It is not a permanent audit trail, automatic undo system or replacement for a parameter backup. **Changed only** in Settings refers to local preferences, not this history.

## MCP and About

The desktop MCP settings enable an optional interface for compatible AI clients to inspect Vektor information and prepare supported local drafts. MCP is session-controlled; staging a draft does not apply device changes. Review and apply changes yourself through the relevant Vektor workspace. The [MCP reference]({{ '/app/mcp/' | relative_url }}) covers client setup, exposed tools and staging limits. [Use AI-assisted diagnostics]({{ '/manual/ai-assistance/' | relative_url }}) explains the operator review workflow.

About reports application, platform and MAVLink information. Include this context when reporting a problem alongside the connected controller's firmware information from Hardware → Overview.

## Back up or restore settings

Open **General → Application settings** and choose **Export settings…** to save a JSON copy of the local preference store. Choose **Import settings…** to restore a compatible application settings export. Restart Vektor after importing to apply all restored preferences.

{% capture backup %}
Application settings and controller parameters are separate backups, even when both use JSON. Do not load an application settings export through Parameters. Use [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}) for the two-backup workflow and recovery checks.
{% endcapture %}
{% include admonition.html type="note" title="Keep both backups" body=backup %}
