---
title: Dashboard
description: Build operational and diagnostic layouts from dedicated widgets and individual values.
permalink: /app/dashboard/
---

The Dashboard provides a customizable view of the vessel. It is intended for monitoring rather than replacing the dedicated configuration workspaces. Enable it in **Settings → Dashboard** with **Show Dashboard in main navigation**; it is disabled on first start.

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-dashboard.png' | relative_url }}"><img src="{{ '/assets/images/live-dashboard.png' | relative_url }}" alt="Dashboard with layout picker, Customize dashboard button and vessel, VSP and value tiles" width="1480" height="970" loading="lazy"></a>
  <figcaption>This customized Overview layout combines vessel and VSP tiles with a connection status and individual values.</figcaption>
</figure>

## Layouts and editing

The layout picker selects a saved arrangement. Overview and Diagnostics are the starter layouts. Use **Customize dashboard** to open the layout editor in Settings. You can duplicate a layout, rename it and edit its arrangement. Names must be unique and contain 1–48 characters. Layout preferences are stored by the application, not as vessel routing parameters.

The editor allows up to twelve tiles per layout. The arrangement uses a four-column logical grid. Most tiles occupy either 1 × 1 or 2 × 2 cells. The dedicated vessel tile has a rectangular 2 × 1 or 1 × 2 arrangement. Moving or resizing an ordinary tile does not silently push neighbouring tiles out of the way. Make room first if a larger tile will not fit.

Select a tile in the preview to change its options. The available options depend on the tile, including Status, Details and Live values. Use the arrangement controls to change placement and tile spacing. Select **Done** to save the editing draft. **Cancel** or leaving Settings discards the unfinished arrangement. **Restore starter arrangement** is useful when you want to begin again rather than rearrange every tile manually.

## Widget types

| Tile | Purpose |
| --- | --- |
| Vessel | Layout-specific visual overview of the hull and drives. It can be rotated for display. |
| VSP | Drive demand and VSP-specific readings; readout and unit options depend on the tile. |
| RC Input | Selected range of receiver channels. |
| PWM Output | Selected range of output channels. |
| Navigation | Navigation-related status and values. |
| System | Controller and system information. |
| Value | A single selected application or decoded MAVLink field. |

A vessel picture and drive arrows show a representation of reported data. They are not measurements of physical actuator geometry or force. A rotated vessel tile changes the presentation, not controller orientation or coordinate settings.

## Configure a Value tile

1. Add or select a Value tile in the editor.
2. Choose the source kind. Application values use a stable registry, while MAVLink sources are discovered from received packets.
3. Search for the desired source and select it. For MAVLink fields, distinguish messages by system ID, component ID and parameter or named-value key as applicable.
4. Enter a custom title if the default label is too long. Choose decimal precision or leave the original formatting.
5. Use a unit override only to change a label to a correct equivalent for the existing number. It does not convert the value. For example, relabelling a value in m/s as km/h does not multiply the number by 3.6.
6. Save the layout and compare the result with the original instrument.

{% capture callout %}
The generic MAVLink registry stores the latest decoded value with a receipt time, but the tile formatting code does not expire that value based on its age. A value can therefore remain visible when the corresponding stream stops. The generic MAVLink readings are reset on session reset; this is not the same as per-source freshness while connected. Use Hardware and MAVLink inspection to confirm current data.
{% endcapture %}
{% include admonition.html type="caution" title="Value tiles may retain the last report" body=callout %}

## Choose a useful layout

For sailing, choose a small number of prominent values and a vessel overview. For commissioning, use a separate layout with RC and PWM ranges and the component status. A tile's visibility affects only the display. Hiding a tile does not stop the associated telemetry stream, disable a drive, or remove a route. Likewise, adding a tile does not enable a missing stream.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Dashboard is absent | Enable the workspace in Settings. |
| Source is not listed | Connect and wait for the relevant MAVLink packet, or choose an application source. |
| A larger tile does not fit | Move neighbouring tiles or choose a smaller size. |
| Changes disappear | Complete the editor with Done. |
| Wrong units or decimal places | Check the selected field, unit override and formatting. |
| Number stays unchanged | Confirm packet arrival and age in the relevant Hardware page or inspector. |

## Related chapters

- [Read your instruments]({{ '/manual/instruments/' | relative_url }})
- [Settings]({{ '/app/settings/' | relative_url }})
- [MAVLink inspector]({{ '/app/hardware-mavlink/' | relative_url }})
