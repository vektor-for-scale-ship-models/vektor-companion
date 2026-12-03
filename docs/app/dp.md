---
title: DP
description: Reference for the navigation workspace, map, diagnostics and controller demand.
permalink: /app/dp/
---

The DP workspace displays navigation status, position and heading, controller demand and raw GPS telemetry alongside a map. The map and telemetry are for monitoring. Select the navigation mode with your configured request source.

For commissioning and operating procedures, start with [Hold a heading or position]({{ '/manual/navigation/' | relative_url }}) and [Commission navigation assistance]({{ '/manual/navigation-commissioning/' | relative_url }}). The complete parameter and flag tables are in [Navigation parameters and diagnostics]({{ '/app/navigation-reference/' | relative_url }}).

For explanations of the parameters that affect the response, and cautious example starting ranges, see [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}).

## Workspace layout

The native application places the map beside a scrollable telemetry panel. Depending on the available width the panels can be rearranged. The Heading Hold card in Propulsion shares the same navigation authority model, so the state and reasons describe the same controller rather than a second independent heading controller.

## Navigation authority

| Field | Meaning |
| --- | --- |
| Requested mode | Latest valid readback of `VNAV_MODE`: Free, Heading or Full DP |
| Reported state | Supervisor status from `NAV_STATE` |
| Reasons | Decoded independent flags from `NAV_RBITS` |
| Heading calculation | Whether the firmware reports a valid heading calculation (`HDG_CALC`) |
| DP calculation | Whether the firmware reports a valid DP calculation (`DP_CALC`) |
| Diagnostic status | Waiting for firmware, waiting, live, stale or disabled diagnostic data |
| VSP allocator status | Separate coordinated VSP flag mask when advertised or received |

With coordinated VSP, look for **DP translation ownership confirmed** and the per-drive **DP** authority flags. **DP calculation: Valid** confirms that the controller computed a demand. The tunnel-thruster path can report that demand without sending translation commands.

## Diagnostic rate

When `DP_TEL_HZ` is discovered, **Diagnostic rate (Hz)** and **Apply rate** are available. Enter a whole number from 0 to 50. Apply rate requests a verified parameter write when configuration editing is permitted. Zero stops detailed diagnostic snapshots. The navigation supervisor has its own status stream, and VSP allocator telemetry is controlled separately by `VSP_TEL_HZ`.

For a limited MAVLink link, begin with a modest rate such as 2 Hz as recommended in the development guide. Watch the overall connection and other telemetry. The requested rate is not a guaranteed achieved update rate.

{% capture callout %}
Setting the diagnostic rate to zero hides detailed navigation values and clears the app target display. It does not write the master navigation enable or request Free. A missing telemetry reading must not be used as evidence that propulsion stopped.
{% endcapture %}
{% include admonition.html type="note" title="Diagnostics off is not navigation off" body=callout %}

## Map and navigation overlay

The map shows the vessel's fused absolute position, not the raw GPS marker. A valid position requires fresh global-position and estimator messages, absolute-position validity and no reported Position invalid reason. The target comes from a complete, valid firmware capture report. When available, the map draws its tolerance radius and heading.

| Native control | Effect |
| --- | --- |
| + / − | Zoom the map |
| Cache Area | Select an area for map tile caching |
| Manage Cache | Inspect and manage the local map cache |
| Center on vessel | Centre the view on the valid vessel position |
| Follow vessel | Keep the view following vessel position updates |
| Show XTD | Show the perpendicular offset to the target heading line |
| Show recent track | Display the fading history of valid vessel positions |

Caching is map preparation, not a navigation target or a mission area. Centre and Follow affect the view only. There is no map-click target selection in this workspace. The captured target is reported by the controller.

By default, the vessel indicator is blue and the target is gold. A line between them displays distance, and heading arrows indicate actual and target directions when fresh. In Settings → DP map display, the colors, line widths, zoom, track duration and sampling interval can be customized. The optional vessel miniature and live VSP display are presentation aids and do not alter the firmware geometry. The recent track defaults to 60 seconds with 0.5-second sampling; loss of valid vessel position clears it.

### Understanding XTD

Cross-track distance is the perpendicular distance to an infinite line through the target along the target heading. If a vessel is three metres ahead of the target and two metres to starboard along that reference, the XTD is two metres while the direct distance is about 3.6 metres. This helps distinguish lateral alignment from distance to the target. It is not an obstacle distance or a measure of adherence to a waypoint route.

<figure class="manual-figure">
  <a href="{{ '/assets/images/navigation/dp_mode_xtd.png' | relative_url }}"><img src="{{ '/assets/images/navigation/dp_mode_xtd.png' | relative_url }}" alt="A red arrow spans the gap between the vessel and the green target heading line, which passes through the target dot" width="1061" height="428" loading="lazy"></a>
  <figcaption>The red arrow illustrates what <strong>Show XTD</strong> measures. The green line follows the target heading, and the dashed line shows where the vessel is pointing. <a href="https://seaworks.io/usv/dp">Source</a></figcaption>
</figure>

## Position and heading

| Field | Units | Interpretation |
| --- | --- | --- |
| Vessel position (EKF) | Degrees | Fused latitude and longitude |
| Captured target | Degrees | Firmware-reported target position |
| Target radius | m | Configured `VNAV_DP_RADIUS`, not accuracy guarantee |
| Distance to target | m | Reported `DP_DIST` |
| Bearing to target | ° | Reported `DP_BRG` |
| North error | m | Earth-frame north error (`DP_ERR_N`) |
| East error | m | Earth-frame east error (`DP_ERR_E`) |
| Actual heading | ° | `HDG_ACT` |
| Target heading | ° | `HDG_TGT` |
| Heading error | ° | `HDG_ERR`, or wrapped target minus actual when the error field has never been received |

The map distance may use a geographic calculation from fresh vessel and target coordinates when a valid reported distance is absent. The numeric distance row reads the reported diagnostic, so the map and row can differ in availability.

## Controller demand

| Field | Units | Interpretation |
| --- | --- | --- |
| North velocity | m/s | Estimated northward motion (`DP_VN`) |
| East velocity | m/s | Estimated eastward motion (`DP_VE`) |
| Surge demand | % | Normalized forward/backward demand (`DP_CMD_X`) |
| Sway demand | % | Normalized sideways demand (`DP_CMD_Y`) |
| Yaw demand | % | Normalized heading correction (`HDG_CMD`) |
| Horizontal demand | % | Normalized magnitude (`DP_CMD_MAG`) |
| Demand bearing | ° | Reported `DP_CMD_BRG` |
| North demand (earth frame) | % | Normalized northward correction (`DP_CMD_N`) |
| East demand (earth frame) | % | Normalized eastward correction (`DP_CMD_E`) |

The app converts normalized scalar demands to percentages for display. A demand of 20% is not a throttle pulse, rotor RPM, measured force or guaranteed percentage of physical thrust. Allocation and actuator limits may reduce the published correction. The earth and vessel frame demands are different descriptions of the intended correction.

## GPS telemetry

Expand GPS telemetry to compare the receiver's fix, satellite count, raw latitude/longitude, altitude, ground speed, course, dilution of precision, accuracy estimates, yaw, rate and timestamp. These readings belong to the receiver stream. They do not replace the fused position shown above. See [GPS commissioning]({{ '/manual/gps/' | relative_url }}) and [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }}) for interpretation.

## Freshness and missing readings

| Reading | Current app lifetime |
| --- | --- |
| Requested mode | 3 seconds |
| Supervisor state / reason mask | 2 seconds independently |
| Fused position / estimator flags | 3 seconds each |
| Detailed diagnostics and captured target | max(2, 3 / max(1, requested diagnostic Hz)) seconds |
| VSP allocator | max(3, 3 / max(1, VSP telemetry Hz)) seconds |

At zero detailed diagnostic rate, the detailed data and target are unavailable; fused position can still be displayed if its own validity requirements are met. The target radius is a stored parameter, not a fresh sensor reading. Diagnostic status Live means recent diagnostic traffic arrived, not that every field is fresh. A dash means unavailable rather than a measured zero.

{% capture advanced %}
The target is reconstructed from four consecutive named float messages: `DP_TLAT_I`, `DP_TLAT_F`, `DP_TLON_I`, `DP_TLON_F`. Integer degree and signed fractional E7 parts are validated and assembled in order, within the accepted burst interval. Invalid values or out-of-order parts cannot create a new valid target. Reported Free and estimator reset clear captured diagnostics at the corresponding message boundary. The app does not combine unrelated fragments into an apparently precise coordinate.
{% endcapture %}
{% include details.html title="Advanced: target coordinate assembly" body=advanced %}

## Troubleshooting

| Observation | Check |
| --- | --- |
| Waiting for navigation data | Connection readiness and discovered parameters or diagnostic messages |
| Mode readback stale | Parameter readback and link freshness |
| Map without vessel | Absolute EKF position, estimator flags, position-invalid reason and message age |
| Vessel visible but no target | Diagnostic rate, capture, target validity and message delivery |
| Demand visible but no movement | Check **Reasons** and drive readiness. With coordinated VSP in Full DP, look for **DP translation ownership confirmed**. |
| XTD not shown | Fresh vessel and target coordinates, target heading and Show XTD selection |
| Track disappears | Position validity and configured track duration |

Continue with [Navigation parameters and diagnostics]({{ '/app/navigation-reference/' | relative_url }}) for the detailed controller reference.
