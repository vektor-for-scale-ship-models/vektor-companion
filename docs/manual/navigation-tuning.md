---
title: Tune Heading Hold and Dynamic Positioning
description: Understand how navigation settings affect the boat, choose cautious initial values and refine them through controlled trials.
permalink: /manual/navigation-tuning/
---

Heading Hold and Dynamic Positioning (DP) share a heading controller, but solve different problems. Heading Hold attempts to keep the bow pointing in the captured direction. DP additionally attempts to correct horizontal position and velocity. Neither system can compensate for incorrect wiring, unsuitable propulsion or an unreliable heading estimate.

This chapter explains which parameters affect the response, which settings determine whether navigation is allowed to operate, and how to select a sensible initial tuning range. It complements [Commission navigation assistance]({{ '/manual/navigation-commissioning/' | relative_url }}) and the [navigation parameter and diagnostic reference]({{ '/app/navigation-reference/' | relative_url }}). The values in this chapter are **engineering starting examples**, not firmware defaults or experimentally validated settings for all model boats.

{% capture callout %}
Only tune powered assistance on firmware and a vessel layout that actually support the required actuator authority. Some installations can calculate a valid DP demand without publishing translation to propulsion. Begin with reliable manual control and an independent means of stopping the equipment. Change settings in Free with equipment safe; test in clear, calm water with room for recovery. Never disable readiness or receiver-loss protections to obtain an Active indication.
{% endcapture %}
{% include admonition.html type="danger" title="Commission first, tune second" body=callout %}

## Which settings influence navigation?

A gain changes how strongly the controller reacts to an error. A limit determines how large a request can become. A gate determines whether a control path may run at all. Geometry and calibration determine what the resulting request does to the actual vessel. Each has a different purpose.

| Configuration layer | Heading Hold | Full DP |
| --- | --- | --- |
| AHRS, compass, IMU and EKF heading | Required valid estimate | Required valid estimate |
| GPS, EKF absolute position and horizontal velocity | Not required by the heading calculation itself | Required for translation |
| Master/mode enables, function gates, RC neutral and applied routes | Required for supported authority | Required for supported authority |
| Heading KP, KD, deadband and yaw cap | Direct control settings | Shared heading control settings |
| DP radius, position/velocity gains, speed, acceleration and velocity filter | No translation control in Heading mode | Direct translation control settings |
| Actuator geometry, force capacities, limits, calibration, rotor readiness | Supported actuator path determines response | Supported coordinated allocation determines response |
| Diagnostic transmission rates | Observation only | Observation only |

Do not begin with the EKF noise parameters or actuator slew if the real problem is a missing Router connection. Work from the first stage that fails. The [grouped parameter reference]({{ '/app/parameter-reference/' | relative_url }}) covers both the application-specific and inherited settings.

## Establish a baseline before changing gains

1. Save a parameter export and record the applied routes. Record the firmware identity and installed propulsion configuration.
2. Verify manual steering, lateral movement (where available), stop pulses and the physical sign of each drive. Make the model safe before examining outputs.
3. Check orientation and compass calibration with motors off and during controlled normal operating conditions. Look for changes in heading when electrical equipment is energized. Inspect EKF validity, not only GPS fix type.
4. Observe the stationary heading and fused position for several minutes outdoors. Record their typical spread and occasional excursions. Record how the boat responds to modest manual commands in clear water.
5. Set a diagnostic rate that the link can carry. `DP_TEL_HZ = 2` Hz is a documented starting point for a constrained link. Increase only if it improves observation without overloading communication. Verify data freshness. This does not change the control-loop rate.
6. Verify mode selection, Free, and neutral recovery. Do not rely on the app connection or a software editing lock as an emergency stop.

{% capture callout %}
For example, a stationary heading that varies by about ±2° should not be controlled as though its measurement were accurate to 0.1°. A fused position that wanders several metres cannot support centimetre-accurate station keeping simply by reducing the target radius. Correct the estimate and choose a tolerance consistent with the observed uncertainty.
{% endcapture %}
{% include admonition.html type="info" title="Measure the noise before choosing a deadband" body=callout %}

## Enable and mode settings

The catalog defaults intentionally leave navigation disabled or unconfigured. These switches are not tuning gains. Configure the relevant path before enabling it, and select the mode using the supported transmitter function.

| Parameter | Default | Required setting or behaviour |
| --- | ---: | --- |
| `VNAV_ENABLE` | 0 | 1 enables the master navigation path when ready for commissioning. |
| `VNAV_HDG_ENABLE` | 0 | 1 enables the shared heading calculation, subject to the effective heading function gate. |
| `VNAV_DP_ENABLE` | 0 | Keep at 0 during initial Heading Hold commissioning; 1 enables DP calculation when the mode is requested. |
| `VNAV_MODE` | 0 | Free = 0, Heading = 1, Full DP = 2. A valid assigned NavMode switch owns the RAM request. |
| `VNAV_HDG_CAPTURE`, `VNAV_DP_CAP_HDG`, `VNAV_DP_CAP_POS` | 0 | Capture requests on transition from 0 to nonzero; restore 0 before another request. Not continuous tuning controls. Verify the captured target. |
| `VNAV_MAN_OVR` | 1 | Leave enabled. Firmware-specific manual override logic and component neutral checks still apply; do not assume setting 0 removes all manual intervention or rearm safeguards. |
| `VNAV_VSP_EN` | 0 | 1 selects coordinated VSP navigation. 0 retains Heading Hold through the configured tunnel thrusters. |

An assigned VFN heading-enable action must also request the heading gate. A NavMode action (type 7) needs exactly one routed RC input, Level mode and two valid thresholds. For a measured 1000/1500/2000 µs switch, the catalog gives `VFNn_LOW = 1300` and `VFNn_HIGH = 1700` as an example. Each threshold has a ±50 µs guard band; choose thresholds that place each actual switch value comfortably outside the bands. See [Triggered functions]({{ '/manual/triggered-functions/' | relative_url }}).

## Heading Hold: the four direct adjustments

The documented heading calculation uses proportional heading error minus yaw-rate damping. The final normalized demand is clamped by the configured maximum yaw percentage. With a target of 090° and an actual heading of 080°, a positive 10° error requests a clockwise correction, assuming the installation has the correct output sign. The controller uses the shortest signed angular error, including across north.

The table lists the controller's valid values and example starting ranges for a small, slowly manoeuvring model. Verify the automatic output limits before using the example ranges.

| Parameter | Catalog default | Valid calculation constraint | Illustrative initial trial band |
| --- | ---: | --- | --- |
| `VNAV_HDG_DBAND` | 0° | Nonnegative degrees | 2–5° if the observed heading variation fits inside it; widen if necessary |
| `VNAV_HDG_KP` | 0 | Finite and greater than 0 | 0.005–0.015 normalized demand per degree, starting at the low end |
| `VNAV_HDG_KD` | 0 | Finite and nonnegative | 0.005–0.02 normalized demand per degree/second; choose in relation to KP and observed rate |
| `VNAV_HDG_MAX_YAW` | 100% | Greater than 0, at most 100% | 10–20% of the already verified configured yaw authority for initial trials, or lower if required |

### Heading deadband

The deadband is an angular interval around the target. Inside it, proportional correction is zero. Outside it, the full error is used, not merely the number of degrees exceeding the deadband. Damping can continue to oppose rotation even when the heading is inside the band.

A larger deadband reduces frequent correction due to small heading variations, but allows a greater steady error. A smaller band can make the boat chase magnetic noise. Choose a value above typical stationary variation, with a margin, rather than trying to make the numerical heading exact. Large abrupt corrections near the deadband edge may indicate excessive gain or noise.

### Proportional gain (KP)

KP determines the requested yaw demand per degree of error. A useful way to select it is to decide what fraction of the configured authority should be requested for a modest error. If you want approximately 5–10% normalized demand for a 10° error before damping, KP is 0.005–0.01 per degree. This arithmetic explains the trial band; it is not evidence that these forces are safe for every model.

If the model responds too weakly in the correct direction, is not already saturated, and the measurements are valid, increase KP in small steps (for example 10–20% of the current value). Return to Free before editing and observe a comparable disturbance after each change. If it swings back and forth, reduce KP first rather than immediately increasing the output cap.

### Yaw-rate damping (KD)

KD subtracts a demand proportional to the estimated earth-frame yaw rate. A boat still turning towards the target does not necessarily need more turning effort. Damping can oppose that motion before the target is crossed. Larger KD opposes rotation more strongly, but can react to noisy rates or create a sluggish response when the actuator has significant delay.

As a calculation starting point, the ratio KD/KP has units of seconds. For KP = 0.01 and KD = 0.01, a rate of 5°/s subtracts the same demand as 5° of heading error would add. A ratio around 0.5–2 seconds is a useful range to evaluate in the diagnostic calculation, not a measured vessel time constant. Use the actual observed yaw rate and the desired damping demand to choose the value. If there is persistent overshoot with a verified low KP, examine damping, actuator delay and slew. Do not add integral gain: `VNAV_HDG_KI` is marked reserved.

### Yaw demand limit

`VNAV_HDG_MAX_YAW` limits the normalized command, not the physical motor throttle or the number of degrees the vessel can turn. The allocator and each actuator can reduce it further. Start with a low limit of an already calibrated authority range. Raising it should be a deliberate decision after observing that the boat needs more correction and has enough safe available thrust.

{% capture advanced %}
Example: KP = 0.01, KD = 0.01, deadband = 3° and yaw limit = 15%. At +10° error and +4°/s yaw rate, the raw command is 0.10 − 0.04 = +0.06 (6%). At +30° error and zero yaw rate, the raw 30% demand is capped at 15%. Inside the deadband at +2° error and +4°/s, the proportional term is zero and damping requests −4%. These are diagnostic arithmetic examples, not measured torque or recommended motor outputs.
{% endcapture %}
{% include details.html title="Worked example: heading error, damping and cap" body=advanced %}

## Configure the actuator path before increasing heading gains

Heading correction must be translated into actual thrust in the correct direction. The heading controller does not know the servo travel, propeller effectiveness or battery condition from KP alone.

### Tunnel-thruster participation

For the bow and stern, use the appropriate `THR_BOW_` or `THR_STN_` prefix. The corresponding parameters have the same purpose, but must be configured separately. The [Tunnel Thrusters reference]({{ '/app/propulsion-thrusters/' | relative_url }}) lists all bounds and defaults.

| Setting suffix | Influence | Practical choice |
| --- | --- | --- |
| `ENABLE`, `HDG_EN` | Master and automatic participation gates | Enable only commissioned participating thrusters. Keep nonparticipating drives excluded. |
| `MID`, `DB` | Logical stop and neutral interval | MID is the verified logical stop; default 1500 µs. DB default 30 µs; choose above actual neutral jitter while keeping manual intervention responsive. |
| `MAX`, `HDG_MAX` | Manual and automatic symmetric travel fraction | Catalog defaults 1 and 0.3. HDG_MAX must not exceed MAX. A low automatic fraction, e.g. 0.05–0.15 if it produces controllable thrust, is an illustrative first range. Do not exceed calibrated travel or assume a percentage of motor power. |
| `HDG_SIGN` | Direction for positive heading demand | Exactly −1 or +1 according to verified physical turning effect. Not a gain. |
| `DST` | Lever arm in centimetres | Measure a positive forward or aft distance from the vessel reference centre. Never copy another boat's geometry. |
| `SLEW` | Rate of change of travel fraction | Default 2 per second. Select using observed actuator acceleration and response time; reducing slew adds delay, which can increase overshoot. |

Calibrate each drive so comparable commands produce comparable transverse forces. A bow and stern thruster can require opposite direction signs for the same positive yaw request. `VNAV_AL_MAX_YAW` limits the allocation moment. In tunnel-thruster Heading Hold, zero can select the available moment. Coordinated VSP requires all three allocation limits to be positive. Use the independent propulsion stop to make the installation safe.

### Coordinated VSP allocation

For an AFT or VWT pair with `VNAV_VSP_EN`, commission `VSPn_VMODE`, `VSPn_MAP_ANG`, rotor direction, logical rod neutral and travel (`VSPn_X_C`, `VSPn_Y_C`, `VSPn_LIM`) and physical PWM mapping before testing automatic allocation. Both drives need valid input and output routes. `VSPn_VDB` determines neutral recognition (default 30 µs, catalog range 0–250 µs). `VSPn_VSLEW` limits vector change rate (default 2/s, range 0.01–100/s).

| Parameter family | Influence and choice |
| --- | --- |
| `VNAV_VSP1_X`, `VNAV_VSP1_Y`, `VNAV_VSP2_X`, `VNAV_VSP2_Y` | Measure actual signed coordinates in metres. X is forward, Y starboard. Do not tune geometry to hide a wrong drive sign. AFT and VWT have different supported X constraints. |
| `VNAV_VSP1_F`, `VNAV_VSP2_F` | Calibrated relative force capacity of each drive at full vector. Use the same force units throughout. Positive, comparable values are required; equal capacities only when justified by the installation. |
| `VNAV_VSP_BOW_F` | Optional bow force capacity at heading maximum for supported AFT. Zero excludes it. VWT excludes bow. |
| `VNAV_AL_MAX_SRG`, `VNAV_AL_MAX_SWAY` | Maximum requested forward and sideways force in the same force units as the capacities. Start with modest positive limits based on measured controllable response along each axis. |
| `VNAV_AL_MAX_YAW` | Maximum requested yaw moment in corresponding force-metres. Derive a suitable positive limit from calibrated force and lever arm, rather than copying a normalized percentage. |
| `VRPM_ENABLE`, `VRPM_RPM_LOW`, `VRPM_RPM_HIGH`, governor and routed RPM inputs | Establish rotor readiness and repeatable thrust. Verify each drive in the [RPM governor guide]({{ '/manual/rpm-governor/' | relative_url }}). |

For example, if the available safely characterized forward force is 2 units in a consistent relative scale, a trial allocation limit of 0.2–0.4 units would represent 10–20% of that characterized capacity. The analogous yaw limit must use the corresponding force-metres, not the same numerical number. Whether that produces enough motion depends on the boat. Keep headroom for simultaneous yaw and translation and observe saturation rather than simply summing all drive ratings.

`VNAV_VSP_RPM` is deprecated according to the bundled metadata. The current allocator uses governor and routed RPM readiness. Roll stabilization can also consume rod travel; establish the baseline with optional roll assistance inactive when safe to do so and evaluate combined operation separately. Refer to [Understand control allocation]({{ '/manual/control-allocation/' | relative_url }}) and [Regulate shaft RPM]({{ '/manual/rpm-governor/' | relative_url }}).

## Dynamic Positioning: choose position and velocity settings

Only proceed after heading is satisfactory. DP calculates a desired horizontal velocity from the position error, limits the speed, then compares this desired velocity with the estimated actual velocity. The velocity error determines an acceleration request. The acceleration vector is limited and normalized before allocation. These are control calculations, not a direct measurement of the vessel's acceleration or thrust.

| Parameter | Catalog default | Valid calculation constraint | Illustrative initial trial approach |
| --- | ---: | --- | --- |
| `VNAV_DP_RADIUS` | 0 m | Nonnegative | Based on measured stationary fused-position spread plus margin; 1–3 m only if measurements justify it, otherwise larger |
| `VNAV_DP_POS_KP` | 0 | Positive finite, per second | 0.05–0.15/s, with a verified modest speed cap |
| `VNAV_DP_MAX_SPD` | 0 m/s | Positive finite | 0.10–0.25 m/s only if already within safely controllable low-speed movement and available test space |
| `VNAV_DP_VEL_KP` | 0 | Positive finite, per second | 0.2–0.4/s as an initial calculation band, paired with ACC_LIM as described below |
| `VNAV_DP_ACC_LIM` | 0 m/s² | Positive finite | 0.2–0.4 m/s² as an illustrative normalization scale paired with VEL_KP, not an actual acceleration safety cap |
| `VNAV_DP_VEL_FILT` | 0 Hz | Nonnegative finite; 0 bypasses this filter | 0 for baseline observation; evaluate 0.5–2 Hz if velocity noise warrants filtering and delay remains acceptable |

These are deliberately modest diagnostic exploration bands, not independently selectable defaults. Choose a consistent combination using the calculations below, confirm the firmware response with propulsion safe, and use separately calibrated allocation limits for actual authority. If your boat cannot manoeuvre safely at the example speed, use a lower value. If estimator variation is larger than the example radius, increase it or postpone DP.

### Position radius and position gain

The radius removes position pull while the estimated position is within the tolerance. It does not remove velocity damping, and does not guarantee the boat remains within the circle. Outside the radius, the documented calculation uses the full position error. An excessive position gain can create a sharp change in requested velocity as the estimate crosses the boundary.

Outside the radius, the desired speed is approximately position gain multiplied by distance, up to MAX_SPD. For POS_KP = 0.10/s at a distance of 2 m (outside the selected radius), the requested speed is 0.20 m/s. If MAX_SPD is 0.15 m/s, the request is capped at 0.15 m/s. At distances well beyond the cap, increasing POS_KP may make no difference because the speed is already limited.

Use a low speed the model can reliably achieve under manual control with room to stop. If the boat repeatedly crosses the target at speed, reduce the requested speed or position gain before increasing velocity gain. If it makes frequent corrections despite remaining near its target, check the radius, stationary estimate and velocity damping first.

### Velocity gain and acceleration normalization

`VNAV_DP_VEL_KP` controls how strongly the request responds to the difference between desired and actual velocity. `VNAV_DP_ACC_LIM` clips the acceleration vector and also sets the scale used to turn that vector into normalized demand. These two values need to be considered together.

{% capture callout %}
In the documented DP calculation, the unclamped normalized demand magnitude is velocity gain × velocity error / acceleration limit. Therefore **lowering ACC_LIM can increase the requested normalized thrust** at the same velocity error. It is not a direct physical motor limit. Use the actual force and moment allocation limits and actuator calibration to limit authority. Verify the calculation and physical response for the installed firmware before operating.
{% endcapture %}
{% include admonition.html type="caution" title="A smaller acceleration limit is not always gentler" body=callout %}

Choose a desired fraction of demand for a representative velocity error. For example, with VEL_KP = 0.25/s, ACC_LIM = 0.25 m/s² and a 0.20 m/s error, the acceleration calculation gives 0.05 m/s² and normalized demand 0.20 (20%). Reducing ACC_LIM to 0.10 m/s² without changing anything else makes that demand 0.50 (50%). At a sufficiently large error the vector reaches its normalized limit.

For a representative 0.20 m/s velocity error, a ratio VEL_KP / ACC_LIM of 0.5–1.5 s/m would request 10–30% normalized translation before allocation and any tighter limits. Start near the lower end where practical. The ratio illustrates how to coordinate the two parameters; it does not establish a safe force or mean that the real acceleration will equal the configured limit.

{% capture advanced %}
The controller treats north/east quantities as a vector. When speed or acceleration exceeds its limit, it scales both axes together rather than clipping each independently to an unrelated maximum. It then rotates the horizontal normalized demand into vessel surge and sway using heading. If a ship faces north and drifts east, the correction is towards port. If it faces south, the same westward correction becomes starboard. A reversed heading or incorrect drive mapping can therefore lead to movement in the wrong direction even if the gains are numerically valid.
{% endcapture %}
{% include details.html title="Advanced: why heading matters for translation" body=advanced %}

### Velocity filtering

The velocity filter can smooth short-term fluctuations in the fused velocity. A lower cutoff frequency means more smoothing but more delay. A higher cutoff tracks changes faster but admits more noise. Zero bypasses the controller's additional filter; the underlying EKF still produces the estimate.

A first-order cutoff of 1 Hz corresponds to a time constant of approximately 0.16 seconds, while 0.5 Hz corresponds to about 0.32 seconds. These are illustrative filter time constants, not measured response times. Compare fresh velocity and command traces before adding filtering. Do not confuse `VNAV_DP_VEL_FILT` with the reserved `VNAV_DP_POS_FILT`, or with telemetry stream rates.

## Inherited parameters: indirect effects on heading and DP

The following inherited library settings can affect the measurements used by navigation. They are **not direct navigation tuning parameters**. The inherited catalog deliberately supplies no validated numerical defaults or ranges for the installed firmware, so use the connected controller and the calibration procedures rather than assuming stock Rover settings apply.

| Parameter or family | Why it matters | Recommended approach |
| --- | --- | --- |
| `AHRS_ORIENTATION` | Board alignment changes the interpretation of IMU and compass measurements | Match the physical mounting. Reboot and recheck level and heading as required. |
| `AHRS_EKF_TYPE`, `EK3_ENABLE`, `EK3_IMU_MASK` | Estimator and sensor/core selection | Use the supported board configuration. Do not switch estimators to conceal an invalid measurement. |
| `COMPASS_ENABLE`, `COMPASS_USE`, `COMPASS_USE2`, `COMPASS_USE3`, `COMPASS_ORIENT`, `COMPASS_EXTERNAL` | Compass availability, source use and physical orientation | Use calibrated, correctly oriented sensors and check heading consistency. |
| `COMPASS_AUTODEC`, `COMPASS_DEC`, `COMPASS_CAL_FIT` | Magnetic declination and calibration fit | Use correct local declination and follow the compass wizard. Fitness is not heading accuracy in degrees. |
| Compass offsets/matrix (`COMPASS_OFS_*`, `COMPASS_DIA_*`, `COMPASS_ODI_*`) and INS calibration fields | Sensor biases, scale and orientation affect heading and inertial estimates | Normally produced by calibration; do not treat as control gains. |
| `INS_GYRO_FILTER`, `INS_ACCEL_FILTER` and other INS filter settings | Change sensor noise and phase delay | Retain working board defaults unless a measured vibration problem requires investigation. |
| `GPS1_TYPE`, `GPS2_TYPE`, `GPS1_RATE_MS`, `GPS2_RATE_MS`, `GPS_PRIMARY`, `GPS_AUTO_SWITCH` | GPS receiver selection and update behaviour | Configure for actual receivers; verify stable fused position and velocity. |
| `GPS1_POS_X`, `GPS1_POS_Y`, `GPS2_POS_X`, `GPS2_POS_Y` and corresponding Z offsets | Antenna lever arm affects estimation when the model rotates | Measure antenna positions in the documented body coordinate convention; use actual distances rather than generic examples. |
| `EK3_SRC1_POSXY`, `EK3_SRC1_VELXY`, `EK3_SRC1_YAW` and other source sets | Select estimator observations | Use the source set supported by the installed equipment. A wrong yaw or velocity source can prevent readiness or cause incorrect corrections. |
| `EK3_MAG_CAL`, `EK3_MAG_M_NSE`, GPS noise and innovation-gate families | Affect estimator weighting and measurement rejection | Leave established settings unless investigating estimator health with appropriate expertise. Do not loosen a rejection gate just to obtain a valid DP state. |
| `RC_PROTOCOLS`, `RC_OPTIONS`, `RC_OVERRIDE_TIME` and MAVLink GCS identifiers | Affect pilot signal validity or virtual override acceptance | Verify receiver/override behaviour, raw pulses, and detected receiver loss. Inherited channel trim/deadband does not rescale Router inputs. |

See the [inherited attitude reference]({{ '/app/parameters/ardupilot-attitude/' | relative_url }}) and [GPS and EKF reference]({{ '/app/parameters/ardupilot-position/' | relative_url }}) for descriptions. Use [Calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }}), [Calibrate the accelerometers]({{ '/manual/accelerometer-calibration/' | relative_url }}) and [Navigation sensors and position estimation]({{ '/manual/navigation-sensors/' | relative_url }}) for the actual procedure.

## Reserved, deprecated and observation-only settings

Do not tune the following as active gains: `VNAV_HDG_KI`, `VNAV_HDG_STK_RT`, `VNAV_HDG_TIMEOUT`, `VNAV_DP_VEL_KI`, `VNAV_DP_POS_FILT`, `VNAV_DP_YAW_PRI`, `VNAV_GPS_TIMEOUT`, `VNAV_MAN_DBAND`, `VNAV_OVR_MODE`, `VNAV_FAIL_MODE`, `VNAV_AL_SURGE_SL`, `VNAV_AL_SWAY_SL`, `VNAV_AL_YAW_SL`, `VNAV_AL_W_SURGE`, `VNAV_AL_W_SWAY`, `VNAV_ALLOC_W_YAW`, `VNAV_LOG_ENABLE` and `VNAV_LOG_RATE`. The bundled descriptions mark these reserved. `VNAV_VSP_RPM` is deprecated. Do not assume that an integral gain, yaw-priority weighting or configurable failsafe is active merely because a setting has a plausible name. More advanced failsafe functionality is planned for future firmware development.

`DP_TEL_HZ`, `VSP_TEL_HZ`, `THR_TEL_HZ` and `VRPM_TEL_HZ` affect observation, not automatic authority or the feedback control-loop frequency. Start at the rate needed to see the response reliably. An expired diagnostic field does not establish zero demand or a stopped drive.

## Practical tuning sequence

| Observation | Investigate or adjust first |
| --- | --- |
| No calculated correction | Valid target, master and mode gates, valid estimates and positive required gains/limits |
| Valid demand, no physical motion | Effective mode, ownership, applied routes, interlocks, rotor readiness, power and equipment |
| Vessel turns away from heading | Stop and return to Free. Check heading orientation, thruster sign and drive mapping; do not increase KP |
| Slow heading correction in correct direction | Check actual authority and saturation. If headroom remains, adjust KP gradually |
| Repeated heading overshoot | Reduce KP; evaluate yaw-rate damping, slew and mechanical delay |
| Heading oscillates while stationary | Inspect compass noise and yaw-rate estimates; review deadband and damping |
| DP chases position noise | Inspect fused estimate, enlarge radius as needed and review position gain |
| DP repeatedly crosses target | Reduce speed or position gain; examine velocity feedback, delay and allocation |
| DP demand saturates for small velocity errors | Check VEL_KP/ACC_LIM ratio and allocation limits; do not blindly reduce ACC_LIM |
| DP translates but turns unexpectedly | Check geometry, force consistency, mapping, saturation and shared heading response |
| DP active without translation | Check firmware capability and ownership flag; a calculation is not an output command |

Change one setting or a deliberately linked pair (VEL_KP and ACC_LIM) at a time. Record old and new values, the conditions, requested demand, saturation/ownership and actual response. Keep a working baseline export. Re-test Free and safe recovery after every important change. An improvement in one heading or wind condition may not carry over to another; do not treat a single successful test as a finished tune.

{% capture checks %}
- The intended drives report heading or translation ownership for the mode being tuned.
- Sensor alignment, heading and stationary position variation have been observed.
- Actual output signs, neutral and safe actuator limits have been verified.
- Heading gains and yaw cap are chosen from a reasoned low-demand baseline, not a copied configuration.
- DP tolerance, speed and velocity normalization are consistent with measured conditions.
- Allocation geometry and capacities match the physical vessel.
- Reserved and deprecated settings have not been used to bypass safeguards.
- Changes, observations and safe recovery checks have been recorded.
{% endcapture %}
{% include checklist.html body=checks %}

See [Navigation readiness]({{ '/manual/navigation-readiness/' | relative_url }}) for blockers and recovery, [DP]({{ '/app/dp/' | relative_url }}) for observation, and [Navigation parameters and diagnostics]({{ '/app/navigation-reference/' | relative_url }}) for the status masks.
