---
title: Propulsion — Voith Schneider drives
description: Reference for VSP rod calibration, vector mode, authority and navigation-related settings.
permalink: /app/propulsion-vsp/
---

Open Propulsion → Main Drives with a VSP family vessel layout. The workspace provides the General overview, VSP 1 and VSP 2 tabs for the individual drives, Auto heading and Roll stabilization. RPM governor settings appear on both individual tabs and are documented in [RPM governor]({{ '/app/propulsion-rpm/' | relative_url }}).

## General and individual tabs

The General page presents the vessel arrangement and the two drive illustrations, their available live readings, vector status, authority and rod settings. VSP 1 is the port unit and VSP 2 the starboard unit. **Open settings** leads to the corresponding detailed tab. The VSP tabs provide rod calibration, rotation, vector control settings and the governor group. These controls use the vehicle parameter editing gate and verified writes. An unavailable firmware-backed control is not a request to create a parameter manually.

{% capture callout %}
Disconnect propulsion power or remove propellers where practicable before changing routes, output limits, ESC type or direction. Secure the model and keep hands, clothing and tools away from shafts, rotors and linkages. A stopped motor in the app, Free navigation mode or an editing lock is not electrical isolation. Reconnect propulsion power only for a deliberate, supervised test with a physical means of cutting it.
{% endcapture %}
{% include admonition.html type="danger" title="Make the propulsion system safe before editing" body=callout %}

## Rod calibration and vector control

The following fields use VSP1 as the example. VSP2 has the corresponding parameters with prefix VSP2. Catalog defaults are not automatically the actual vehicle values. Where the catalog has no range, the control limits stated below come from the current UI.

| Parameter | Default in bundled catalog | Meaning and practical effect |
| --- | --- | --- |
| `VSP1_X_C` | 1500 µs | Logical X rod neutral pulse in microseconds. Center of the circular travel limiter; the X command spans this center +/- LIM before final PWM scaling. |
| `VSP1_Y_C` | 1500 µs | Logical Y rod neutral pulse in microseconds. Center of the circular travel limiter; the Y command spans this center +/- LIM before final PWM scaling. |
| `VSP1_LIM` | 25 µs | Radius of the circular rod-travel limiter in logical PWM microseconds. Maps each input axis from 1000..2000 to center +/- radius, then limits the combined X/Y displacement to this circle before final output scaling. |
| `VSP1_DIR` | 0 | 0 = CW, 1 = CCW viewed from above. Used for rod and thrust-vector mapping. |
| `VSP1_VMODE` | 0 | 0 keeps legacy rod inputs. 1 maps IN1 forward/backward and IN2 port/starboard as manual thrust demand. Center both inputs after switching modes; VSP heading requires both drives in mode 1. |
| `VSP1_VDB` | 30 µs | Half width of neutral interval around 1500 µs for vector mode and safe transitions. Catalog range: 0 to 250 µs. |
| `VSP1_VSLEW` | 2 normalized/s | Maximum normalized vector demand change per second; invalid or neutral demands stop immediately. Catalog range: 0.01 to 100 normalized/s. |
| `VSP1_MAP_ANG` | 0 deg | Local forward axis in degrees clockwise from the vessel bow. Used by shared vector mapper; distinct from legacy THR_ANG. Catalog range: 0 to 359.99 deg. |
| `VSP1_THR_ANG` | 0 deg | Legacy rod-coordinate angular correction in degrees, clamped to 0..359. Rotates the limited X/Y command about its configured center. MAP_ANG separately describes the installed drive direction for thrust-vector control. Catalog range: 0 to 359 deg. |

Rod center X and Y accept 1000–2000 µs in the app, and Limiter size 10–250 µs. The limiter restricts the combined logical X/Y displacement around the centres, not the physical PWM limits at the connectors. Direction CW corresponds to the CW rotor setting (0); CCW is 1. Changing this setting does not establish that the real shaft rotates as configured. The older THR_ANG correction is a parameter reference for legacy rod coordinates, not an alternative name for the Installation angle control.

**Use thrust-vector inputs (VMODE = 1)** changes the interpretation of IN1 and IN2. The resulting mode and transition state are reported separately. Both axes must be centred for the transition. Verify that raw receiver values fall within the neutral interval. Do not rely on the inherited RC calibration to correct the raw Router signals.

## Live status and mapped demand

| VSPn_VST value | Display | Meaning |
| --- | --- | --- |
| 0 | LEGACY MODE | Legacy rod control |
| 1 | CENTER INPUTS | Waiting for the neutral transition |
| 2 | VSP READY | Firmware reports vector readiness |
| 3 | INPUT UNAVAILABLE | Required vector input is unavailable |
| 4 | CONFIGURATION ERROR | Vector configuration is invalid |
| Other or unavailable | NO VSP DATA | No recognized current state |

`VSP1_TMAG` / `VSP2_TMAG` and `VSP1_TDIR` / `VSP2_TDIR` provide mapped demand magnitude and azimuth. Magnitude is displayed as a percentage of normalized pitch demand, not measured thrust. The General page exposes these values independently of the dashboard tile's chosen readout. Their freshness timeout is two seconds per field. The state and authority readings use a three-second timeout.

### Authority flags

| VSPn_AUTH bit | Display | Meaning |
| --- | --- | --- |
| 0 | MANUAL | Manual publication authority |
| 1 | AUTOHDG | Heading contribution |
| 2 | VRS | Roll correction contribution |
| 3 | GUARD | Protective condition, highlighted as an alert when active |
| 4 | DP | This drive has accepted a DP translation command. |

Flags can be set independently, including simultaneous manual and assisted contributions. An empty mask indicates no active owner; an unavailable mask means unknown. Unknown bits are preserved. Ownership reflects firmware publication acceptance, not force, motor speed or mechanical motion. Inspect the corresponding governor and PWM readings if a reported demand does not produce the expected movement.

## Auto heading and coordinated allocation

The **Auto heading** tab shows the coordinated VSP settings reported by the controller, including `VNAV_VSP_EN` when available. The allocator turns requested vessel forces and turning moments into individual drive commands.

The geometry uses forward and starboard coordinates in metres relative to the vessel reference centre. AFT drives use negative longitudinal positions; VWT drives use nonnegative longitudinal positions. Force capacities must be consistent with one another and the configured allocation demand limits. Do not invent values based on the hull picture or the normalized pitch demand. The current app also presents Ferry, but the bundled VSP_CONF description only confirms 0, 1 and 2, so coordinated Ferry support is not established.

The following controls appear when reported by the controller. Read the current values before making changes.

| Parameter | Role |
| --- | --- |
| `VNAV_VSP_EN` | Enable coordinated VSP navigation where implemented |
| `VNAV_VSP1_X`, `VNAV_VSP1_Y` | Port drive forward/starboard positions in metres |
| `VNAV_VSP2_X`, `VNAV_VSP2_Y` | Starboard drive forward/starboard positions in metres |
| `VNAV_VSP1_F`, `VNAV_VSP2_F` | Drive force capacities |
| `VNAV_VSP_BOW_F` | Optional AFT bow force capacity; excluded in VWT |
| `VNAV_VSP_RPM` | Legacy GUI minimum RPM field; deprecated in the bundled metadata. The current described allocator uses governor and routed RPM input readiness instead. |
| `VNAV_AL_MAX_SRG`, `VNAV_AL_MAX_SWAY` | Maximum surge and sway force demand |
| `VNAV_AL_MAX_YAW` | Maximum yaw moment demand |

{% capture callout %}
For an AFT or VWT pair, enable and commission `VNAV_VSP_EN` before assessing automatic VSP response. Look for allocator bit 6 for heading ownership or bit 7 for DP translation ownership. The tunnel-thruster Heading path corrects yaw without publishing Full DP translation commands.
{% endcapture %}
{% include admonition.html type="compatibility" title="Check VSP heading and translation ownership" body=callout %}

`VSP_AL_ST` is an integer status mask from 0 to 65535, received even when DP diagnostics are disabled. The app decodes the known flags independently, retains reserved bits and expires the mask after `max(3, 3 / max(1, VSP_TEL_HZ))` seconds. A zero VSP telemetry rate clears it. Bit 0 selects coordinated control, bits 1 and 2 report readiness, and bits 8–13 identify blockers. `NAV_RBITS` bit 15 identifies VSP/RPM readiness. See [control allocation]({{ '/manual/control-allocation/' | relative_url }}) and [the allocator flag reference]({{ '/app/navigation-reference/' | relative_url }}).

## Roll stabilization

The Roll stabilization tab shows the `VRS_ENABLE` indicator and the correction angles for each VSP. In the current view the enable checkbox is read-only. The General page also has a read-only roll stabilization indicator. The installation preview settings shortcut changes the presentation, not allocator geometry. This is not a complete roll tuning interface. The metadata describes the related drive correction settings below, but these should not be confused with ordinary installation angle or heading calibration.

| Parameter | Default in bundled catalog | Meaning and practical effect |
| --- | --- | --- |
| `VSP1_RS_ANG` | 0 deg | Added correction direction in the component post-limiter X/Y plane. 0=positive X, 90=positive Y, 180=negative X, 270=negative Y. Not a compass bearing. Calibrate for physical port/starboard thrust including downstream output scaling/reversal. THR_ANG is not reapplied to this vector. Catalog range: 0 to 359 deg. |
| `VSP1_RS_MAX` | 0.2 | Maximum correction displacement divided by this drive's existing ring radius. Maneuvering priority and available travel can reduce it further. This is rod displacement, not measured thrust. Integer PWM quantizes coordinates to microseconds. Catalog range: 0 to 1. |
| `VSP1_RS_SIGN` | 0 | Sign of the roll moment produced by positive displacement along RS_ANG. Zero excludes this drive from stabilization. Two enabled drives must have opposite signs. This setting selects the drive; it never reverses the vector. |

Roll correction is inhibited while either drive uses or transitions through vector control. Check VRS authority to see when a roll correction is applied. Verify the physical correction direction before changing a sign setting.

## Troubleshooting

| Symptom | What to investigate |
| --- | --- |
| Centre inputs remains active | Both raw routed axes, deadband and correct input assignment |
| VSP ready but wrong physical direction | Rotation, rod centres, linkage, output inversion and installation angle |
| No live data | Set `VSP_TEL_HZ` above zero and check the connection. Look for fresh `VSPn_AUTH` and `VSPn_VST` samples. |
| Manual authority but rotor stationary | Independent RPM route, motor output, governor and ESC |
| Coordinated allocation unavailable | Parameter discovery, geometry, force consistency, vector mode, RPM readiness and supervisor reasons |

## Related chapters

[Set up Voith Schneider drives]({{ '/manual/vsp/' | relative_url }}) · [RPM governor]({{ '/app/propulsion-rpm/' | relative_url }}) · [Propulsion overview]({{ '/app/propulsion/' | relative_url }}) · [Navigation]({{ '/manual/navigation/' | relative_url }})
