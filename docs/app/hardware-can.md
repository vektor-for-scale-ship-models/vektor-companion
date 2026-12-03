---
title: Hardware — CAN Bus and DroneCAN
description: Monitor CAN frames, inspect DroneCAN nodes and understand active service requests.
permalink: /app/hardware-can/
---

CAN is a shared communication bus used by compatible devices. Unlike a point-to-point UART, multiple nodes can communicate on the same network. DroneCAN defines messages and services carried by CAN. A raw CAN frame is the underlying transport, whereas a decoded DroneCAN transfer has a defined message or service type and may consist of several frames.

## Before monitoring

Check the board and peripheral documentation for CAN wiring, supply, termination and bit rate. The inherited `CAN_P1_DRIVER`, `CAN_P1_BITRATE` and `CAN_D1_PROTOCOL` descriptions distinguish assigning a physical CAN interface to a driver, setting its bitrate and choosing the protocol for that virtual driver. These are representative parameter names; use the actual advertised configuration for the selected bus. Do not assume that changing a parameter supplies power to a node or repairs wiring.

The explorer selects CAN1 or CAN2 and requires a ready ArduPilot session using MAVLink 2 to start monitoring. The controller must also support the requested forwarding operation. Select the appropriate bus and **Start monitoring**. The app forwards CAN activity through the MAVLink link; it is not directly connected to the bus by a separate USB-CAN adapter. Stop monitoring when finished.

{% capture callout %}
Busy CAN traffic can overload a limited MAVLink link. Prefer a suitable wired connection for intensive capture. Check link health while monitoring and stop forwarding when no longer needed. Do not interpret congestion as evidence that every CAN device has failed.
{% endcapture %}
{% include admonition.html type="caution" title="CAN forwarding consumes telemetry bandwidth" body=callout %}

## Devices workspace

Discovered devices appear by observed node ID. Passive activity updates state, health, mode, uptime and message counts as supported by received data. Identity fields such as name, software and hardware identification, and unique ID require Identify requests. Select a node to inspect its overview, parameters, live data, message history and diagnostics.

| State | Meaning in the current app |
| --- | --- |
| ONLINE | Last observed activity within three seconds. |
| STALE | Older than three seconds but no more than ten seconds. |
| OFFLINE | Last observed activity older than ten seconds. |
| UNKNOWN | No observation time is available. |

These time-based states describe observation through the app, not an electrical determination of bus health. A node may be silent or not decoded by the available DSDL definitions. Node ID is a logical address, not a connector number.

## Active requests and parameters

Monitoring after Start is passive, but Identify and parameter requests transmit DroneCAN service traffic. Choose an unused local node ID (1–127). Do not choose an ID already assigned to a controller or another device. **Identify selected** queries a single observed node; **Identify observed (max 20)** limits the batch to twenty observed devices.

**Read parameters** retrieves the selected node's supported parameters. The table shows type, current value, edited value, bounds and default where the node supplies them. A local edit is not a device write. Revert the selected edit if necessary; otherwise use **Stage selected write**, inspect the confirmation, and **Confirm and write**. The app verifies the result by readback. A verified value does not establish that the node's physical behaviour is safe. Follow its own documentation for persistence and restart requirements.

{% capture callout %}
Do not edit node parameters while armed or while connected machinery can move. A CAN peripheral may control a motor, servo or other equipment. Make the installation safe before a write, verify the selected node identity and keep a record of the original values.
{% endcapture %}
{% include admonition.html type="danger" title="Node configuration is not passive monitoring" body=callout %}

## Traffic workspace

Decoded traffic shows known transfers, source and destination, type, transfer ID and fields. Filter by message text or selected node, inspect the transfer, and copy decoded CSV for the retained records. Raw frames show receipt time, bus, hexadecimal identifier, frame format, DLC and payload bytes. Copy raw CSV to preserve useful evidence. The raw capture is bounded to 2,048 frames; old frames are evicted as new ones arrive. Clear removes captured evidence, so copy important records first.

A decoded transfer may be unavailable even when raw frames arrive, for example when the definition is unsupported or the transfer is incomplete. The app does not infer bus error counts or electrical health without supporting telemetry.

## Troubleshooting

| Observation | Check |
| --- | --- |
| Start unavailable | Ready session, MAVLink 2 and ArduPilot compatibility. |
| No raw traffic | Bus selection, firmware forwarding support, power, wiring and actual bus activity. |
| Raw frames but no decoded node | DroneCAN protocol, supported definitions and transfer completeness. |
| Node observed but Identify fails | Unused local node ID, node service support and link quality. |
| Write verification fails | Stop further writes, read the node again and compare the actual value. |


## Related chapters

- [Hardware Overview]({{ '/app/hardware/' | relative_url }})
- [MAVLink inspector]({{ '/app/hardware-mavlink/' | relative_url }})
- [Energy]({{ '/app/hardware-energy/' | relative_url }})
