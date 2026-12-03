---
title: Inherited parameters — Simulation
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/ardupilot-simulation/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

{% capture context %}
These are inherited ArduPilot library descriptions from the bundled Rover reference. They are lookup information, not Vektor commissioning instructions. The catalog deliberately omits inherited defaults, advisory limits, units and enumerations because the library revision is not established. Aircraft, Rover and simulator references in the original descriptions may not apply. Check that the connected controller actually advertises the parameter, and use the Vektor procedure for the task.
{% endcapture %}
{% include admonition.html type="compatibility" title="Inherited does not mean active" body=context %}

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Simulation

These are simulation-oriented library descriptions, not recommended real-vessel settings. Their presence in the catalog does not establish that SITL or a particular simulated device is compiled into the controller. They are distinct from the Vektor app demonstration.

649 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `SIM_ACC[1–5]_BIAS_X` | bias of simulated accelerometer sensor (X-axis) |
| `SIM_ACC[1–5]_BIAS_Y` | bias of simulated accelerometer sensor (Y-axis) |
| `SIM_ACC[1–5]_BIAS_Z` | bias of simulated accelerometer sensor (Z-axis) |
| `SIM_ACC[1–5]_RND`, `SIM_GYR[1–5]_RND` | scaling factor for simulated vibration from motors |
| `SIM_ACC[1–5]_SCAL_X` | scaling factors applied to simulated accelerometer (X-axis) |
| `SIM_ACC[1–5]_SCAL_Y` | scaling factors applied to simulated accelerometer (Y-axis) |
| `SIM_ACC[1–5]_SCAL_Z` | scaling factors applied to simulated accelerometer (Z-axis) |
| `SIM_ACCEL1_FAIL` | Simulated failure of ACCEL1 |
| `SIM_ACCEL2_FAIL` | Simulated failure of ACCEL2 |
| `SIM_ACCEL3_FAIL` | Simulated failure of ACCEL3 |
| `SIM_ACCEL4_FAIL` | Simulated failure of ACCEL4 |
| `SIM_ACCEL5_FAIL` | Simulated failure of ACCEL5 |
| `SIM_ACC_FAIL_MSK` | Determines if the acclerometer reading updates are stopped when for an IMU simulated failure by ACCELx_FAIL params |
| `SIM_ACC_FILE_RW` | Read and write accelerometer data to/from files |
| `SIM_ADSB_ALT` | Simulated ADSB altitude of another aircraft |
| `SIM_ADSB_COUNT` | Total number of ADSB simulated aircraft |
| `SIM_ADSB_RADIUS` | Simulated standard deviation of radius in ADSB of another aircraft |
| `SIM_ADSB_TX` | ADSB transceiever enable and disable |
| `SIM_ADSB_TYPES` | specifies which simulated ADSB types are active |
| `SIM_AHRS_OFF_PIT` | Pitch offset applied to SIM AHRS type. For testing stepless handover between AHRS estimators. |
| `SIM_AHRS_OFF_RLL` | Roll offset applied to SIM AHRS type. For testing stepless handover between AHRS estimators. |
| `SIM_AHRS_OFF_YAW` | Yaw offset applied to SIM AHRS type. For testing stepless handover between AHRS estimators. |
| `SIM_AIS_COUNT` | Total number of AIS simulated vessels |
| `SIM_AIS_RADIUS` | Simulated standard deviation of radius in AIS of a vessel |
| `SIM_ARSPD2_FAIL`, `SIM_ARSPD_FAIL` | Simulates Airspeed sensor 1 failure |
| `SIM_ARSPD2_FAILP`, `SIM_ARSPD_FAILP` | Simulated airspeed sensor failure pressure |
| `SIM_ARSPD2_OFS`, `SIM_ARSPD_OFS` | Simulated Airspeed sensor offset |
| `SIM_ARSPD2_PITOT`, `SIM_ARSPD_PITOT` | Simulated airspeed sensor pitot tube failure pressure |
| `SIM_ARSPD2_RATIO`, `SIM_ARSPD_RATIO` | Simulated airspeed sensor ratio |
| `SIM_ARSPD2_RND`, `SIM_ARSPD_RND` | Simulated Airspeed sensor noise |
| `SIM_ARSPD2_SIGN`, `SIM_ARSPD_SIGN` | Simulated airspeed sensor with reversed pitot/static connections |
| `SIM_BARO_DELAY`, `SIM_BAR[2–3]_DELAY` | Barometer data time delay |
| `SIM_BARO_DISABLE`, `SIM_BAR[2–3]_DISABLE` | Disable barometer in SITL |
| `SIM_BARO_DRIFT`, `SIM_BAR[2–3]_DRIFT` | Barometer altitude drifts at this rate |
| `SIM_BARO_FREEZE`, `SIM_BAR[2–3]_FREEZE` | Freeze barometer to last recorded altitude |
| `SIM_BARO_GEFF_M`, `SIM_BAR[2–3]_GEFF_M` | Maximum simulated barometer altitude error from rotor-downwash ground effect, applied when motors are running. Decays linearly to zero at 2m AGL. Set to 0 to disable. |
| `SIM_BARO_GLITCH`, `SIM_BAR[2–3]_GLITCH` | Barometer glitch height in SITL |
| `SIM_BARO_RND`, `SIM_BAR[2–3]_RND` | Barometer noise in height |
| `SIM_BARO_WCF_BAK`, `SIM_BAR[2–3]_WCF_BAK` | Barometer wind coefficient direction backward in SITL |
| `SIM_BARO_WCF_DN`, `SIM_BAR[2–3]_WCF_DN` | Barometer wind coefficient direction down in SITL |
| `SIM_BARO_WCF_FWD`, `SIM_BAR[2–3]_WCF_FWD` | Barometer wind coefficient direction forward in SITL |
| `SIM_BARO_WCF_LFT`, `SIM_BAR[2–3]_WCF_LFT` | Barometer wind coefficient direction left in SITL |
| `SIM_BARO_WCF_RGT`, `SIM_BAR[2–3]_WCF_RGT` | Barometer wind coefficient direction right in SITL |
| `SIM_BARO_WCF_UP`, `SIM_BAR[2–3]_WCF_UP` | Barometer wind coefficient direction up in SITL |
| `SIM_BARO_COUNT` | Number of simulated baros to create in SITL |
| `SIM_BATT_CAP_AH` | Simulated battery capacity. Changes re-initialize the state of charge of the battery. Set to 0 for unlimited capacity. Value ignored when receiving battery state updates from an external source. |
| `SIM_BATT_RES_OHM` | Simulated battery internal resistance, used to model voltage sag under load (sag = current * resistance) and temperature growth. A negative value implies "use previous resistance", which is the default in order that a model-provided resistance is the default behavior. Set to 0 to disable voltage sag and temperature growth entirely. |
| `SIM_BATT_VOLTAGE` | Simulated battery resting voltage (no load sag). Defaults to and clipped to the battery model's maximum voltage. Changes re-initialize the state of charge, and values below the maximum indicate a partially-charged battery. For batteries with unlimited capacity, see `SIM_BATT_CAP_AH`. Value ignored when receiving battery state updates from an external source. |
| `SIM_BAUDLIMIT_EN` | SITL enable bandwidth limitting on telemetry ports with non-zero values |
| `SIM_BRD_TRIM_X` | Rigid board mounting offset (roll, pitch, yaw in radians) applied as a rotation to the simulated accelerometers, gyros and compasses, as a tilted autopilot mounting would be. Intended to be cancelled by AHRS_TRIM. (X-axis) |
| `SIM_BRD_TRIM_Y` | Rigid board mounting offset (roll, pitch, yaw in radians) applied as a rotation to the simulated accelerometers, gyros and compasses, as a tilted autopilot mounting would be. Intended to be cancelled by AHRS_TRIM. (Y-axis) |
| `SIM_BRD_TRIM_Z` | Rigid board mounting offset (roll, pitch, yaw in radians) applied as a rotation to the simulated accelerometers, gyros and compasses, as a tilted autopilot mounting would be. Intended to be cancelled by AHRS_TRIM. (Z-axis) |
| `SIM_BZ_ENABLE` | Allows you to enable (1) or disable (0) the simulated buzzer |
| `SIM_BZ_PIN` | The pin number that the Buzzer is connected to (start at 1) |
| `SIM_CAN_SRV_MSK` | The set of actuators controlled externally by CAN SITL AP_Periph |
| `SIM_CAN_TYPE1` | transport type for first CAN interface |
| `SIM_CAN_TYPE2` | transport type for second CAN interface |
| `SIM_CLAMP_CH` | If non-zero the vehicle will be clamped in position until the value on this servo channel passes 1800PWM |
| `SIM_DRIFT_SPEED` | Gyro drift rate of change in degrees/second/minute |
| `SIM_DRIFT_TIME` | Gyro drift duration of one full drift cycle (period in minutes) |
| `SIM_EFI_TYPE` | Different types of Electronic Fuel Injection (EFI) systems |
| `SIM_ENGINE_FAIL` | mask of motors which SIM_ENGINE_MUL will be applied to |
| `SIM_ENGINE_MUL` | Thrust from Motors in SIM_ENGINE_FAIL will be multiplied by this factor |
| `SIM_ESC_ARM_RPM` | Simulated RPM when motors are armed |
| `SIM_ESC_TELEM` | enable perfect simulated ESC telemetry |
| `SIM_FLOAT_EXCEPT` | If set, if a numerical error occurs SITL will die with a floating point exception. |
| `SIM_FLOW_DELAY` | Opflow data delay |
| `SIM_FLOW_ENABLE` | Enable simulated Optical Flow sensor |
| `SIM_FLOW_OFS_X` | Constant offset added to the X axis simulated optical flow rate, for fault injection (false motion on one axis while stationary) |
| `SIM_FLOW_OFS_Y` | Constant offset added to the Y axis simulated optical flow rate, for fault injection (false motion on one axis while stationary) |
| `SIM_FLOW_POS_X` | XYZ position of the optical flow sensor focal point relative to the body frame origin (X-axis) |
| `SIM_FLOW_POS_Y` | XYZ position of the optical flow sensor focal point relative to the body frame origin (Y-axis) |
| `SIM_FLOW_POS_Z` | XYZ position of the optical flow sensor focal point relative to the body frame origin (Z-axis) |
| `SIM_FLOW_RATE` | Opflow Data Rate |
| `SIM_FLOW_RND` | Optical Flow sensor measurement noise |
| `SIM_FRM_BAT_CAP` | battery capacity, zero for unlimited |
| `SIM_FRM_BAT_RES` | battery resistance |
| `SIM_FRM_BAT_VOLT` | full pack battery voltage |
| `SIM_FRM_BBDRAG` | scaling of the bluff body drag derived from the reference test, zero for no bluff body drag. Defaults to zero on planes where the plane model handles drag |
| `SIM_FRM_DIAG_SZ` | diagonal motor to motor distance of the model |
| `SIM_FRM_DISCAREA` | total rotor disc area. Coaxial rotors count as one rotor only |
| `SIM_FRM_EXPO` | motor thrust expo, matching MOT_THST_EXPO |
| `SIM_FRM_HOVR_THR` | throttle output (CTUN.ThO) at hover at the reference altitude |
| `SIM_FRM_MASS` | mass of the multicopter model |
| `SIM_FRM_MDRAG` | momentum drag coefficient of the rotors. Defaults to zero on planes where the plane model handles drag |
| `SIM_FRM_PWM_MAX` | maximum motor PWM in the reference test, matching MOT_PWM_MAX |
| `SIM_FRM_PWM_MIN` | minimum motor PWM in the reference test, matching MOT_PWM_MIN |
| `SIM_FRM_REF_ALT` | altitude AMSL of the drag reference test |
| `SIM_FRM_REF_AMP` | battery current in the drag reference test |
| `SIM_FRM_REF_ANG` | lean angle in the drag reference test |
| `SIM_FRM_REF_SPD` | airspeed in the drag reference test, at a fixed lean angle |
| `SIM_FRM_REF_VOLT` | battery voltage in the drag reference test |
| `SIM_FRM_ROT_RATE` | terminal yaw rotation rate |
| `SIM_FRM_SLEW_MAX` | maximum motor slew rate in throttle fraction per second |
| `SIM_FRM_SPIN_MAX` | maximum motor spin fraction, matching MOT_SPIN_MAX |
| `SIM_FRM_SPIN_MIN` | minimum motor spin fraction, matching MOT_SPIN_MIN |
| `SIM_FTOWESC_ENA` | Allows you to enable (1) or disable (0) the FETtecOneWireESC simulator |
| `SIM_FTOWESC_POW` | Allows you to turn power off to the simulated ESCs. Bits correspond to the ESC ID, *NOT* their servo channel. |
| `SIM_GLD_BLN_BRST` | balloon burst height |
| `SIM_GLD_BLN_RATE` | balloon climb rate. If the value is less than zero then the balloon is disabled. |
| `SIM_GND_BEHAV` | Ground behavior of aircraft (tailsitter, no movement, forward only) |
| `SIM_GPS[1–4]_ACC` | GPS Accuracy |
| `SIM_GPS[1–4]_ALT_OFS` | GPS Altitude Error |
| `SIM_GPS[1–4]_BYTELOS` | Percent of bytes lost from GPS |
| `SIM_GPS[1–4]_DRFTALT` | GPS altitude drift error |
| `SIM_GPS[1–4]_ENABLE` | Enable simulated GPS |
| `SIM_GPS[1–4]_FIXTYPE` | Allow setting which fix type (only some GPS's supported); matches AP_GPS_FixType |
| `SIM_GPS[1–4]_GLTCH_X` | Glitch offsets of simulated GPS sensor (X-axis) |
| `SIM_GPS[1–4]_GLTCH_Y` | Glitch offsets of simulated GPS sensor (Y-axis) |
| `SIM_GPS[1–4]_GLTCH_Z` | Glitch offsets of simulated GPS sensor (Z-axis) |
| `SIM_GPS[1–4]_GLTV_X` | Glitch offsets of simulated GPS velocity in NED. The reported position also moves continuously with this velocity, so position and velocity stay consistent (e.g. to simulate GPS spoofing that drifts the position). The accumulated position offset is cleared when all three components are zero at a GPS update, so when changing axes set the new component before zeroing the old one (X-axis) |
| `SIM_GPS[1–4]_GLTV_Y` | Glitch offsets of simulated GPS velocity in NED. The reported position also moves continuously with this velocity, so position and velocity stay consistent (e.g. to simulate GPS spoofing that drifts the position). The accumulated position offset is cleared when all three components are zero at a GPS update, so when changing axes set the new component before zeroing the old one (Y-axis) |
| `SIM_GPS[1–4]_GLTV_Z` | Glitch offsets of simulated GPS velocity in NED. The reported position also moves continuously with this velocity, so position and velocity stay consistent (e.g. to simulate GPS spoofing that drifts the position). The accumulated position offset is cleared when all three components are zero at a GPS update, so when changing axes set the new component before zeroing the old one (Z-axis) |
| `SIM_GPS[1–4]_HDG` | Enable GPS output of NMEA heading HDT sentence or UBLOX_RELPOSNED |
| `SIM_GPS[1–4]_HDG_OFS` | GPS heading offset in degrees. how off the simulated GPS heading is from the actual heading |
| `SIM_GPS[1–4]_HNSE` | Radius of the GPS horizontal position error in meters |
| `SIM_GPS[1–4]_HZ` | GPS Update rate |
| `SIM_GPS[1–4]_JAM` | Enable simulated GPS jamming |
| `SIM_GPS[1–4]_LAG_MS` | GPS lag |
| `SIM_GPS[1–4]_LCKTIME` | Delay in seconds before GPS acquires lock |
| `SIM_GPS[1–4]_NOISE` | Amplitude of the GPS vertical position error |
| `SIM_GPS[1–4]_NUMSATS` | Number of satellites GPS has in view |
| `SIM_GPS[1–4]_OPTIONS` | GPS Options bitmask |
| `SIM_GPS[1–4]_POS_X` | GPS antenna phase center position relative to the body frame origin (X-axis) |
| `SIM_GPS[1–4]_POS_Y` | GPS antenna phase center position relative to the body frame origin (Y-axis) |
| `SIM_GPS[1–4]_POS_Z` | GPS antenna phase center position relative to the body frame origin (Z-axis) |
| `SIM_GPS[1–4]_TYPE` | Sets the type of simulation used for GPS |
| `SIM_GPS[1–4]_UBXMDL` | Which u-blox receiver to simulate. Simple outputs all messages and ignores configuration; the other models are configured by the autopilot through the UBX configuration protocol and output only the messages they have been configured to output |
| `SIM_GPS[1–4]_VERR_X` | GPS Velocity Error Offsets in NED (X-axis) |
| `SIM_GPS[1–4]_VERR_Y` | GPS Velocity Error Offsets in NED (Y-axis) |
| `SIM_GPS[1–4]_VERR_Z` | GPS Velocity Error Offsets in NED (Z-axis) |
| `SIM_GPS_LOG_NUM` | Log number for GPS:update_file() |
| `SIM_GRPE_ENABLE`, `SIM_GRPS_ENABLE` | Allows you to enable (1) or disable (0) the gripper servo simulation |
| `SIM_GRPE_PIN` | The pin number that the gripper emp is connected to. (start at 1) |
| `SIM_GRPS_GRAB` | PWM value in microseconds sent to Gripper to initiate grabbing the cargo |
| `SIM_GRPS_PIN` | The pin number that the gripper servo is connected to. (start at 1) |
| `SIM_GRPS_RELEASE` | PWM value in microseconds sent to Gripper to release the cargo |
| `SIM_GRPS_REVERSE` | Reverse the closing direction. |
| `SIM_GYR1_BIAS_X` | First Gyro bias (X-axis) |
| `SIM_GYR1_BIAS_Y` | First Gyro bias (Y-axis) |
| `SIM_GYR1_BIAS_Z` | First Gyro bias (Z-axis) |
| `SIM_GYR[1–5]_SCALE_X` | scaling factors applied to simulated gyroscope (X-axis) |
| `SIM_GYR[1–5]_SCALE_Y` | scaling factors applied to simulated gyroscope (Y-axis) |
| `SIM_GYR[1–5]_SCALE_Z` | scaling factors applied to simulated gyroscope (Z-axis) |
| `SIM_GYR2_BIAS_X` | Second Gyro bias (X-axis) |
| `SIM_GYR2_BIAS_Y` | Second Gyro bias (Y-axis) |
| `SIM_GYR2_BIAS_Z` | Second Gyro bias (Z-axis) |
| `SIM_GYR3_BIAS_X` | Third Gyro bias (X-axis) |
| `SIM_GYR3_BIAS_Y` | Third Gyro bias (Y-axis) |
| `SIM_GYR3_BIAS_Z` | Third Gyro bias (Z-axis) |
| `SIM_GYR4_BIAS_X` | Fourth Gyro bias (X-axis) |
| `SIM_GYR4_BIAS_Y` | Fourth Gyro bias (Y-axis) |
| `SIM_GYR4_BIAS_Z` | Fourth Gyro bias (Z-axis) |
| `SIM_GYR5_BIAS_X` | Fifth Gyro bias (X-axis) |
| `SIM_GYR5_BIAS_Y` | Fifth Gyro bias (Y-axis) |
| `SIM_GYR5_BIAS_Z` | Fifth Gyro bias (Z-axis) |
| `SIM_GYR_FAIL_MSK` | Determines if the gyro reading updates are stopped when for an IMU simulated failure by ACCELx_FAIL params |
| `SIM_GYR_FILE_RW` | Read and write gyro data to/from files |
| `SIM_IE24_ENABLE` | Allows you to enable (1) or disable (0) the FuelCell simulator |
| `SIM_IE24_ERROR` | Explicitly specify an error code to send to the generator |
| `SIM_IE24_STATE` | Explicitly specify a state for the generator to be in |
| `SIM_IMUT[1–5]_ACC1_X` | This is the applied simulated acceleration to the 1st accelerometer (X-axis) |
| `SIM_IMUT[1–5]_ACC1_Y` | This is the applied simulated acceleration to the 1st accelerometer (Y-axis) |
| `SIM_IMUT[1–5]_ACC1_Z` | This is the applied simulated acceleration to the 1st accelerometer (Z-axis) |
| `SIM_IMUT[1–5]_ACC2_X` | This is the applied simulated acceleration to the 2nd accelerometer (X-axis) |
| `SIM_IMUT[1–5]_ACC2_Y` | This is the applied simulated acceleration to the 2nd accelerometer (Y-axis) |
| `SIM_IMUT[1–5]_ACC2_Z` | This is the applied simulated acceleration to the 2nd accelerometer (Z-axis) |
| `SIM_IMUT[1–5]_ACC3_X` | This is the applied simulated acceleration to the 3rd accelerometer (X-axis) |
| `SIM_IMUT[1–5]_ACC3_Y` | This is the applied simulated acceleration to the 3rd accelerometer (Y-axis) |
| `SIM_IMUT[1–5]_ACC3_Z` | This is the applied simulated acceleration to the 3rd accelerometer (Z-axis) |
| `SIM_IMUT[1–5]_ENABLE` | Enable the injection of temperature disturbance to the accelerometer and gyroscope data to simulate temperature calibration |
| `SIM_IMUT[1–5]_GYR1_X` | This is the applied simulated angular rate to the 1st gyroscope (X-axis) |
| `SIM_IMUT[1–5]_GYR1_Y` | This is the applied simulated angular rate to the 1st gyroscope (Y-axis) |
| `SIM_IMUT[1–5]_GYR1_Z` | This is the applied simulated angular rate to the 1st gyroscope (Z-axis) |
| `SIM_IMUT[1–5]_GYR2_X` | This is the applied simulated angular rate to the 2nd gyroscope (X-axis) |
| `SIM_IMUT[1–5]_GYR2_Y` | This is the applied simulated angular rate to the 2nd gyroscope (Y-axis) |
| `SIM_IMUT[1–5]_GYR2_Z` | This is the applied simulated angular rate to the 2nd gyroscope (Z-axis) |
| `SIM_IMUT[1–5]_GYR3_X` | This is the applied simulated angular rate to the 3rd gyroscope (X-axis) |
| `SIM_IMUT[1–5]_GYR3_Y` | This is the applied simulated angular rate to the 3rd gyroscope (Y-axis) |
| `SIM_IMUT[1–5]_GYR3_Z` | This is the applied simulated angular rate to the 3rd gyroscope (Z-axis) |
| `SIM_IMUT[1–5]_TMAX` | The maximum simulated temperature that the calibration is valid for. This must be at least 10 degrees above TMIN for calibration |
| `SIM_IMUT[1–5]_TMIN` | The minimum simulated temperature that the calibration is valid for |
| `SIM_IMUT_END` | Ending IMU temperature of a curve |
| `SIM_IMUT_FIXED` | IMU fixed temperature by user |
| `SIM_IMUT_START` | Starting IMU temperature of a curve |
| `SIM_IMUT_TCONST` | IMU temperature time constant of the curve |
| `SIM_IMU_COUNT` | Number of simulated IMUs to create |
| `SIM_IMU_ORIENT` | Simulated orientation of the IMUs |
| `SIM_IMU_POS_X` | XYZ position of the IMU accelerometer relative to the body frame origin (X-axis) |
| `SIM_IMU_POS_Y` | XYZ position of the IMU accelerometer relative to the body frame origin (Y-axis) |
| `SIM_IMU_POS_Z` | XYZ position of the IMU accelerometer relative to the body frame origin (Z-axis) |
| `SIM_INIT_ALT_OFS` | GPS initial alt offset from origin |
| `SIM_INIT_LAT_OFS` | GPS initial lat offset from origin |
| `SIM_INIT_LON_OFS` | GPS initial lon offset from origin |
| `SIM_INS_THR_MIN` | Minimum throttle for simulated ins noise |
| `SIM_JSON_MASTER` | the instance number to take servos from |
| `SIM_LED_LAYOUT` | LED layout config value |
| `SIM_LOOP_DELAY` | Extra time delay per main loop |
| `SIM_MAG1_DEVID` | Device ID of simulated compass 1 |
| `SIM_MAG[1–3]_DIA_X` | DIA_X in the magnetometer soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `SIM_MAG[1–3]_DIA_Y` | DIA_Y in the magnetometer soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `SIM_MAG[1–3]_DIA_Z` | DIA_Z in the magnetometer soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `SIM_MAG1_FAIL` | Simulated failure of MAG1 |
| `SIM_MAG[1–3]_ODI_X` | ODI_X in the magnetometer soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `SIM_MAG[1–3]_ODI_Y` | ODI_Y in the magnetometer soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `SIM_MAG[1–3]_ODI_Z` | ODI_Z in the magnetometer soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `SIM_MAG[1–3]_OFS_X` | Magnetometer offset injected into the simulation (X-axis) |
| `SIM_MAG[1–3]_OFS_Y` | Magnetometer offset injected into the simulation (Y-axis) |
| `SIM_MAG[1–3]_OFS_Z` | Magnetometer offset injected into the simulation (Z-axis) |
| `SIM_MAG1_ORIENT` | MAG1 external compass orientation |
| `SIM_MAG1_SCALING` | Scale the compass 1 to simulate sensor scale factor errors |
| `SIM_MAG2_DEVID` | Device ID of simulated compass 2 |
| `SIM_MAG2_FAIL` | Simulated failure of MAG2 |
| `SIM_MAG2_ORIENT` | MAG2 external compass orientation |
| `SIM_MAG2_SCALING` | Scale the compass 2 to simulate sensor scale factor errors |
| `SIM_MAG3_DEVID` | Device ID of simulated compass 3 |
| `SIM_MAG3_FAIL` | Simulated failure of MAG3 |
| `SIM_MAG3_ORIENT` | MAG3 external compass orientation |
| `SIM_MAG3_SCALING` | Scale the compass 3 to simulate sensor scale factor errors |
| `SIM_MAG4_DEVID` | Device ID of simulated compass 4 |
| `SIM_MAG5_DEVID` | Device ID of simulated compass 5 |
| `SIM_MAG6_DEVID` | Device ID of simulated compass 6 |
| `SIM_MAG7_DEVID` | Device ID of simulated compass 7 |
| `SIM_MAG8_DEVID` | Device ID of simulated compass 8 |
| `SIM_MAG_ALY_HGT` | Height above ground where anomally strength has decayed to 1/8 of the ground level value |
| `SIM_MAG_ALY_X` | Simulates localized magnetic field distortions at ground level that decays with altitude. (X-axis) |
| `SIM_MAG_ALY_Y` | Simulates localized magnetic field distortions at ground level that decays with altitude. (Y-axis) |
| `SIM_MAG_ALY_Z` | Simulates localized magnetic field distortions at ground level that decays with altitude. (Z-axis) |
| `SIM_MAG_DELAY` | Magnetometer measurement delay |
| `SIM_MAG_MOT_X` | Simulates distortion of magnetometer readings caused by motor current (X-axis) |
| `SIM_MAG_MOT_Y` | Simulates distortion of magnetometer readings caused by motor current (Y-axis) |
| `SIM_MAG_MOT_Z` | Simulates distortion of magnetometer readings caused by motor current (Z-axis) |
| `SIM_MAG_RND` | Scaling factor for simulated vibration from motors |
| `SIM_MAG_SAVE_IDS` | This forces saving of compass devids on startup so that simulated compasses start as calibrated |
| `SIM_ODOM_ENABLE` | SITL odometry enabl |
| `SIM_OH_MASK` | channels which are passed through to actual hardware when running sim on actual hardware |
| `SIM_OH_RELAY_MSK` | Allow relay output operation when running SIM-on-hardware |
| `SIM_OPOS_ALT` | Specifies vehicle's startup altitude (AMSL) |
| `SIM_OPOS_HDG` | Specifies vehicle's startup heading (0-360) |
| `SIM_OPOS_LAT` | Specifies vehicle's startup latitude |
| `SIM_OPOS_LNG` | Specifies vehicle's startup longitude |
| `SIM_OSD_COLUMNS` | Simulated OSD number of text columns |
| `SIM_OSD_ROWS` | Simulated OSD number of text rows |
| `SIM_PARA_ENABLE` | Allows you to enable (1) or disable (0) the Parachute simulation |
| `SIM_PARA_PIN` | The pin number that the Parachute pyrotechnics are connected to. (start at 1) |
| `SIM_PIN_MASK` | SITL GPIO emulation |
| `SIM_PLD_ALT_LMT` | Precland device maximum range altitude |
| `SIM_PLD_DIST_LMT` | Precland device maximum lateral range |
| `SIM_PLD_ENABLE` | Allows you to enable (1) or disable (0) the Preland simulation |
| `SIM_PLD_HEIGHT` | Precland device center's height above SITL origin. Assumes a 2x2m square as station base |
| `SIM_PLD_LAT` | Precland device center's latitude |
| `SIM_PLD_LON` | Precland device center's longitude |
| `SIM_PLD_OPTIONS` | SIM_Precland extra options |
| `SIM_PLD_ORIENT` | Precland device orientation vector |
| `SIM_PLD_RATE` | Precland device rate. e.g led patter refresh rate, RF message rate, etc. |
| `SIM_PLD_SHIP` | This makes the position of the landing beacon follow the simulated ship from SIM_SHIP. The ship movement is controlled with the SIM_SHIP parameters |
| `SIM_PLD_TYPE` | Precland device radiance type: it can be a cylinder, a cone, or a sphere. |
| `SIM_PLD_YAW` | Precland device systems rotation from north |
| `SIM_RATE_HZ` | SITL Loop rate |
| `SIM_RC_CHANCOUNT` | SITL RC channel count |
| `SIM_RC_FAIL` | Allows you to emulate rc failures in sim |
| `SIM_RFL_OPTS` | Bitmask of FlightAxis options |
| `SIM_RFL_SAMPLEHZ` | FlightAxis IMU synthetic sample rate |
| `SIM_RICH_CTRL` | The pin number that the RichenPower spinner servo is connected to. (start at 1) |
| `SIM_RICH_ENABLE` | Allows you to enable (1) or disable (0) the RichenPower simulator |
| `SIM_SAIL_TYPE` | 0: mainsail with sheet, 1: directly actuated wing |
| `SIM_SB_ALT_TARG` | altitude target |
| `SIM_SB_ARM_LEN` | distance from center of mass to one motor |
| `SIM_SB_CLMB_RT` | target climb rate |
| `SIM_SB_COL` | center of lift position above CoG |
| `SIM_SB_DRAG_FWD` | drag on X axis |
| `SIM_SB_DRAG_SIDE` | drag on Y axis |
| `SIM_SB_DRAG_UP` | drag on Z axis |
| `SIM_SB_FLR` | amount of additional lift generated by the helper balloon (for the purpose of ascent), as a proportion of the 'neutral buoyancy' lift |
| `SIM_SB_HMASS` | mass of lifting gas |
| `SIM_SB_MASS` | mass of blimp not including lifting gas |
| `SIM_SB_MOI_PITCH` | moment of inertia in pitch |
| `SIM_SB_MOI_ROLL` | moment of inertia in roll |
| `SIM_SB_MOI_YAW` | moment of inertia in yaw |
| `SIM_SB_MOT_ANG` | maximum motor tilt angle |
| `SIM_SB_MOT_THST` | thrust at max throttle for one motor |
| `SIM_SB_WVANE` | center of drag for weathervaning |
| `SIM_SB_YAW_RT` | maximum yaw rate with full left throttle at target altitude |
| `SIM_SERVO_DELAY` | servo delay |
| `SIM_SERVO_FILTER` | servo filter |
| `SIM_SERVO_SPEED` | servo speed (time for 60 degree deflection). If DELAY and FILTER are not set then this is converted to a 1p lowpass filter. If DELAY or FILTER are set then this is treated as a rate of change limit |
| `SIM_SHIP_DSIZE` | Size of the ship's deck |
| `SIM_SHIP_ENABLE` | Enable ship landing simulation |
| `SIM_SHIP_OFS_X` | Defines the offset of the ship's landing pad w.r.t. the ship's origin, i.e. where the beacon is placed on the ship (X-axis) |
| `SIM_SHIP_OFS_Y` | Defines the offset of the ship's landing pad w.r.t. the ship's origin, i.e. where the beacon is placed on the ship (Y-axis) |
| `SIM_SHIP_OFS_Z` | Defines the offset of the ship's landing pad w.r.t. the ship's origin, i.e. where the beacon is placed on the ship (Z-axis) |
| `SIM_SHIP_PSIZE` | Diameter of the circle the ship is traveling on |
| `SIM_SHIP_SPEED` | Speed of the ship |
| `SIM_SHIP_SYSID` | System ID of the ship |
| `SIM_SHOVE_TIME` | Force to the vehicle over a period of time |
| `SIM_SHOVE_X` | Acceleration of shove to vehicle in x axis |
| `SIM_SHOVE_Y` | Acceleration of shove to vehicle in y axis |
| `SIM_SHOVE_Z` | Acceleration of shove to vehicle in z axis |
| `SIM_SLUP_DRAG` | Slung Payload drag coefficient. Higher values increase drag and slow the payload more quickly |
| `SIM_SLUP_ENABLE` | Slung Payload Sim enable/disable |
| `SIM_SLUP_LINELEN` | Slung Payload line length in meters |
| `SIM_SLUP_SYSID` | Slung Payload MAVLink system id to distinguish it from others on the same network |
| `SIM_SLUP_WEIGHT` | Slung Payload weight in kg |
| `SIM_SONAR_GLITCH` | Probablility a sonar glitch would happen |
| `SIM_SONAR_OFFSET` | Sonar measurement offset, in meters. Can be used for error injection. |
| `SIM_SONAR_POS_X` | XYZ position of the sonar relative to the body frame origin (X-axis) |
| `SIM_SONAR_POS_Y` | XYZ position of the sonar relative to the body frame origin (Y-axis) |
| `SIM_SONAR_POS_Z` | XYZ position of the sonar relative to the body frame origin (Z-axis) |
| `SIM_SONAR_RND` | Scaling factor for simulated sonar noise |
| `SIM_SONAR_ROT` | Sonar rotation from rotations enumeration |
| `SIM_SONAR_SCALE` | Sonar conversion scale from distance to voltage |
| `SIM_SPEEDUP` | Runs the simulation at multiples of normal speed. Do not use if realtime physics, like RealFlight, is being used |
| `SIM_SPR_ENABLE` | Allows you to enable (1) or disable (0) the Sprayer simulation |
| `SIM_SPR_PUMP` | The pin number that the Sprayer pump is connected to. (start at 1) |
| `SIM_SPR_SPIN` | The pin number that the Sprayer spinner servo is connected to. (start at 1) |
| `SIM_TA_ENABLE` | Allows you to enable (1) or disable (0) the simulated tonealarm |
| `SIM_TEMP_BFACTOR` | A pressure change with temperature that closely matches what has been observed with a ICM-20789 |
| `SIM_TEMP_BRD_OFF` | Barometer board temperature offset from atmospheric temperature |
| `SIM_TEMP_START` | Baro start temperature |
| `SIM_TEMP_TCONST` | Barometer warmup temperature time constant |
| `SIM_TERRAIN` | Enable using terrain for height |
| `SIM_TETH_DENSITY` | Linear mass density of the tether wire |
| `SIM_TETH_DMPCNST` | Damping constant for the tether to simulate resistance based on change in stretch |
| `SIM_TETH_ENABLE` | Enable or disable the tether simulation |
| `SIM_TETH_LINELEN` | Maximum length of the tether line in meters |
| `SIM_TETH_SPGCNST` | Spring constant for the tether to simulate elastic forces when stretched beyond its maximum length |
| `SIM_TETH_STUCK` | Enable or disable a stuck tether simulation |
| `SIM_TETH_SYSID` | MAVLink system ID for the tether simulation, used to distinguish it from other systems on the network |
| `SIM_THML_SCENARI` | Scenario for thermalling simulation, for soaring |
| `SIM_TIDE_DIR` | Tide direction wave is coming from |
| `SIM_TIDE_SPEED` | Tide speed in simulation |
| `SIM_TIME_JITTER` | Upper limit of random jitter in loop time |
| `SIM_TWIST_TIME` | Time that twist is applied on the vehicle |
| `SIM_TWIST_X` | Rotational acceleration of twist x axis |
| `SIM_TWIST_Y` | Rotational acceleration of twist y axis |
| `SIM_TWIST_Z` | Rotational acceleration of twist z axis |
| `SIM_UART_LOSS` | Sets percentage of outgoing byte loss on UARTs |
| `SIM_VIB_FREQ_X` | Frequency of vibration applied to IMU readings in SITL (X-axis) |
| `SIM_VIB_FREQ_Y` | Frequency of vibration applied to IMU readings in SITL (Y-axis) |
| `SIM_VIB_FREQ_Z` | Frequency of vibration applied to IMU readings in SITL (Z-axis) |
| `SIM_VIB_MOT_HMNC` | Motor harmonics generated in SITL |
| `SIM_VIB_MOT_MASK` | Motor mask, allowing external simulators to mark motors |
| `SIM_VIB_MOT_MAX` | Max frequency to use as baseline for adding motor noise for the gyros and accels |
| `SIM_VIB_MOT_MULT` | Amplitude scaling of motor noise relative to gyro/accel noise |
| `SIM_VICON_FAIL` | SITL vicon failure |
| `SIM_VICON_GLIT_X` | SITL vicon position glitch North |
| `SIM_VICON_GLIT_Y` | SITL vicon position glitch East |
| `SIM_VICON_GLIT_Z` | SITL vicon position glitch Down |
| `SIM_VICON_POS_X` | SITL vicon position on vehicle in Forward direction |
| `SIM_VICON_POS_Y` | SITL vicon position on vehicle in Right direction |
| `SIM_VICON_POS_Z` | SITL vicon position on vehicle in Down direction |
| `SIM_VICON_P_SD` | SITL vicon position standard deviation for gaussian noise |
| `SIM_VICON_QUAL` | SITL vicon odometry quality field sent in MAVLink ODOMETRY message (-1=failure, 0=unknown, 1-100=quality) |
| `SIM_VICON_RATE` | SITL vicon rate |
| `SIM_VICON_TMASK` | SITL vicon messages sent |
| `SIM_VICON_VGLI_X` | SITL vicon velocity glitch North |
| `SIM_VICON_VGLI_Y` | SITL vicon velocity glitch East |
| `SIM_VICON_VGLI_Z` | SITL vicon velocity glitch Down |
| `SIM_VICON_V_SD` | SITL vicon velocity standard deviation for gaussian noise |
| `SIM_VICON_YAW` | SITL vicon yaw angle in earth frame |
| `SIM_VICON_YAWERR` | SITL vicon yaw added to reported yaw sent to vehicle |
| `SIM_VOLZ_ENA` | Allows you to enable (1) or disable (0) the Volz simulator |
| `SIM_VOLZ_FMASK` | fail servo at current position. Channel 1 is bit 0. |
| `SIM_VOLZ_MASK` | mask of servo output channels to override with values from Volz protocol. Note these are indexed from 0 - so channel 3 (usually throttle) has value 4 in this bitmask (1&lt;&lt;2). |
| `SIM_WAVE_AMP` | Wave amplitude in SITL |
| `SIM_WAVE_DIR` | Direction wave is coming from |
| `SIM_WAVE_ENABLE` | Wave enable and modes |
| `SIM_WAVE_LENGTH` | Wave length in SITL |
| `SIM_WAVE_SPEED` | Wave speed in SITL |
| `SIM_WIND_DIR` | Allows you to set wind direction (true deg) in sim |
| `SIM_WIND_DIR_Z` | Allows you to set vertical wind direction (true deg) in sim. 0 means pure horizontal wind. 90 means pure updraft. |
| `SIM_WIND_SPD` | Allows you to emulate wind in sim |
| `SIM_WIND_T` | Selects how wind varies from surface to WIND_T_ALT |
| `SIM_WIND_TC` | this controls the time over which wind changes take effect |
| `SIM_WIND_TURB` | Allows you to emulate random wind variations in sim |
| `SIM_WIND_T_ALT` | Altitude at which wind reaches full strength, decaying from full strength as altitude lowers to ground level |
| `SIM_WIND_T_COEF` | For linear wind profile,wind is reduced by (Altitude-WIND_T_ALT) x this value |
| `SIM_WOW_PIN` | SITL set this simulated pin to true if vehicle is on ground |

