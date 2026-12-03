---
title: Inherited parameters — Board and logging
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/ardupilot-system/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

{% capture context %}
These are inherited ArduPilot library descriptions from the bundled Rover reference. They are lookup information, not Vektor commissioning instructions. The catalog deliberately omits inherited defaults, advisory limits, units and enumerations because the library revision is not established. Aircraft, Rover and simulator references in the original descriptions may not apply. Check that the connected controller actually advertises the parameter, and use the Vektor procedure for the task.
{% endcapture %}
{% include admonition.html type="compatibility" title="Inherited does not mean active" body=context %}

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Board configuration

Board options are hardware-specific. Do not transfer a board configuration blindly to another target.

50 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `BRD_ALT_CONFIG` | Select an alternative hardware configuration. A value of zero selects the default configuration for this board. Other values are board specific. Please see the documentation for your board for details on any alternative configuration values that may be available. |
| `BRD_BOOT_DELAY` | This adds a delay in milliseconds to boot to ensure peripherals initialise fully |
| `BRD_HEAT_I` | Board Heater integrator gain |
| `BRD_HEAT_IMAX` | Board Heater integrator maximum |
| `BRD_HEAT_LOWMGN` | Arming check will fail if temp is lower than this margin below BRD_HEAT_TARG. 0 disables the low temperature check |
| `BRD_HEAT_P` | Board Heater P gain |
| `BRD_HEAT_TARG` | Board heater target temperature for boards with controllable heating units. Set to -1 to disable the heater, please reboot after setting to -1. |
| `BRD_IDLE_STATS` | Capture and calculate true CPU load using idle threads |
| `BRD_IO_DSHOT` | This loads the DShot firmware on the IO co-processor |
| `BRD_IO_ENABLE` | This allows for the IO co-processor on boards with an IOMCU to be disabled. Setting to 2 will enable the IOMCU but not attempt to update firmware on startup |
| `BRD_OPTIONS` | Board specific option flags |
| `BRD_PWM_VOLT_SEL` | This sets the voltage max for PWM output pulses. 0 for 3.3V and 1 for 5V output. On boards with an IOMCU that support this parameter this option only affects the 8 main outputs, not the 6 auxiliary outputs. Using 5V output can help to reduce the impact of ESC noise interference corrupting signals to the ESCs. |
| `BRD_RADIO_ABLVL` | This sets the minimum RSSI of an auto-bind packet for it to be accepted. This should be set so that auto-bind will only happen at short range to minimise the change of an auto-bind happening accidentially |
| `BRD_RADIO_ABTIME` | When non-zero this sets the time with no transmitter packets before we start looking for auto-bind packets. |
| `BRD_RADIO_BZOFS` | Set transmitter buzzer note adjustment (adjust frequency up) |
| `BRD_RADIO_DEBUG` | radio debug level |
| `BRD_RADIO_DISCRC` | disable receive CRC (for debug) |
| `BRD_RADIO_FCCTST` | If this is enabled then the radio will continuously transmit as required for FCC testing. The transmit channel is set by the value of the parameter. The radio will not work for RC input while this is enabled |
| `BRD_RADIO_PPSCH` | Channel to show received packet-per-second rate, or zero for disabled |
| `BRD_RADIO_PROT` | Select air protocol |
| `BRD_RADIO_SIGCH` | Channel to show receive RSSI signal strength, or zero for disabled |
| `BRD_RADIO_STKMD` | This selects between different stick input modes. The default is mode2, which has throttle on the left stick and pitch on the right stick. You can instead set mode1, which has throttle on the right stick and pitch on the left stick. |
| `BRD_RADIO_TELEM` | If this is non-zero then telemetry packets will be sent over DSM |
| `BRD_RADIO_TESTCH` | This sets the radio to a fixed test channel for factory testing. Using a fixed channel avoids the need for binding in factory testing. |
| `BRD_RADIO_TPPSCH` | Channel to show telemetry packets-per-second value, as received at TX |
| `BRD_RADIO_TSIGCH` | Channel to show telemetry RSSI value as received by TX |
| `BRD_RADIO_TXMAX` | Set transmitter maximum transmit power (from 1 to 8) |
| `BRD_RADIO_TXPOW` | Set telemetry transmit power. This is the power level (from 1 to 8) for telemetry packets sent from the RX to the TX |
| `BRD_RADIO_TYPE` | This enables support for direct attached radio receivers |
| `BRD_RTC_TYPES` | Specifies which sources of UTC time will be accepted |
| `BRD_RTC_TZ_MIN` | Adds offset in +- minutes from UTC to calculate local time |
| `BRD_SAFETYOPTION` | This controls the activation of the safety button. It allows you to control if the safety button can be used for safety enable and/or disable, and whether the button is only active when disarmed |
| `BRD_SAFETY_DEFLT` | This controls the default state of the safety switch at startup. When set to 1 the safety switch will start in the safe state (flashing) at boot. When set to zero the safety switch will start in the unsafe state (solid) at startup. Note that if a safety switch is fitted the user can still control the safety state after startup using the switch. The safety state can also be controlled in software using a MAVLink message. |
| `BRD_SAFETY_MASK` | A bitmask which controls what outputs can move while the safety switch has not been pressed |
| `BRD_SBUS_OUT` | This sets the SBUS output frame rate in Hz |
| `BRD_SD_FENCE` | This sets the amount of storage in kilobytes reserved on the microsd card in fence.stg for fence storage. |
| `BRD_SD_MISSION` | This sets the amount of storage in kilobytes reserved on the microsd card in mission.stg for waypoint storage. Each waypoint uses 15 bytes. |
| `BRD_SD_SLOWDOWN` | This is a scaling factor to slow down microSD operation. It can be used on flight board and microSD card combinations where full speed is not reliable. For normal full speed operation a value of 0 should be used. |
| `BRD_SER1_RTSCTS` | Enable flow control on serial 1 (telemetry 1). You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. Note that the PX4v1 does not have hardware flow control pins on this port, so you should leave this disabled. |
| `BRD_SER2_RTSCTS` | Enable flow control on serial 2 (telemetry 2). You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SER3_RTSCTS` | Enable flow control on serial 3. You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SER4_RTSCTS` | Enable flow control on serial 4. You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SER5_RTSCTS` | Enable flow control on serial 5. You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SER6_RTSCTS` | Enable flow control on serial 6. You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SER7_RTSCTS` | Enable flow control on serial 7. You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SER8_RTSCTS` | Enable flow control on serial 8. You must have the RTS and CTS pins connected to your radio. The standard DF13 6 pin connector for a 3DR radio does have those pins connected. If this is set to 2 then flow control will be auto-detected by checking for the output buffer filling on startup. |
| `BRD_SERIAL_NUM` | User-defined serial number of this vehicle, it can be any arbitrary number you want and has no effect on the autopilot |
| `BRD_TYPE` | This allows selection of a PX4 or VRBRAIN board type. If set to zero then the board type is auto-detected (PX4) |
| `BRD_VBUS_MIN` | Minimum voltage on the autopilot power rail to allow the aircraft to arm. 0 to disable the check. |
| `BRD_VSERVO_MIN` | Minimum voltage on the servo rail to allow the aircraft to arm. 0 to disable the check. |

## Library logging

The inherited logger provides library records. See [Collect diagnostic evidence]({{ '/manual/diagnostic-evidence/' | relative_url }}) and the Vektor-specific logging fields.

13 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `LOG_BACKEND_TYPE` | Bitmap of what Logger backend types to enable. Block-based logging is available on SITL and boards with dataflash chips. Multiple backends can be selected. |
| `LOG_BLK_RATEMAX` | This sets the maximum rate that streaming log messages will be logged to the block backend. A value of zero means that rate limiting is disabled. |
| `LOG_DARM_RATEMAX` | This sets the maximum rate that streaming log messages will be logged to any backend when disarmed. A value of zero means that the normal backend rate limit is applied. |
| `LOG_DISARMED` | If LOG_DISARMED is set to 1 then logging will be enabled at all times including when disarmed. Logging before arming can make for very large logfiles but can help a lot when tracking down startup issues and is necessary if logging of EKF replay data is selected via the LOG_REPLAY parameter. If LOG_DISARMED is set to 2, then logging will be enabled when disarmed, but not if a USB connection is detected. This can be used to prevent unwanted data logs being generated when the vehicle is connected via USB for log downloading or parameter changes. If LOG_DISARMED is set to 3 then logging will happen while disarmed, but if the vehicle never arms then the logs using the filesystem backend will be discarded on the next boot. |
| `LOG_FILE_BUFSIZE` | The File and Block backends use a buffer to store data before writing to the block device. Raising this value may reduce "gaps" in your SD card logging but increases memory usage. This buffer size may be reduced to free up available memory |
| `LOG_FILE_DSRMROT` | When set, the current log file is closed when the vehicle is disarmed. If LOG_DISARMED is set then a fresh log will be opened. Applies to the File and Block logging backends. |
| `LOG_FILE_MB_FREE` | Set this such that the free space is larger than your largest typical flight log |
| `LOG_FILE_RATEMAX` | This sets the maximum rate that streaming log messages will be logged to the file backend. A value of zero means that rate limiting is disabled. |
| `LOG_FILE_TIMEOUT` | This controls the amount of time before failing writes to a log file cause the file to be closed and logging stopped. |
| `LOG_MAV_BUFSIZE` | Maximum amount of memory to allocate to AP_Logger-over-mavlink |
| `LOG_MAV_RATEMAX` | This sets the maximum rate that streaming log messages will be logged to the mavlink backend. A value of zero means that rate limiting is disabled. |
| `LOG_MAX_FILES` | This sets the maximum number of log file that will be written on dataflash or sd card before starting to rotate log number. The value is capped at a board-dependent maximum. |
| `LOG_REPLAY` | If LOG_REPLAY is set to 1 then the EKF2 and EKF3 state estimators will log detailed information needed for diagnosing problems with the Kalman filter. LOG_DISARMED must be set to 1 or 2 or else the log will not contain the pre-flight data required for replay testing of the EKF's. It is suggested that you also raise LOG_FILE_BUFSIZE to give more buffer space for logging and use a high quality microSD card to ensure no sensor data is lost. |

