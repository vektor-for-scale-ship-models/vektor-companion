---
title: Vektor parameters — Propulsion
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/vektor-propulsion/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

Catalog values are not live controller values or recommended tuning settings. **Not supplied** means that the catalog has no default for that field. Reserved and deprecated entries are identified; do not tune them as working features. Availability and valid combinations depend on the installed firmware.

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Main propulsion

Select the installed propulsion family before commissioning the routes.

1 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `MAIN_PROP_TYPE` | Selects VSP or AZI at boot. Reboot the controller after changing this value. Tunnel thrusters are independent. | Default: 0; Values: 0:VSP,1:Azipod |

## Azipods

Azipod calibration describes the mechanism, steering limits and motor strategy; many values are read on reboot. See [Azipods]({{ '/app/propulsion-azipods/' | relative_url }}).

28 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `AZI[1–2]_ALIGN` | Maximum estimated steering error before the controller permits thrust. Reboot after changing this value. | Default: 5; Unit: deg; Range: 0 45 |
| `AZI[1–2]_ANG_MAX` | Mechanical angle at logical 2000 µs. The maximum must be above the minimum and travel must be less than 360°. Reboot after changing this value. | Default: 90; Unit: deg; Range: -360 360 |
| `AZI[1–2]_ANG_MIN` | Mechanical angle at logical 1000 µs. The minimum must be below the maximum and travel must be less than 360°. Reboot after changing this value. | Default: -90; Unit: deg; Range: -360 360 |
| `AZI[1–2]_DB` | Radial deadband around the joystick center. Reboot after changing this value. | Default: 25; Unit: µs; Range: 0 250 |
| `AZI1_ENABLE` | **Reserved.** Stored independent enable flag for the port pod. Reserved for configuration. | Default: 0; Values: 0:Disabled,1:Reserved enable |
| `AZI[1–2]_OFFSET` | Thrust direction at mechanical zero, clockwise from ahead. Reboot after changing this value. | Default: 0; Unit: deg; Range: -360 360 |
| `AZI[1–2]_RATE` | Conservative estimate of the servo travel rate under load. Reboot after changing this value. | Default: 90; Unit: deg/s; Range: 1 720 |
| `AZI[1–2]_REV` | Forward-only ESCs stop at logical 1000 µs and reversible ESCs stop at logical 1500 µs. Reboot after changing this value. | Default: 0; Values: 0:Forward-only,1:Reversible |
| `AZI[1–2]_REV_DLY` | Minimum time at neutral before applying opposite thrust. Reboot after changing this value. | Default: 500; Unit: ms; Range: 0 5000 |
| `AZI[1–2]_REV_HYST` | Extra steering cost when the motor changes direction. Reboot after changing this value. | Default: 15; Unit: deg; Range: 0 180 |
| `AZI[1–2]_REV_OPT` | When reverse is available, minimize steering travel or prefer forward when reachable. Reboot after changing this value. | Default: 1; Values: 0:Prefer forward,1:Minimize travel |
| `AZI[1–2]_SLEW` | Motor slew in normalized thrust units per second. The value must be greater than zero. Reboot after changing this value. | Default: 1; Unit: /s; Range: 0 100 |
| `AZI[1–2]_UNREACH` | Stop thrust when the demand is unreachable or project the demand onto the best reachable direction. Reboot after changing this value. | Default: 0; Values: 0:Stop,1:Project |
| `AZI2_ENABLE` | **Reserved.** Stored independent enable flag for the starboard pod. Reserved for configuration. | Default: 0; Values: 0:Disabled,1:Reserved enable |
| `AZI_CONF` | Selects the boot-latched AZI layout. AFT has two stern pods, AZI1 port and AZI2 starboard. Reboot after changing this value. | Default: 0; Values: 0:Unspecified,1:AFT |
| `AZI_TEL_HZ` | Rate for each installed azipod MAVLink named float. Zero disables diagnostics. Takes effect immediately. | Default: 5; Unit: Hz; Range: 0 10 |

## Voith Schneider drives

Rod travel, vector mode and installation geometry are separate from physical PWM calibration. See [Voith Schneider drives]({{ '/app/propulsion-vsp/' | relative_url }}).

26 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `VSP[1–2]_DIR` | 0 = CW, 1 = CCW viewed from above. Used for rod and thrust-vector mapping. | Default: 0; Values: 0:CW,1:CCW |
| `VSP[1–2]_LIM` | Radius of the circular rod-travel limiter in logical PWM microseconds. Maps each input axis from 1000..2000 to center +/- radius, then limits the combined X/Y displacement to this circle before final output scaling. | Default: 25 |
| `VSP[1–2]_MAP_ANG` | Local forward axis in degrees clockwise from the vessel bow. Used by shared vector mapper; distinct from legacy THR_ANG. | Default: 0; Unit: deg; Range: 0 359.99 |
| `VSP[1–2]_RS_ANG` | Added correction direction in the component POST-limiter X/Y plane. 0=positive X, 90=positive Y, 180=negative X, 270=negative Y. Not a compass bearing. Calibrate for physical port/starboard thrust including downstream output scaling/reversal. THR_ANG is not reapplied to this vector. | Default: 0; Unit: deg; Range: 0 359 |
| `VSP[1–2]_RS_MAX` | Maximum correction displacement divided by this drive's existing ring radius. Maneuvering priority and available travel can reduce it further. This is rod displacement, not measured thrust. Integer PWM quantizes coordinates to microseconds. | Default: 0.2; Range: 0 1 |
| `VSP[1–2]_RS_SIGN` | Sign of the roll moment produced by positive displacement along RS_ANG. Zero excludes this drive from stabilization. Two enabled drives must have opposite signs. This setting selects the drive; it never reverses the vector. | Default: 0; Values: -1:Negative roll effect,0:Unused,1:Positive roll effect |
| `VSP[1–2]_THR_ANG` | Legacy rod-coordinate angular correction in degrees, clamped to 0..359. Rotates the limited X/Y command about its configured center. MAP_ANG separately describes the installed drive direction for thrust-vector control. | Default: 0; Unit: deg; Range: 0 359 |
| `VSP[1–2]_VDB` | Half width of neutral interval around 1500 us for vector mode and safe transitions. | Default: 30; Unit: us; Range: 0 250 |
| `VSP[1–2]_VMODE` | 0 keeps legacy rod inputs. 1 maps IN1 forward/backward and IN2 port/starboard as manual thrust demand. Center both inputs after switching modes; VSP heading requires both drives in mode 1. | Default: 0; Values: 0:Legacy rods,1:Manual thrust vector |
| `VSP[1–2]_VSLEW` | Maximum normalized vector demand change per second; invalid or neutral demands stop immediately. | Default: 2; Unit: normalized/s; Range: 0.01 100 |
| `VSP[1–2]_X_C` | Logical X rod neutral pulse in microseconds. Center of the circular travel limiter; the X command spans this center +/- LIM before final PWM scaling. | Default: 1500 |
| `VSP[1–2]_Y_C` | Logical Y rod neutral pulse in microseconds. Center of the circular travel limiter; the Y command spans this center +/- LIM before final PWM scaling. | Default: 1500 |
| `VSP_CONF` | VSP vessel layout: 0 unspecified, 1 AFT, 2 VWT. VSP1 is port and VSP2 starboard. AFT places both drives aft; VWT places them toward the center or front. Used by coordinated allocation and geometry checks; individual rod mapping is configured separately. | Default: 0; Range: 0 10 |
| `VSP_TEL_HZ` | Rate for each VSP named-value telemetry key. Zero disables it. | Default: 5; Unit: Hz; Range: 0 50 |

## RPM governor

Check for `VRPM_ENABLE` on the connected controller. With the governor enabled, use the drive's live status to confirm it is regulating. See [RPM governor]({{ '/app/propulsion-rpm/' | relative_url }}).

10 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `VRPM_DB` | RPM tolerance above and below the target. Each governor holds its output pulse within this tolerance. | Default: 2; Unit: RPM; Range: 0 1000 |
| `VRPM_ENABLE` | Each VSP uses its routed RPM_IN in both modes. In governor mode, 1480 us and below commands motor off at 1000 us. At 1500 us the target is RPM_LOW and at 2000 us it is RPM_HIGH. | Default: 0; Values: 0:Passthrough,1:Governor |
| `VRPM_NEAR_RPM` | Absolute RPM error at which the slow slew rate applies. Must be greater than DB. The rate increases linearly to SLEW_FAST at twice this error. | Default: 50; Unit: RPM; Range: 1 60000 |
| `VRPM_RPM_HIGH` | Shaft RPM target at 2000 us. Set a value at least as high as RPM_LOW. | Default: 0; Unit: RPM; Range: 0 60000 |
| `VRPM_RPM_LOW` | Shaft RPM target at 1500 us. Set a positive value within the operating range of both shafts. Zero leaves the target range unconfigured. | Default: 0; Unit: RPM; Range: 0 60000 |
| `VRPM_SLEW_FAST` | Throttle pulse change in microseconds per second during regulation at RPM errors twice NEAR_RPM or larger. Must be at least SLEW_SLOW. | Default: 30; Range: 1 100 |
| `VRPM_SLEW_SLOW` | Throttle pulse change in microseconds per second at NEAR_RPM error. The rate decreases linearly to zero at the edge of the deadband. | Default: 10; Range: 1 100 |
| `VRPM_START_MAX` | Fixed startup pulse applied immediately while waiting for shaft RPM; held for up to VRPM_START_TMO seconds. Timeout requires lowering RPM_IN to 1480 us or below to rearm. | Default: 1200; Unit: us; Range: 1001 1500 |
| `VRPM_START_TMO` | Maximum wait for startup RPM feedback. | Default: 10; Unit: s; Range: 0.1 60 |
| `VRPM_TEL_HZ` | Rate for shaft RPM, magnet detection and VSP governor status. Zero disables transmission. | Default: 0; Unit: Hz; Range: 0 50 |

## Tunnel thrusters

Bow and stern are configured separately. The physical direction and neutral must be established on each actual installation. See [Tunnel Thrusters]({{ '/app/propulsion-thrusters/' | relative_url }}).

19 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `THR_BOW_DB`, `THR_STN_DB` | Manual neutral deadband around MID in microseconds. | Default: 30 |
| `THR_BOW_DST` | Positive longitudinal distance forward of the vessel center, in centimeters. Required for automatic yaw when HDG_EN is enabled. | Default: 0; Unit: cm; Range: 0 32767 |
| `THR_BOW_ENABLE`, `THR_STN_ENABLE` | Master enable. Disabled sends MID; enabling requires a valid neutral input. | Default: 0; Values: 0:Disabled,1:Enabled |
| `THR_BOW_HDG_EN`, `THR_STN_HDG_EN` | Participate in shared heading hold when enabled and neutral. Independent of VSPs. | Default: 0; Values: 0:Disabled,1:Enabled |
| `THR_BOW_HDG_MAX`, `THR_STN_HDG_MAX` | Symmetric travel fraction at unit heading demand. Must not exceed MAX. The navigation yaw allocator will limit the shared demand. | Default: 0.3 |
| `THR_BOW_HDG_SIGN`, `THR_STN_HDG_SIGN` | PWM direction for positive heading demand; calibrate for this installation. | Default: 1; Values: -1:Negative,1:Positive |
| `THR_BOW_MAX`, `THR_STN_MAX` | Maximum manual displacement as a fraction of symmetric travel around MID. | Default: 1 |
| `THR_BOW_MID` | Neutral and stop pulse for bow thruster, 1000..2000 us before final PWM scaling. | Default: 1500; Unit: us |
| `THR_BOW_SLEW`, `THR_STN_SLEW` | Manual slew in symmetric travel fractions per second. Also bounds automatic heading slew. | Default: 2 |
| `THR_STN_DST` | Positive longitudinal distance aft of the vessel center, in centimeters. Required for automatic yaw when HDG_EN is enabled. | Default: 0; Unit: cm; Range: 0 32767 |
| `THR_STN_MID` | Neutral and stop pulse for stern thruster, 1000..2000 us before final PWM scaling. | Default: 1500; Unit: us |
| `THR_TEL_HZ` | Rate for each thruster output named float. Zero disables it. | Default: 0; Unit: Hz; Range: 0 50 |

## Roll stabilization

Roll correction is not Heading Hold or DP. Its contribution changes available rod travel. See [VSP reference]({{ '/app/propulsion-vsp/' | relative_url }}).

11 catalog entries in this group.

| Parameter or family | Description | Catalog default and constraints |
| --- | --- | --- |
| `VRS_D` | Requested correction in ring radii per degree/second of bias-corrected body roll rate. Zero by default until the actuator effect sign has been established. | Default: 0; Range: 0 10 |
| `VRS_DB` | Start correcting above this absolute normalized PD demand. Release below half this value. Applied to demand, not angle, so rate damping works while crossing level. | Default: 0.02; Range: 0 0.5 |
| `VRS_ENABLE` | Enables additive fixed-vector roll bursts after each VSP ring limiter. Zero bypasses all VRS output changes and VRS telemetry. This application has no arming state. Configure drive angles/effect signs and tune gains before enabling. | Default: 0; Values: 0:Disabled,1:Enabled |
| `VRS_FILT_HZ` | First-order low-pass cutoff for body roll rate. Excess filtering adds phase delay; tune with the vessel roll period and actuator response. | Default: 2; Unit: Hz; Range: 0.1 20 |
| `VRS_MAN_LIM` | Maneuver command length divided by ring radius at which roll correction is fully suppressed. Available VRS authority fades linearly from full at neutral to zero at this threshold. | Default: 0.8; Range: 0.01 1 |
| `VRS_MODE` | Burst uses ON_MS/OFF_MS windows. Continuous tracks demand without burst/recovery timers, slews normal changes and removes wrong-sign corrections immediately. Live mode changes reset delivery and filter state. | Default: 0; Values: 0:Burst,1:Continuous |
| `VRS_OFF_MS` | Shared maneuver-only interval after every burst, including sign reversals. Also applies after enabling, configuration edits and recovery from invalid sensor/control input. | Default: 250; Unit: ms; Range: 20 10000 |
| `VRS_ON_MS` | Maximum correction window including amplitude ramps. Maneuvering remains active throughout. Demand loss or reversal ends the window early. No catch-up bursts are queued. | Default: 250; Unit: ms; Range: 20 10000 |
| `VRS_P` | Requested correction in ring radii per degree of roll error. Start with zero and tune rate damping first. No integral term is used. | Default: 0; Range: 0 10 |
| `VRS_SLEW` | Maximum normal change of added displacement in ring radii per second. Travel/authority limits, disable, loss of input, reversal and burst deadlines override ramp-down immediately. | Default: 2; Range: 0.01 100 |
| `VRS_TRIM` | Roll angle used by the proportional term. Positive is positive AHRS body roll, normally starboard down on a correctly oriented vessel. | Default: 0; Unit: deg; Range: -45 45 |

