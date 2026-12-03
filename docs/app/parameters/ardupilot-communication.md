---
title: Inherited parameters — Communication
description: Grouped parameter descriptions from the bundled metadata catalog.
permalink: /app/parameters/ardupilot-communication/
---

<!-- Derived from the bundled parameter metadata in Vektor.Desktop/Metadata. -->

Return to the [Parameter reference index]({{ '/app/parameter-reference/' | relative_url }}).

{% capture context %}
These are inherited ArduPilot library descriptions from the bundled Rover reference. They are lookup information, not Vektor commissioning instructions. The catalog deliberately omits inherited defaults, advisory limits, units and enumerations because the library revision is not established. Aircraft, Rover and simulator references in the original descriptions may not apply. Check that the connected controller actually advertises the parameter, and use the Vektor procedure for the task.
{% endcapture %}
{% include admonition.html type="compatibility" title="Inherited does not mean active" body=context %}

Square brackets identify repeated indices, for example `PWM[1–32]_MIN` covers `PWM1_MIN` through `PWM32_MIN`. Comma-separated indices list only names present in the catalog. A description is shared where its meaning is identical; differences in documented values are retained. The inherited serial-port entries are summarized for Vektor rather than repeating board-specific upstream recovery advice. The [exact-name index]({{ '/assets/data/parameter-name-index.csv' | relative_url }}) lists every individual name.

## Serial ports

Port number denotes a logical UART; connector labels depend on the board. The app supplies its own supported protocol choices. See [Serial Ports]({{ '/app/hardware-serial/' | relative_url }}).

32 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `SERIAL[0–9]_BAUD` | Selects the baud rate of this logical serial port. The supported speed depends on the board and peripheral. Changing the active connection port may make the controller unreachable; record a recovery connection first. Use the supported baud selections in Serial Ports. |
| `SERIAL[0–9]_PROTOCOL` | Selects the protocol assigned to this logical serial port. Port 0 is the console in the library reference; confirm actual connector mapping and supported protocols on your board. Some FrSky options require external interface hardware. Use the Vektor Serial Ports editor. |
| `SERIAL[1–9]_OPTIONS` | Control over UART options. The InvertRX option controls invert of the receive pin. The InvertTX option controls invert of the transmit pin. The HalfDuplex option controls half-duplex (onewire) mode, where both transmit and receive is done on the transmit wire. The Swap option allows the RX and TX pins to be swapped on STM32F7 based boards. NOTE that two bits have moved from this parameter into MAVn_OPTIONS! |
| `SERIAL_PASS1` | This sets one side of pass-through between two serial ports. Once both sides are set then all data received on either port will be passed to the other port |
| `SERIAL_PASS2` | This sets one side of pass-through between two serial ports. Once both sides are set then all data received on either port will be passed to the other port. This parameter is normally reset to -1 on reboot, disabling passthrough. If SERIAL_PASSTIMO is set to -1 then it is not reset on reboot. |
| `SERIAL_PASSTIMO` | This sets a timeout for serial pass-through in seconds. When the pass-through is enabled by setting the SERIAL_PASS1 and SERIAL_PASS2 parameters then it remains in effect until no data comes from the first port for SERIAL_PASSTIMO seconds. This allows the port to revent to its normal usage (such as MAVLink connection to a GCS) when it is no longer needed. A value of 0 means no timeout. A value of -1 means no timeout and the SERIAL_PASS2 parameter is not reset on reboot. |

## MAVLink

Link identity, channel options and standard stream rates. A message listed in inherited text need not be produced by Vektor.

389 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `MAV[1–32]_ADSB` | MAVLink ADSB stream rate |
| `MAV[1–32]_DEVID` | ID of device using this MAVLink channel |
| `MAV[1–32]_EXTRA1` | MAVLink Stream rate of ATTITUDE, SIMSTATE (SIM only), AHRS2, RPM, AOA_SSA, LANDING,ESC_TELEMETRY,EFI_STATUS, and PID_TUNING |
| `MAV[1–32]_EXTRA2` | MAVLink Stream rate of VFR_HUD |
| `MAV[1–32]_EXTRA3` | MAVLink Stream rate of AHRS, SYSTEM_TIME, WIND, RANGEFINDER, DISTANCE_SENSOR, TERRAIN_REQUEST, TERRAIN_REPORT, GIMBAL_DEVICE_ATTITUDE_STATUS, OPTICAL_FLOW, MAG_CAL_REPORT, MAG_CAL_PROGRESS, EKF_STATUS_REPORT, VIBRATION, and BATTERY_STATUS |
| `MAV[1–32]_EXT_STAT` | MAVLink Stream rate of SYS_STATUS, POWER_STATUS, MCU_STATUS, MEMINFO, CURRENT_WAYPOINT, GPS_RAW_INT, GPS_RTK (if available), GPS2_RAW_INT (if available), GPS2_RTK (if available), NAV_CONTROLLER_OUTPUT, FENCE_STATUS, and GLOBAL_TARGET_POS_INT |
| `MAV[1–32]_OPTIONS` | Bitmask for configuring this telemetry channel. For having effect on all channels, set the relevant mask in all MAVx_OPTIONS parameters. Keep in mind that part of the flags may require a reboot to take action. Unicast blocks forwarding of broadcasts to/from this link, but allows packets addressed to a learned system/component pair. A missing or zero target system or component is a broadcast. Unicast sends heartbeat but does not start the normal telemetry streams; devices can request messages with MAV_CMD_SET_MESSAGE_INTERVAL or MAV_CMD_REQUEST_MESSAGE. Local processing is unaffected. |
| `MAV[1–32]_PARAMS` | MAVLink Stream rate of PARAM_VALUE |
| `MAV[1–32]_POSITION` | MAVLink Stream rate of GLOBAL_POSITION_INT and LOCAL_POSITION_NED |
| `MAV[1–32]_RAW_CTRL` | MAVLink Raw Control stream rate of SERVO_OUT |
| `MAV[1–32]_RAW_SENS` | MAVLink Stream rate of RAW_IMU, SCALED_IMU2, SCALED_IMU3, SCALED_PRESSURE, SCALED_PRESSURE2, SCALED_PRESSURE3 and AIRSPEED |
| `MAV[1–32]_RC_CHAN` | MAVLink Stream rate of SERVO_OUTPUT_RAW and RC_CHANNELS |
| `MAV_GCS_SYSID` | This sets what MAVLink source system IDs are accepted for GCS failsafe handling, RC overrides and manual control. When MAV_GCS_SYSID_HI is less than MAV_GCS_SYSID then only this value is considered to be a GCS. When MAV_GCS_SYSID_HI is greater than or equal to MAV_GCS_SYSID then the range of values between MAV_GCS_SYSID and MAV_GCS_SYSID_HI (inclusive) are all treated as valid GCS MAVLink system IDs. |
| `MAV_GCS_SYSID_HI` | Upper limit of MAVLink source system IDs considered to be from the GCS. When this is less than MAV_GCS_SYSID then only MAV_GCS_SYSID is used as GCS ID. When this is greater than or equal to MAV_GCS_SYSID then the range of values from MAV_GCS_SYSID to MAV_GCS_SYSID_HI (inclusive) is treated as a GCS ID. |
| `MAV_OPTIONS` | Alters various behaviour of the MAVLink interface |
| `MAV_SYSID` | Allows setting an individual MAVLink system id for this vehicle to distinguish it from others on the same network. IDs above 255 require MAVLink2 with 32-bit system ID support on every communicating device. MAVLink1 ports cannot transmit with these IDs. |
| `MAV_TELEM_DELAY` | The amount of time (in seconds) to delay radio telemetry to prevent an Xbee bricking on power up |

## CAN

Physical CAN ports and virtual driver instances are distinct. See [CAN Bus and DroneCAN]({{ '/app/hardware-can/' | relative_url }}). Inherited CAN actuator options do not establish a Vektor Router endpoint.

110 catalog entries in this group.

| Parameter or family | Library description |
| --- | --- |
| `CAN_D[1–3]_PC_ECU_ID` | Node ID to send ECU throttle messages to. Set to zero to disable ECU throttle messages. Set to 255 to broadcast to all ECUs. |
| `CAN_D[1–3]_PC_ECU_RT` | Output rate of ECU command messages |
| `CAN_D[1–3]_PC_ESC_BM` | Bitmask defining which ESC (motor) channels are to be transmitted over Piccolo CAN |
| `CAN_D[1–3]_PC_ESC_RT` | Output rate of ESC command messages |
| `CAN_D[1–3]_PC_SRV_BM` | Bitmask defining which servo channels are to be transmitted over Piccolo CAN |
| `CAN_D[1–3]_PC_SRV_RT` | Output rate of servo command messages |
| `CAN_D[1–3]_PROTOCOL` | Enabling this option starts selected protocol that will use this virtual driver |
| `CAN_D[1–3]_PROTOCOL2` | Secondary protocol with 11 bit CAN addressing |
| `CAN_D[1–3]_UC_ESC_BM` | Bitmask with one set for channel to be transmitted as a ESC command over DroneCAN |
| `CAN_D[1–3]_UC_ESC_OF` | Offset for ESC numbering in DroneCAN ESC RawCommand messages. This allows for more efficient packing of ESC command messages. If your ESCs are on servo outputs 5 to 8 and you set this parameter to 4 then the ESC RawCommand will be sent with the first 4 slots filled. This can be used for more efficient usage of CAN bandwidth |
| `CAN_D[1–3]_UC_ESC_RV` | Bitmask with one set for each output channel that uses a reversible ESC over DroneCAN. Reversible ESCs use both positive and negative values in RawCommands, with positive commanding the forward direction and negative commanding the reverse direction. |
| `CAN_D[1–3]_UC_NODE` | DroneCAN node ID used by the driver itself on this network |
| `CAN_D[1–3]_UC_NTF_RT` | Maximum transmit rate for Notify State Message |
| `CAN_D[1–3]_UC_OPTION` | Option flags |
| `CAN_D[1–3]_UC_POOL` | Amount of memory in bytes to allocate for the DroneCAN memory pool. More memory is needed for higher CAN bus loads |
| `CAN_D[1–3]_UC_RLY_RT` | Maximum transmit rate for relay outputs, note that this rate is per message each message does 1 relay, so if with more relays will take longer to update at the same rate, a extra message will be sent when a relay changes state |
| `CAN_D1_UC_S[1–3]_BD`, `CAN_D2_UC_S[1–3]_BD`, `CAN_D3_UC_S[1–3]_BD` | Serial baud rate on remote CAN node |
| `CAN_D1_UC_S[1–3]_IDX`, `CAN_D2_UC_S[1–3]_IDX`, `CAN_D3_UC_S[1–3]_IDX` | Serial port number on remote CAN node |
| `CAN_D[1–3]_UC_S1_NOD`, `CAN_D[1–3]_UC_S2_NOD` | CAN remote node number for serial port |
| `CAN_D1_UC_S[1–3]_PRO`, `CAN_D2_UC_S[1–3]_PRO`, `CAN_D3_UC_S[1–3]_PRO` | Serial protocol of DroneCAN serial port |
| `CAN_D[1–3]_UC_S3_NOD` | CAN node number for serial port |
| `CAN_D[1–3]_UC_SER_EN` | Enable DroneCAN virtual serial ports |
| `CAN_D[1–3]_UC_SRV_BM` | Bitmask with one set for channel to be transmitted as a servo command over DroneCAN |
| `CAN_D[1–3]_UC_SRV_RT` | Maximum transmit rate for servo outputs |
| `CAN_LOGLEVEL` | Loglevel for recording initialisation and debug information from CAN Interface |
| `CAN_P[1–3]_BITRATE` | Bit rate can be set up to from 10000 to 1000000 |
| `CAN_P[1–3]_DRIVER` | Enabling this option enables use of CAN buses. |
| `CAN_P[1–3]_FDBITRATE` | Bit rate can be set up to from 1000000 to 8000000 |
| `CAN_P[1–3]_OPTIONS` | CAN per-interface options |
| `CAN_SLCAN_CPORT` | CAN Interface ID to be routed to SLCAN, 0 means no routing |
| `CAN_SLCAN_SDELAY` | Duration after which slcan starts after setting SERNUM in seconds. |
| `CAN_SLCAN_SERNUM` | Serial Port ID to be used for temporary SLCAN iface, -1 means no temporary serial. This parameter is automatically reset on reboot or on timeout. See CAN_SLCAN_TIMOUT for timeout details |
| `CAN_SLCAN_TIMOUT` | Duration of inactivity after which SLCAN is switched back to original driver in seconds. |

