---
title: Inherited parameters — Attitude and compass
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/ardupilot-attitude/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

{% capture context %}
These are inherited ArduPilot library descriptions from the bundled Rover reference. They are lookup information, not Vektor commissioning instructions. The catalog deliberately omits inherited defaults, advisory limits, units and enumerations because the library revision is not established. Aircraft, Rover and simulator references in the original descriptions may not apply. Check that the connected controller actually advertises the parameter, and use the Vektor procedure for the task.
{% endcapture %}
{% include admonition.html type="compatibility" title="Inherited does not mean active" body=context %}

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Attitude and heading reference

Orientation and estimator selection affect the heading and attitude used by navigation. Confirm board orientation rather than tuning the controller to compensate for an incorrect estimate.

19 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `AHRS_COMP_BETA` | This controls the time constant for the cross-over frequency used to fuse AHRS (airspeed and heading) and GPS data to estimate ground velocity. Time constant is 0.1/beta. A larger time constant will use GPS data less and a small time constant will use air data less. |
| `AHRS_EKF_TYPE` | Selects the navigation Kalman filter used for attitude and position estimation. |
| `AHRS_GPS_GAIN` | This controls how much to use the GPS to correct the attitude. This should never be set to zero for a plane as it would result in the plane losing control in turns. For a plane please use the default value of 1.0. |
| `AHRS_GPS_MINSATS` | Minimum number of satellites visible to use GPS for velocity based corrections attitude correction. This defaults to 6, which is about the point at which the velocity numbers from a GPS become too unreliable for accurate correction of the accelerometers. |
| `AHRS_GPS_USE` | This controls whether to use dead-reckoning or GPS based navigation. If set to 0 then the GPS won't be used for navigation, and only dead reckoning will be used. A value of zero should never be used for normal flight. Currently this affects only the DCM-based AHRS: the EKF uses GPS according to its own parameters. A value of 2 means to use GPS for height as well as position - both in DCM estimation and when determining altitude-above-home. |
| `AHRS_OPTIONS` | This controls optional AHRS behaviour. Setting DisableDCMFallbackFW will change the AHRS behaviour for fixed wing aircraft in fly-forward flight to not fall back to DCM when the EKF stops navigating. Setting DisableDCMFallbackVTOL will change the AHRS behaviour for fixed wing aircraft in non fly-forward (VTOL) flight to not fall back to DCM when the EKF stops navigating. Setting DontDisableAirspeedUsingEKF disables the EKF based innovation check for airspeed consistency. Setting AutoRecordOrigin will auto-save the EKF origin to parameters when it becomes valid. |
| `AHRS_ORIENTATION` | Overall board orientation relative to the standard orientation for the board type. This rotates the IMU and compass readings to allow the board to be oriented in your vehicle at any 90 or 45 degree angle. The label for each option is specified in the order of rotations for that orientation. This option takes affect on next boot. After changing you will need to re-level your vehicle. Supported custom rotations depend on the controller. Check for a CUSTOM (100) rotation to set the AHRS_CUSTOM_ROLL/PIT/YAW angles for AHRS orientation, or for Custom 1 and Custom 2, with CUST_ROT1_ROLL/PIT/YAW or CUST_ROT2_ROLL/PIT/YAW angles. |
| `AHRS_ORIGIN_ALT` | AHRS last origin altitude in meters |
| `AHRS_ORIGIN_LAT` | AHRS last origin latitude in degrees |
| `AHRS_ORIGIN_LON` | AHRS last origin longitude in degrees |
| `AHRS_ORIG_ALT` | AHRS/EKF origin will be set to this altitude (in meters above sea level) if not already set |
| `AHRS_ORIG_LAT` | AHRS/EKF origin will be set to this latitude if not already set |
| `AHRS_ORIG_LON` | AHRS/EKF origin will be set to this longitude if not already set |
| `AHRS_RP_P` | This controls how fast the accelerometers correct the attitude |
| `AHRS_TRIM_X` | Compensates for the roll angle difference between the control board and the frame. Positive values make the vehicle roll right. |
| `AHRS_TRIM_Y` | Compensates for the pitch angle difference between the control board and the frame. Positive values make the vehicle pitch up/back. |
| `AHRS_TRIM_Z` | Not Used |
| `AHRS_WIND_MAX` | This sets the maximum allowable difference between ground speed and airspeed. A value of zero means to use the airspeed as is. This allows the plane to cope with a failing airspeed sensor by clipping it to groundspeed plus/minus this limit. See ARSPD_OPTIONS and ARSPD_WIND_MAX to disable airspeed sensors. |
| `AHRS_YAW_P` | This controls the weight the compass or GPS has on the heading. A higher value means the heading will track the yaw source (GPS or compass) more rapidly. |

## Compass

Calibration, sensor selection, orientation and interference affect Heading Hold as well as DP. Use [Calibrate the compass]({{ '/manual/compass-calibration/' | relative_url }}) before considering advanced settings. Device IDs and calibration matrices are normally generated, not manually tuned.

84 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `COMPASS_AUTODEC` | Enable or disable the automatic calculation of the declination based on gps location |
| `COMPASS_AUTO_ROT` | When enabled this will automatically check the orientation of compasses on successful completion of compass calibration. If set to 2 then external compasses will have their orientation automatically corrected. |
| `COMPASS_CAL_FIT` | This controls the fitness level required for a successful compass calibration. A lower value makes for a stricter fit (less likely to pass). This is the value used for the primary magnetometer. Other magnetometers get double the value. |
| `COMPASS_DEC` | An angle to compensate between the true north and magnetic north |
| `COMPASS_DEV_ID`, `COMPASS_DEV_ID[2–8]` | Device ID for this compass instance. Automatically detected; do not set manually. |
| `COMPASS_DIA2_X` | DIA_X in the compass2 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA2_Y` | DIA_Y in the compass2 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA2_Z` | DIA_Z in the compass2 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA3_X` | DIA_X in the compass3 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA3_Y` | DIA_Y in the compass3 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA3_Z` | DIA_Z in the compass3 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA_X` | DIA_X in the compass soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA_Y` | DIA_Y in the compass soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DIA_Z` | DIA_Z in the compass soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_DISBLMSK` | This is a bitmask of driver types to disable. If a driver type is set in this mask then that driver will not try to find a sensor at startup |
| `COMPASS_ENABLE` | Setting this to Enabled(1) will enable the compass. Setting this to Disabled(0) will disable the compass. Note that this is separate from COMPASS_USE. This will enable the low level senor, and will enable logging of magnetometer data. To use the compass for navigation you must also set COMPASS_USE to 1. |
| `COMPASS_EXTERN2` | Configure second compass so it is attached externally. This is auto-detected on most boards. If set to 0 or 1 then auto-detection by bus connection can override the value. If set to 2 then auto-detection will be disabled. |
| `COMPASS_EXTERN3` | Configure third compass so it is attached externally. This is auto-detected on most boards. If set to 0 or 1 then auto-detection by bus connection can override the value. If set to 2 then auto-detection will be disabled. |
| `COMPASS_EXTERNAL` | Configure compass so it is attached externally. This is auto-detected on most boards. Set to 1 if the compass is externally connected. When externally connected the COMPASS_ORIENT option operates independently of the AHRS_ORIENTATION board orientation option. If set to 0 or 1 then auto-detection by bus connection can override the value. If set to 2 then auto-detection will be disabled. |
| `COMPASS_FLTR_RNG` | This sets the range around the average value that new samples must be within to be accepted. This can help reduce the impact of noise on sensors that are on long I2C cables. The value is a percentage from the average value. A value of zero disables this filter. |
| `COMPASS_LEARN` | Enable or disable the automatic learning of compass offsets. EKF-Learning uses the offsets learnt by the active EKF state estimator; those offsets are saved when you disarm the vehicle, and it does nothing on firmware built without the CompassLearnCopyFromEKF feature. If InFlight learning is enabled then the compass will automatically start learning once a flight starts (must be armed). While InFlight learning is running you cannot use position control modes. |
| `COMPASS_MOT2_X` | Multiplied by the current throttle and added to compass2's x-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT2_Y` | Multiplied by the current throttle and added to compass2's y-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT2_Z` | Multiplied by the current throttle and added to compass2's z-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT3_X` | Multiplied by the current throttle and added to compass3's x-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT3_Y` | Multiplied by the current throttle and added to compass3's y-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT3_Z` | Multiplied by the current throttle and added to compass3's z-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOTCT` | Set motor interference compensation type to disabled, throttle or current. Do not change manually. |
| `COMPASS_MOT_X` | Multiplied by the current throttle and added to the compass's x-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT_Y` | Multiplied by the current throttle and added to the compass's y-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_MOT_Z` | Multiplied by the current throttle and added to the compass's z-axis values to compensate for motor interference (Offset per Amp or at Full Throttle) |
| `COMPASS_ODI2_X` | ODI_X in the compass2 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI2_Y` | ODI_Y in the compass2 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI2_Z` | ODI_Z in the compass2 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI3_X` | ODI_X in the compass3 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI3_Y` | ODI_Y in the compass3 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI3_Z` | ODI_Z in the compass3 soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI_X` | ODI_X in the compass soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI_Y` | ODI_Y in the compass soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_ODI_Z` | ODI_Z in the compass soft-iron calibration matrix: [[DIA_X, ODI_X, ODI_Y], [ODI_X, DIA_Y, ODI_Z], [ODI_Y, ODI_Z, DIA_Z]] |
| `COMPASS_OFFS_MAX` | This sets the maximum allowed compass offset in calibration and arming checks |
| `COMPASS_OFS2_X` | Offset to be added to compass2's x-axis values to compensate for metal in the frame |
| `COMPASS_OFS2_Y` | Offset to be added to compass2's y-axis values to compensate for metal in the frame |
| `COMPASS_OFS2_Z` | Offset to be added to compass2's z-axis values to compensate for metal in the frame |
| `COMPASS_OFS3_X` | Offset to be added to compass3's x-axis values to compensate for metal in the frame |
| `COMPASS_OFS3_Y` | Offset to be added to compass3's y-axis values to compensate for metal in the frame |
| `COMPASS_OFS3_Z` | Offset to be added to compass3's z-axis values to compensate for metal in the frame |
| `COMPASS_OFS_X` | Offset to be added to the compass x-axis values to compensate for metal in the frame |
| `COMPASS_OFS_Y` | Offset to be added to the compass y-axis values to compensate for metal in the frame |
| `COMPASS_OFS_Z` | Offset to be added to the compass z-axis values to compensate for metal in the frame |
| `COMPASS_OPTIONS` | This sets options to change the behaviour of the compass |
| `COMPASS_ORIENT` | The orientation of the first external compass relative to the vehicle frame. This value will be ignored unless this compass is set as an external compass. When set correctly in the northern hemisphere, pointing the nose and right side down should increase the MagX and MagY values respectively. Rolling the vehicle upside down should decrease the MagZ value. For southern hemisphere, switch increase and decrease. NOTE: For internal compasses, AHRS_ORIENT is used. The label for each option is specified in the order of rotations for that orientation. Supported custom rotations depend on the controller. Check for a CUSTOM (100) rotation to set the COMPASS_CUS_ROLL/PIT/YAW angles for Compass orientation, or for Custom 1 and Custom 2, with CUST_1_ROLL/PIT/YAW or CUST_2_ROLL/PIT/YAW angles. |
| `COMPASS_ORIENT2` | The orientation of a second external compass relative to the vehicle frame. This value will be ignored unless this compass is set as an external compass. When set correctly in the northern hemisphere, pointing the nose and right side down should increase the MagX and MagY values respectively. Rolling the vehicle upside down should decrease the MagZ value. For southern hemisphere, switch increase and decrease. NOTE: For internal compasses, AHRS_ORIENT is used. The label for each option is specified in the order of rotations for that orientation. Supported custom rotations depend on the controller. Check for a CUSTOM (100) rotation to set the COMPASS_CUS_ROLL/PIT/YAW angles for Compass orientation, or for Custom 1 and Custom 2, with CUST_1_ROLL/PIT/YAW or CUST_2_ROLL/PIT/YAW angles. |
| `COMPASS_ORIENT3` | The orientation of a third external compass relative to the vehicle frame. This value will be ignored unless this compass is set as an external compass. When set correctly in the northern hemisphere, pointing the nose and right side down should increase the MagX and MagY values respectively. Rolling the vehicle upside down should decrease the MagZ value. For southern hemisphere, switch increase and decrease. NOTE: For internal compasses, AHRS_ORIENT is used. The label for each option is specified in the order of rotations for that orientation. Supported custom rotations depend on the controller. Check for a CUSTOM (100) rotation to set the COMPASS_CUS_ROLL/PIT/YAW angles for Compass orientation, or for Custom 1 and Custom 2, with CUST_1_ROLL/PIT/YAW or CUST_2_ROLL/PIT/YAW angles. |
| `COMPASS_PMOT1_X` | Compensation for X axis of motor1 |
| `COMPASS_PMOT1_Y` | Compensation for Y axis of motor1 |
| `COMPASS_PMOT1_Z` | Compensation for Z axis of motor1 |
| `COMPASS_PMOT2_X` | Compensation for X axis of motor2 |
| `COMPASS_PMOT2_Y` | Compensation for Y axis of motor2 |
| `COMPASS_PMOT2_Z` | Compensation for Z axis of motor2 |
| `COMPASS_PMOT3_X` | Compensation for X axis of motor3 |
| `COMPASS_PMOT3_Y` | Compensation for Y axis of motor3 |
| `COMPASS_PMOT3_Z` | Compensation for Z axis of motor3 |
| `COMPASS_PMOT4_X` | Compensation for X axis of motor4 |
| `COMPASS_PMOT4_Y` | Compensation for Y axis of motor4 |
| `COMPASS_PMOT4_Z` | Compensation for Z axis of motor4 |
| `COMPASS_PMOT_EN` | This enables per-motor compass corrections |
| `COMPASS_PMOT_EXP` | This is the exponential correction for the power output of the motor for per-motor compass correction |
| `COMPASS_PRIO1_ID` | Compass device id with 1st order priority, set automatically if 0. Reboot required after change. |
| `COMPASS_PRIO2_ID` | Compass device id with 2nd order priority, set automatically if 0. Reboot required after change. |
| `COMPASS_PRIO3_ID` | Compass device id with 3rd order priority, set automatically if 0. Reboot required after change. |
| `COMPASS_SCALE` | Scaling factor for first compass to compensate for sensor scaling errors. If this is 0 then no scaling is done |
| `COMPASS_SCALE2` | Scaling factor for 2nd compass to compensate for sensor scaling errors. If this is 0 then no scaling is done |
| `COMPASS_SCALE3` | Scaling factor for 3rd compass to compensate for sensor scaling errors. If this is 0 then no scaling is done |
| `COMPASS_USE` | Enable or disable the use of the compass (instead of the GPS) for determining heading |
| `COMPASS_USE2` | Enable or disable the secondary compass for determining heading. |
| `COMPASS_USE3` | Enable or disable the tertiary compass for determining heading. |

## Inertial sensors

Gyroscopes and accelerometers support attitude and motion estimates. Use [Calibration]({{ '/app/hardware-calibration/' | relative_url }}) and check sensor health. Aircraft-specific filters and harmonic-notch settings are not automatically applicable to a boat.

246 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `INS[4–5]_ACCOFFS_X`, `INS_ACCOFFS_X` | Accelerometer offsets of X axis. This is setup using the acceleration calibration or level operations |
| `INS[4–5]_ACCOFFS_Y`, `INS_ACCOFFS_Y` | Accelerometer offsets of Y axis. This is setup using the acceleration calibration or level operations |
| `INS[4–5]_ACCOFFS_Z`, `INS_ACCOFFS_Z` | Accelerometer offsets of Z axis. This is setup using the acceleration calibration or level operations |
| `INS[4–5]_ACCSCAL_X`, `INS_ACCSCAL_X` | Accelerometer scaling of X axis. Calculated during acceleration calibration routine |
| `INS[4–5]_ACCSCAL_Y`, `INS_ACCSCAL_Y` | Accelerometer scaling of Y axis Calculated during acceleration calibration routine |
| `INS[4–5]_ACCSCAL_Z`, `INS_ACCSCAL_Z` | Accelerometer scaling of Z axis Calculated during acceleration calibration routine |
| `INS[4–5]_ACC_CALTEMP` | Temperature that the accelerometer was calibrated at |
| `INS[4–5]_ACC_ID`, `INS_ACC_ID` | Accelerometer sensor ID, taking into account its type, bus and instance |
| `INS[4–5]_GYROFFS_X`, `INS_GYROFFS_X` | Gyro sensor offsets of X axis. This is setup on each boot during gyro calibrations |
| `INS[4–5]_GYROFFS_Y`, `INS_GYROFFS_Y` | Gyro sensor offsets of Y axis. This is setup on each boot during gyro calibrations |
| `INS[4–5]_GYROFFS_Z`, `INS_GYROFFS_Z` | Gyro sensor offsets of Z axis. This is setup on each boot during gyro calibrations |
| `INS[4–5]_GYR_CALTEMP` | Temperature that the gyroscope was calibrated at |
| `INS[4–5]_GYR_ID`, `INS_GYR_ID` | Gyro sensor ID, taking into account its type, bus and instance |
| `INS[4–5]_POS_X`, `INS_POS1_X` | X position of the first IMU Accelerometer in body frame. Positive X is forward of the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS[4–5]_POS_Y`, `INS_POS1_Y` | Y position of the first IMU accelerometer in body frame. Positive Y is to the right of the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS[4–5]_POS_Z`, `INS_POS1_Z` | Z position of the first IMU accelerometer in body frame. Positive Z is down from the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS[4–5]_TCAL_ACC1_X`, `INS[4–5]_TCAL_ACC1_Y`, `INS[4–5]_TCAL_ACC1_Z`, `INS[4–5]_TCAL_GYR1_X`, `INS[4–5]_TCAL_GYR1_Y`, `INS[4–5]_TCAL_GYR1_Z`, `INS_TCAL[1–3]_ACC1_X`, `INS_TCAL[1–3]_ACC1_Y`, `INS_TCAL[1–3]_ACC1_Z`, `INS_TCAL[1–3]_GYR1_X`, `INS_TCAL[1–3]_GYR1_Y`, `INS_TCAL[1–3]_GYR1_Z` | This is the 1st order temperature coefficient from a temperature calibration |
| `INS[4–5]_TCAL_ACC2_X`, `INS[4–5]_TCAL_ACC2_Y`, `INS[4–5]_TCAL_ACC2_Z`, `INS[4–5]_TCAL_GYR2_X`, `INS[4–5]_TCAL_GYR2_Y`, `INS[4–5]_TCAL_GYR2_Z`, `INS_TCAL[1–3]_ACC2_X`, `INS_TCAL[1–3]_ACC2_Y`, `INS_TCAL[1–3]_ACC2_Z`, `INS_TCAL[1–3]_GYR2_X`, `INS_TCAL[1–3]_GYR2_Y`, `INS_TCAL[1–3]_GYR2_Z` | This is the 2nd order temperature coefficient from a temperature calibration |
| `INS[4–5]_TCAL_ACC3_X`, `INS[4–5]_TCAL_ACC3_Y`, `INS[4–5]_TCAL_ACC3_Z`, `INS[4–5]_TCAL_GYR3_X`, `INS[4–5]_TCAL_GYR3_Y`, `INS[4–5]_TCAL_GYR3_Z`, `INS_TCAL[1–3]_ACC3_X`, `INS_TCAL[1–3]_ACC3_Y`, `INS_TCAL[1–3]_ACC3_Z`, `INS_TCAL[1–3]_GYR3_X`, `INS_TCAL[1–3]_GYR3_Y`, `INS_TCAL[1–3]_GYR3_Z` | This is the 3rd order temperature coefficient from a temperature calibration |
| `INS[4–5]_TCAL_ENABLE`, `INS_TCAL[1–3]_ENABLE` | Enable the use of temperature calibration parameters for this IMU. For automatic learning set to 2 and also set the INS_TCALn_TMAX to the target temperature, then reboot |
| `INS[4–5]_TCAL_TMAX`, `INS_TCAL[1–3]_TMAX` | The maximum temperature that the calibration is valid for. This must be at least 10 degrees above TMIN for calibration |
| `INS[4–5]_TCAL_TMIN`, `INS_TCAL[1–3]_TMIN` | The minimum temperature that the calibration is valid for |
| `INS[4–5]_USE`, `INS_USE` | Use first IMU for attitude, velocity and position estimates |
| `INS_ACC[1–3]_CALTEMP` | Temperature at which this accelerometer was calibrated. |
| `INS_ACC2OFFS_X` | Accelerometer2 offsets of X axis. This is setup using the acceleration calibration or level operations |
| `INS_ACC2OFFS_Y` | Accelerometer2 offsets of Y axis. This is setup using the acceleration calibration or level operations |
| `INS_ACC2OFFS_Z` | Accelerometer2 offsets of Z axis. This is setup using the acceleration calibration or level operations |
| `INS_ACC2SCAL_X` | Accelerometer2 scaling of X axis. Calculated during acceleration calibration routine |
| `INS_ACC2SCAL_Y` | Accelerometer2 scaling of Y axis Calculated during acceleration calibration routine |
| `INS_ACC2SCAL_Z` | Accelerometer2 scaling of Z axis Calculated during acceleration calibration routine |
| `INS_ACC2_ID` | Accelerometer2 sensor ID, taking into account its type, bus and instance |
| `INS_ACC3OFFS_X` | Accelerometer3 offsets of X axis. This is setup using the acceleration calibration or level operations |
| `INS_ACC3OFFS_Y` | Accelerometer3 offsets of Y axis. This is setup using the acceleration calibration or level operations |
| `INS_ACC3OFFS_Z` | Accelerometer3 offsets of Z axis. This is setup using the acceleration calibration or level operations |
| `INS_ACC3SCAL_X` | Accelerometer3 scaling of X axis. Calculated during acceleration calibration routine |
| `INS_ACC3SCAL_Y` | Accelerometer3 scaling of Y axis Calculated during acceleration calibration routine |
| `INS_ACC3SCAL_Z` | Accelerometer3 scaling of Z axis Calculated during acceleration calibration routine |
| `INS_ACC3_ID` | Accelerometer3 sensor ID, taking into account its type, bus and instance |
| `INS_ACCEL_FILTER` | Filter cutoff frequency for accelerometers. This can be set to a lower value to try to cope with very high vibration levels in aircraft. A value of zero means no filtering (not recommended!) |
| `INS_ACC_BODYFIX` | The body-fixed accelerometer to be used for trim calculation |
| `INS_ENABLE_MASK` | Bitmask of IMUs to enable. It can be used to prevent startup of specific detected IMUs |
| `INS_FAST_SAMPLE` | Mask of IMUs to enable fast sampling on, if available |
| `INS_GYR1_CALTEMP` | Temperature that the 1st gyroscope was calibrated at |
| `INS_GYR2OFFS_X` | Gyro2 sensor offsets of X axis. This is setup on each boot during gyro calibrations |
| `INS_GYR2OFFS_Y` | Gyro2 sensor offsets of Y axis. This is setup on each boot during gyro calibrations |
| `INS_GYR2OFFS_Z` | Gyro2 sensor offsets of Z axis. This is setup on each boot during gyro calibrations |
| `INS_GYR2_CALTEMP` | Temperature that the 2nd gyroscope was calibrated at |
| `INS_GYR2_ID` | Gyro2 sensor ID, taking into account its type, bus and instance |
| `INS_GYR3OFFS_X` | Gyro3 sensor offsets of X axis. This is setup on each boot during gyro calibrations |
| `INS_GYR3OFFS_Y` | Gyro3 sensor offsets of Y axis. This is setup on each boot during gyro calibrations |
| `INS_GYR3OFFS_Z` | Gyro3 sensor offsets of Z axis. This is setup on each boot during gyro calibrations |
| `INS_GYR3_CALTEMP` | Temperature that the 3rd gyroscope was calibrated at |
| `INS_GYR3_ID` | Gyro3 sensor ID, taking into account its type, bus and instance |
| `INS_GYRO_FILTER` | Filter cutoff frequency for gyroscopes. This can be set to a lower value to try to cope with very high vibration levels in aircraft. A value of zero means no filtering (not recommended!) |
| `INS_GYRO_RATE` | Gyro rate for IMUs with fast sampling enabled. The gyro rate is the sample rate at which the IMU filters operate and needs to be at least double the maximum filter frequency. If the sensor does not support the selected rate the next highest supported rate will be used. For IMUs which do not support fast sampling this setting is ignored and the default gyro rate of 1Khz is used. |
| `INS_GYR_CAL` | Conrols when automatic gyro calibration is performed |
| `INS_HNTCH_ATT`, `INS_HNTC[2–4]_ATT` | Harmonic Notch Filter attenuation in dB. Values greater than 40dB will typically produce a hard notch rather than a modest attenuation of motor noise. |
| `INS_HNTCH_BW`, `INS_HNTC[2–4]_BW` | Harmonic Notch Filter bandwidth in Hz. This is typically set to half the base frequency. The ratio of base frequency to bandwidth determines the notch quality factor and is fixed across harmonics. |
| `INS_HNTCH_ENABLE`, `INS_HNTC[2–4]_ENABLE` | Harmonic Notch Filter enable |
| `INS_HNTCH_ESCMSK`, `INS_HNTC[2–4]_ESCMSK` | Bitmask of ESC channels to use in ESC Telemetry mode. 0 uses all available ESCs. |
| `INS_HNTCH_FM_RAT`, `INS_HNTC[2–4]_FM_RAT` | The minimum ratio below the configured frequency to take throttle based notch filters when flying at a throttle level below the reference throttle. Note that lower frequency notch filters will have more phase lag. If you want throttle based notch filtering to be effective at a throttle up to 30% below the configured notch frequency then set this parameter to 0.7. The default of 1.0 means the notch will not go below the frequency in the FREQ parameter. |
| `INS_HNTCH_FREQ`, `INS_HNTC[2–4]_FREQ` | Harmonic Notch Filter base center frequency in Hz. This is the center frequency for static notches, the center frequency for Throttle based notches at the reference thrust value, and the minimum limit of center frequency variation for all other notch types. This should always be set lower than half the backend gyro rate (which is typically 1Khz). |
| `INS_HNTCH_HMNCS`, `INS_HNTC[2–4]_HMNCS` | Bitmask of harmonic frequencies to apply Harmonic Notch Filter to. This option takes effect on the next reboot. A value of 0 disables this filter. The first harmonic refers to the base frequency. |
| `INS_HNTCH_MODE`, `INS_HNTC[2–4]_MODE` | Harmonic Notch Filter dynamic frequency tracking mode. Dynamic updates can be throttle, RPM sensor, ESC telemetry or dynamic FFT based. Throttle-based harmonic notch cannot be used on fixed wing only planes. It can for Copters, QuadPlane(while in VTOL modes), and Rovers. |
| `INS_HNTCH_OPTS`, `INS_HNTC[2–4]_OPTS` | Harmonic Notch Filter options. Triple and double-notches can provide deeper attenuation across a wider bandwidth with reduced latency than single notches and are suitable for larger aircraft. Multi-Source attaches a harmonic notch to each detected noise frequency instead of simply being multiples of the base frequency, in the case of FFT it will attach notches to each of three detected noise peaks, in the case of ESC it will attach notches to each of four motor RPM values. Loop rate update changes the notch center frequency at the scheduler loop rate rather than at the default of 200Hz. If both double and triple notches are specified only double notches will take effect. |
| `INS_HNTCH_REF`, `INS_HNTC[2–4]_REF` | A reference value of zero disables dynamic updates on the Harmonic Notch Filter and a positive value enables dynamic updates on the Harmonic Notch Filter. For throttle-based scaling, this parameter is the reference value associated with the specified frequency to facilitate frequency scaling of the Harmonic Notch Filter. For RPM and ESC telemetry based tracking, this parameter is set to 1 to enable the Harmonic Notch Filter using the RPM sensor or ESC telemetry set to measure rotor speed. The sensor data is converted to Hz automatically for use in the Harmonic Notch Filter. This reference value may also be used to scale the sensor data, if required. For example, rpm sensor data is required to measure heli motor RPM. Therefore the reference value can be used to scale the RPM sensor to the rotor RPM. |
| `INS_LOG_BAT_CNT` | Number of samples to take when logging streams of IMU sensor readings. Will be rounded down to a multiple of 32. This option takes effect on the next reboot. |
| `INS_LOG_BAT_LGCT` | Number of samples to push to count every INS_LOG_BAT_LGIN |
| `INS_LOG_BAT_LGIN` | Interval between pushing samples to the AP_Logger log |
| `INS_LOG_BAT_MASK` | Bitmap of which IMUs to log batch data for. This option takes effect on the next reboot. |
| `INS_LOG_BAT_OPT` | Options for the BatchSampler. |
| `INS_POS2_X` | X position of the second IMU accelerometer in body frame. Positive X is forward of the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS_POS2_Y` | Y position of the second IMU accelerometer in body frame. Positive Y is to the right of the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS_POS2_Z` | Z position of the second IMU accelerometer in body frame. Positive Z is down from the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS_POS3_X` | X position of the third IMU accelerometer in body frame. Positive X is forward of the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS_POS3_Y` | Y position of the third IMU accelerometer in body frame. Positive Y is to the right of the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS_POS3_Z` | Z position of the third IMU accelerometer in body frame. Positive Z is down from the origin. Attention: The IMU should be located as close to the vehicle c.g. as practical so that the value of this parameter is minimised. Failure to do so can result in noisy navigation velocity measurements due to vibration and IMU gyro noise. If the IMU cannot be moved and velocity noise is a problem, a location closer to the IMU can be used as the body frame origin. |
| `INS_RAW_LOG_OPT` | Raw logging options bitmask |
| `INS_STILL_THRESH` | Threshold to tolerate vibration to determine if vehicle is motionless. This depends on the frame type and if there is a constant vibration due to motors before launch or after landing. Total motionless is about 0.05. Suggested values: Planes/rover use 0.1, multirotors use 1, tradHeli uses 5 |
| `INS_TCAL_OPTIONS` | This enables optional temperature calibration features. Setting of the Persist bits will save the temperature and/or accelerometer calibration parameters in the bootloader sector on the next update of the bootloader. |
| `INS_TRIM_OPTION` | Specifies how the accel cal routine determines the trims |
| `INS_USE2` | Use second IMU for attitude, velocity and position estimates |
| `INS_USE3` | Use third IMU for attitude, velocity and position estimates |

