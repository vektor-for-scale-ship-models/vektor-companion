---
title: Vektor parameters — Navigation
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/vektor-navigation/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

Catalog values are not live controller values or recommended tuning settings. **Not supplied** means that the catalog has no default for that field. Reserved and deprecated entries are identified; do not tune them as working features. Availability and valid combinations depend on the installed firmware.

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Navigation

These settings cover enable gates, capture, controller gains, allocation and reserved fields. Many defaults leave control unconfigured. For practical starting ranges and a staged tuning process, read [Tune Heading Hold and Dynamic Positioning]({{ '/manual/navigation-tuning/' | relative_url }}).

48 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `VNAV_ALLOC_W_YAW` | **Reserved.** Yaw control importance weighting | Default: 1 |
| `VNAV_AL_MAX_SRG` | Maximum requested forward force | Default: 0 |
| `VNAV_AL_MAX_SWAY` | Maximum requested sideways force | Default: 0 |
| `VNAV_AL_MAX_YAW` | Maximum requested yaw moment | Default: 0 |
| `VNAV_AL_SURGE_SL` | **Reserved.** Maximum surge command change rate | Default: 0 |
| `VNAV_AL_SWAY_SL` | **Reserved.** Maximum sway command change rate | Default: 0 |
| `VNAV_AL_W_SURGE` | **Reserved.** Surge control importance weighting | Default: 1 |
| `VNAV_AL_W_SWAY` | **Reserved.** Sway control importance weighting | Default: 1 |
| `VNAV_AL_YAW_SL` | **Reserved.** Maximum yaw command change rate | Default: 0 |
| `VNAV_DP_ACC_LIM` | Maximum acceleration command (m/s/s) | Default: 0; Unit: m/s/s |
| `VNAV_DP_CAP_HDG` | A transition from 0 to nonzero requests capture of the current valid heading target shared with Heading mode. Return to 0 before requesting another capture. | Default: 0; Values: 0:Idle,1:Request capture |
| `VNAV_DP_CAP_POS` | A transition from 0 to nonzero requests a new DP position target. Capture waits for valid position and velocity and enabled DP. Return to 0 before requesting another capture. | Default: 0; Values: 0:Idle,1:Request capture |
| `VNAV_DP_ENABLE` | Enables DP position and velocity control when DP is requested. Requires valid heading, position, velocity and captured targets; coordinated VSP translation also requires VNAV_VSP_EN and confirmed ownership. | Default: 0; Values: 0:Disabled,1:Enabled |
| `VNAV_DP_MAX_SPD` | Maximum DP correction speed (m/s) | Default: 0; Unit: m/s |
| `VNAV_DP_POS_FILT` | **Reserved.** GPS position low-pass filter frequency (Hz) | Default: 0 |
| `VNAV_DP_POS_KP` | Position error to velocity command gain | Default: 0 |
| `VNAV_DP_RADIUS` | Position tolerance before considered stable (m) | Default: 0; Unit: m |
| `VNAV_DP_VEL_FILT` | Velocity estimate filter frequency (Hz) | Default: 0; Unit: Hz |
| `VNAV_DP_VEL_KI` | **Reserved.** Velocity integral correction gain | Default: 0 |
| `VNAV_DP_VEL_KP` | Velocity tracking gain | Default: 0 |
| `VNAV_DP_YAW_PRI` | **Reserved.** Priority of heading vs translation (0-100%) | Default: 100; Range: 0 100 |
| `VNAV_ENABLE` | Master enable for navigation calculations and automatic authority. Heading and DP have separate enables; valid sensors, neutral controls and confirmed actuator ownership are also required. | Default: 0; Values: 0:Disabled,1:Enabled |
| `VNAV_FAIL_MODE` | **Reserved.** Action after navigation failure | Default: 0 |
| `VNAV_GPS_TIMEOUT` | **Reserved.** Time without GPS before leaving DP (s) | Default: 0 |
| `VNAV_HDG_CAPTURE` | A transition from 0 to nonzero requests capture of the current valid heading target. Return to 0 before requesting another capture. Heading mode also captures a target on entry. | Default: 0; Values: 0:Idle,1:Request capture |
| `VNAV_HDG_DBAND` | Absolute heading-error interval in degrees in which proportional correction is zero. Outside it the full heading error is used. Yaw-rate damping remains active. | Default: 0; Unit: deg |
| `VNAV_HDG_ENABLE` | Enables the shared heading controller for Heading and DP requests. Requires VNAV_ENABLE and the effective VFN heading gate; propulsion is published only after actuator readiness and ownership checks. | Default: 0; Values: 0:Disabled,1:Enabled |
| `VNAV_HDG_KD` | Yaw-rate damping subtracted from heading demand per degree/second of earth-frame yaw rate. Must be nonnegative; remains active inside the heading error deadband. | Default: 0 |
| `VNAV_HDG_KI` | **Reserved.** Heading integral correction gain | Default: 0 |
| `VNAV_HDG_KP` | Normalized yaw demand per degree of heading error outside HDG_DBAND. Must be positive for valid heading control; total demand is clamped by HDG_MAX_YAW. | Default: 0 |
| `VNAV_HDG_MAX_YAW` | Heading demand limit as a percentage of normalized yaw effort, greater than 0 and at most 100. The allocator and each participating actuator may impose tighter limits. | Default: 100; Unit: % |
| `VNAV_HDG_STK_RT` | **Reserved.** Heading target change rate from steering input (deg/s) | Default: 0 |
| `VNAV_HDG_TIMEOUT` | **Reserved.** Time without valid heading before leaving HH (s) | Default: 0 |
| `VNAV_LOG_ENABLE` | **Reserved.** Enable navigation debug logging | Default: 0; Values: 0:Disabled,1:Enabled |
| `VNAV_LOG_RATE` | **Reserved.** Navigation logging frequency (Hz) | Default: 0 |
| `VNAV_MAN_DBAND` | **Reserved.** Pilot input deadband (0-1) | Default: 0; Range: 0 1 |
| `VNAV_MAN_OVR` | Allows pilot stick motion to inhibit automatic navigation while outside the neutral interval. Coordinated VSP navigation always checks neutral inputs for safe authority acquisition. | Default: 1; Values: 0:Disabled,1:Enabled |
| `VNAV_MODE` | Requested navigation mode: 0 Free, 1 Heading Hold, 2 Dynamic Positioning. A configured VFN type 7 three-position NavMode switch owns this request in RAM. NAV_STATE reports actual supervisor status; a request alone does not establish actuator authority. | Default: 0; Values: 0:Free,1:Heading Hold,2:Full DP |
| `VNAV_OVR_MODE` | **Reserved.** Override behaviour | Default: 0; Values: 0:Full,1:Blend,2:Nudge |
| `VNAV_VSP1_F` | Port VSP force capacity at full normalized vector | Default: 0 |
| `VNAV_VSP1_X` | Port VSP forward position in metres | Default: 0 |
| `VNAV_VSP1_Y` | Port VSP transverse position in metres (negative) | Default: 0 |
| `VNAV_VSP2_F` | Starboard VSP force capacity at full normalized vector | Default: 0 |
| `VNAV_VSP2_X` | Starboard VSP forward position in metres | Default: 0 |
| `VNAV_VSP2_Y` | Starboard VSP transverse position in metres (positive) | Default: 0 |
| `VNAV_VSP_BOW_F` | AFT bow force capacity at heading maximum; zero excludes bow | Default: 0 |
| `VNAV_VSP_EN` | Enable coordinated VSP navigation (0 preserves tunnel-only heading hold) | Default: 0; Values: 0:Disabled,1:Enabled |
| `VNAV_VSP_RPM` | **Deprecated.** Deprecated compatibility setting. The current VSP allocator does not read this threshold; shaft RPM readiness comes from the governor and routed RPM input. | Default: 0; Unit: rpm |

## DP reporting

A diagnostic transmission rate does not change control gains or enable physical authority.

1 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `DP_TEL_HZ` | Requested MAVLink diagnostic rate. Zero stops diagnostic snapshots. Navigation supervisor status has its own transmission cadence. | Default: 0; Unit: Hz; Range: 0 50 |

