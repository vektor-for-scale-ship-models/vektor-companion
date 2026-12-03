---
title: Navigation parameters and diagnostics
description: VNAV parameters and navigation supervisor, heading and VSP allocator flags.
permalink: /app/navigation-reference/
---

This page is the technical companion to [DP]({{ '/app/dp/' | relative_url }}). Use it when investigating a reported state, looking up a controller parameter or reviewing which navigation functionality the installed firmware advertises. For practical instructions, start with [the navigation manual]({{ '/manual/navigation/' | relative_url }}).

For practical gain selection, suggested starting ranges and the relationship between controller demand and allocation, use [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}). For the complete grouped catalog, see [Vektor parameters — Navigation]({{ '/app/parameters/vektor-navigation/' | relative_url }}).

## Editing and compatibility

Most VNAV settings are available through **Parameters** when the controller advertises them. The Auto heading tab of Propulsion exposes the coordinated VSP fields when discovered; the DP authority card exposes the separate diagnostic rate. Ordinary committed parameter edits request verified writes. A successful readback confirms a stored value, not that the configuration is sufficient for navigation or that it is safe to operate the drives.

The following tables use the bundled Vektor-specific metadata. Defaults are catalog values, not the current controller's readback or a recommended tuning profile. Where the catalog has no unit or range, none is invented. All navigation tuning and geometry changes should be prepared in Free with equipment safely stopped.

{% capture callout %}
For tunnel-thruster Heading Hold, check for **Heading assist** on the thruster page. For a coordinated AFT or VWT VSP pair, check `VNAV_VSP_EN` and the allocator ownership flags. See [which drives can make corrections]({{ '/manual/navigation/' | relative_url }}#check-which-drives-can-make-corrections).
{% endcapture %}
{% include admonition.html type="compatibility" title="Check which drives have automatic control" body=callout %}

## Master enables, mode and capture

| Parameter | Catalog default | Meaning and constraints |
| --- | --- | --- |
| `VNAV_ENABLE` | 0 | Master enable for navigation calculations and automatic authority. Heading and DP have separate enables; valid sensors, neutral controls and confirmed actuator ownership are also required. |
| `VNAV_MODE` | 0 | Requested navigation mode: 0 Free, 1 Heading Hold, 2 Dynamic Positioning. A configured VFN type 7 three-position NavMode switch owns this request in RAM. NAV_STATE reports actual supervisor status; a request alone does not establish actuator authority. |
| `VNAV_HDG_ENABLE` | 0 | Enables the shared heading controller for Heading and DP requests. Requires VNAV_ENABLE and the effective VFN heading gate; propulsion is published only after actuator readiness and ownership checks. |
| `VNAV_DP_ENABLE` | 0 | Enables DP position and velocity control when DP is requested. Requires valid heading, position, velocity and captured targets; coordinated VSP translation also requires VNAV_VSP_EN and confirmed ownership. |
| `VNAV_MAN_OVR` | 1 | Allows non-neutral pilot input to inhibit navigation. Leave enabled and verify stick intervention during commissioning. Coordinated VSP checks for neutral before taking control. |
| `VNAV_HDG_CAPTURE` | 0 | A transition from 0 to nonzero requests capture of the current valid heading target. Return to 0 before requesting another capture. Heading mode also captures a target on entry. |
| `VNAV_DP_CAP_HDG` | 0 | A transition from 0 to nonzero requests capture of the current valid heading target shared with Heading mode. Return to 0 before requesting another capture. |
| `VNAV_DP_CAP_POS` | 0 | A transition from 0 to nonzero requests a new DP position target. Capture waits for valid position and velocity and enabled DP. Return to 0 before requesting another capture. |

Capture fields request a new target on a zero-to-nonzero transition. Check the reported target after capture to see whether it updated. When action type 7 is active, the transmitter switch sets the requested mode in RAM. Use the switch to change modes. See [Functions]({{ '/app/functions/' | relative_url }}).

## Heading control

| Parameter | Catalog default | Meaning and constraints |
| --- | --- | --- |
| `VNAV_HDG_DBAND` | 0 deg | Absolute heading-error interval in degrees in which proportional correction is zero. Outside it the full heading error is used. Yaw-rate damping remains active. |
| `VNAV_HDG_KP` | 0 | Normalized yaw demand per degree of heading error outside HDG_DBAND. Must be positive for valid heading control; total demand is clamped by HDG_MAX_YAW. |
| `VNAV_HDG_KD` | 0 | Yaw-rate damping subtracted from heading demand per degree/second of earth-frame yaw rate. Must be nonnegative; remains active inside the heading error deadband. |
| `VNAV_HDG_MAX_YAW` | 100 % | Heading demand limit as a percentage of normalized yaw effort, greater than 0 and at most 100. The allocator and each participating actuator may impose tighter limits. |

The deadband suppresses proportional correction inside the interval, not damping. Outside the interval the full error is used. Damping reduces demand in proportion to angular rate. The heading demand cap is separate from the allocation moment cap and the maximum contribution of each actuator.

## Position and velocity control

| Parameter | Catalog default | Meaning and constraints |
| --- | --- | --- |
| `VNAV_DP_RADIUS` | 0 m | Position tolerance before considered stable (m) |
| `VNAV_DP_POS_KP` | 0 | Position error to velocity command gain |
| `VNAV_DP_MAX_SPD` | 0 m/s | Maximum DP correction speed (m/s) |
| `VNAV_DP_VEL_KP` | 0 | Velocity tracking gain |
| `VNAV_DP_VEL_FILT` | 0 Hz | Velocity estimate filter frequency (Hz) |
| `VNAV_DP_ACC_LIM` | 0 m/s/s | Maximum acceleration command (m/s/s) |

These are controller settings, not measured accuracy or achieved velocity. The documented DP calculation divides the limited acceleration vector by ACC_LIM to produce normalized demand; a lower positive ACC_LIM may increase the request at the same velocity error. See the [tuning guide]({{ '/manual/navigation-tuning/' | relative_url }}) before changing it. The practical interpretation is in [Understand Dynamic Positioning]({{ '/manual/dynamic-positioning/' | relative_url }}).

## Coordinated VSP allocation

| Parameter | Catalog default | Meaning and constraints |
| --- | --- | --- |
| `VNAV_VSP_EN` | 0 | Enable coordinated VSP navigation (0 preserves tunnel-only heading hold) |
| `VNAV_VSP1_X` | 0 | Port VSP forward position in metres |
| `VNAV_VSP1_Y` | 0 | Port VSP transverse position in metres (negative) |
| `VNAV_VSP2_X` | 0 | Starboard VSP forward position in metres |
| `VNAV_VSP2_Y` | 0 | Starboard VSP transverse position in metres (positive) |
| `VNAV_VSP1_F` | 0 | Port VSP force capacity at full normalized vector |
| `VNAV_VSP2_F` | 0 | Starboard VSP force capacity at full normalized vector |
| `VNAV_VSP_BOW_F` | 0 | AFT bow force capacity at heading maximum; zero excludes bow |
| `VNAV_AL_MAX_SRG` | 0 | Maximum requested forward force |
| `VNAV_AL_MAX_SWAY` | 0 | Maximum requested sideways force |
| `VNAV_AL_MAX_YAW` | 0 | Maximum requested yaw moment |

Use consistent relative force units and force-metres for the yaw moment. AFT requires negative X coordinates and can include bow capacity. VWT requires nonnegative X and zero bow capacity. Set all three demand limits above zero. Verify both vector modes, all four rod routes and rotor readiness, then check the allocator for geometry blockers.

The app may label `VNAV_VSP_RPM` **Minimum measured shaft RPM**. The parameter is deprecated. For current coordinated VSP readiness, check the governor status and routed RPM input on each drive.

## Telemetry controls

| Parameter | Catalog default | Meaning and constraints |
| --- | --- | --- |
| `DP_TEL_HZ` | 0 Hz | Requested MAVLink diagnostic rate. Zero stops diagnostic snapshots. Navigation supervisor status has its own transmission cadence. Catalog range: 0 50. |
| `VSP_TEL_HZ` | 5 Hz | Rate for each VSP named-value telemetry key. Zero disables it. Catalog range: 0 50. |

The supervisor stream is independent of the detailed DP rate. `VSP_AL_ST` is received independently of DP diagnostics. Reducing the requested stream rates reduces diagnostic traffic, not the controller's configured authority.

## Reserved fields

The catalog identifies the following VNAV fields as reserved. Their names describe intended or historical functions, but the available metadata does not establish operational support. Do not tune them as if they were implemented.

| Area | Reserved fields |
| --- | --- |
| Heading | `VNAV_HDG_KI`, `VNAV_HDG_STK_RT`, `VNAV_HDG_TIMEOUT` |
| DP | `VNAV_DP_POS_FILT`, `VNAV_DP_VEL_KI`, `VNAV_DP_YAW_PRI`, `VNAV_GPS_TIMEOUT` |
| Manual and failure | `VNAV_MAN_DBAND`, `VNAV_OVR_MODE`, `VNAV_FAIL_MODE` |
| Allocation | `VNAV_AL_SURGE_SL`, `VNAV_AL_SWAY_SL`, `VNAV_AL_YAW_SL`, `VNAV_AL_W_SURGE`, `VNAV_AL_W_SWAY`, `VNAV_ALLOC_W_YAW` |
| Logging | `VNAV_LOG_ENABLE`, `VNAV_LOG_RATE` |

## Supervisor state (`NAV_STATE`)

| Value | Display |
| --- | --- |
| 0 | Free |
| 1 | Heading Hold waiting |
| 2 | Heading Hold active |
| 3 | DP waiting |
| 4 | DP active |
| 5 | Fault |

An out-of-range or non-integer state is unavailable. The state expires after two seconds, independently of the reason mask. Active is a supervisor report and is not a measurement of output or motion.

## Supervisor reasons (`NAV_RBITS`)

The following independent bits are decoded from a finite integer mask in the range 0–65535. Several bits can be set at once. The UI lists their descriptions, not an ordered priority.

| Bit | Display | What to investigate |
| ---: | --- | --- |
| 0 | Navigation disabled | Master and mode enables; effective gate |
| 1 | Heading invalid | Heading source, compass and estimator |
| 2 | Position invalid | Absolute EKF position and GPS |
| 3 | Velocity invalid | Fused velocity and estimator health |
| 4 | RC input invalid | Actual input validity, receiver and routes |
| 5 | Pilot override | Centre the controls and check the reported input values. |
| 6 | Output ownership unavailable | Component readiness and output publication |
| 7 | Waiting for neutral controls | Raw routed neutral values |
| 8 | Target missing or invalid | Capture and required estimates |
| 9 | Estimator reset | Investigate reset; verify new valid estimates and target |
| 10 | Configuration invalid | Enabled path, control settings and geometry |
| 11 | Timing fault | Controller timing and applicable recovery procedure |
| 12 | Bow thruster unavailable | Configured bow, input/output and readiness |
| 13 | Stern thruster unavailable | Configured stern, input/output and readiness |
| 14 | Return to Free to rearm heading | Intentional Free and neutral recovery |
| 15 | VSP pair / RPM not ready | Both drive inputs, rod routes and rotor readiness |

A fresh mask of zero is None reported. An invalid or expired mask is unknown. The explanations in the final column are investigation starting points, not additional firmware fault conditions.

## VSP allocator status (`VSP_AL_ST`)

This independent 16-bit mask contains fourteen defined flags. Bits 14 and 15 are reserved and remain visible as unknown flags if set. The flags have different meanings: an unset readiness flag is not the same kind of observation as a set blocker.

| Bit | Display | Interpretation |
| ---: | --- | --- |
| 0 | Coordinated navigation selected | Coordinated path selected |
| 1 | Pair inputs and rod routes ready | Readiness prerequisite |
| 2 | Geometry and limits valid | Geometry prerequisite |
| 3 | Bow included | Optional bow participation |
| 4 | Demand saturated | Some demand exceeds available allocation capacity |
| 5 | Actuator slew limited | Actuator change rate has been limited |
| 6 | Heading ownership confirmed | Software heading publication accepted |
| 7 | DP translation ownership confirmed | Software DP translation publication accepted |
| 8 | Free / rearm required | Recovery required |
| 9 | Output rejected | Publication did not succeed |
| 10 | Coordinated neutral guard | Protective neutral condition |
| 11 | Pilot override detected | Operator input condition |
| 12 | Configured AFT bow unavailable | Required optional bow path unavailable |
| 13 | RPM gate not satisfied | Rotor readiness condition not satisfied |

The current UI marks active bits 8–13 as alerts and missing bits 1 or 2 as alerts when coordinated navigation is selected. Inactive ownership is neutral because a mode may not request it. Saturation and slew flags do not by themselves revoke ownership. Set, Clear and Unknown are distinct values. Zero VSP telemetry rate clears the status, and malformed or stale readings are not interpreted as zero.

## Individual VSP authority

The drive-specific `VSPn_AUTH` mask separately reports Manual (bit 0), AUTOHDG (bit 1), VRS (bit 2), GUARD (bit 3) and DP (bit 4). More than one flag may be set. A heading contribution can coexist with manual publication; a DP flag is not a measured force. Read the corresponding `VSPn_VST`, governor and PWM outputs when investigating actual drive behaviour. See [VSP reference]({{ '/app/propulsion-vsp/' | relative_url }}).

{% capture callout %}
The supervisor, allocator, component and PWM signals describe different stages of the command path. Even valid ownership and a changing PWM pulse cannot establish that the servo moved, the rotor is producing thrust or the vessel will hold position.
{% endcapture %}
{% include admonition.html type="info" title="Confirmed ownership does not prove physical movement" body=callout %}

## Calculation validity and freshness

`HDG_CALC` and `DP_CALC` report 1 for valid and 0 for invalid or inactive. A missing field is awaiting firmware data; an expired or unrecognized value is unavailable. Rate zero disables detailed calculation display. The app invalidates captured diagnostics at reported Free and estimator-reset boundaries to avoid reusing older target data. The current diagnostic lifetimes are listed in [DP]({{ '/app/dp/' | relative_url }}).

Use [navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}) to interpret these observations in context and [the commissioning procedure]({{ '/manual/navigation-commissioning/' | relative_url }}) to verify the complete installation.
