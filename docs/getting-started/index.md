---
title: Connect to your boat
description: Connect Vektor to your model over USB, serial or UDP and verify that the controller is ready for configuration.
permalink: /getting-started/
---

The first job at the workbench is to establish a reliable connection between Vektor and the controller in your model. Once connected, you can read the current configuration, identify the installed firmware and check whether the controller is receiving signals from your radio.

You do not need to configure propulsion or navigation to make this first connection. If you have not used Vektor before, read [Understanding Vektor]({{ '/manual/understanding-vektor/' | relative_url }}) for an introduction to the controller and the Router.

{% capture safety %}
Keep the propulsion system disarmed and physically safe. Where practical, isolate motor power and secure moving equipment while keeping the controller powered correctly. A USB connection does not necessarily power the receiver, servos or other equipment. Follow the board manufacturer's power and wiring instructions.
{% endcapture %}
{% include admonition.html type="danger" title="Prepare the model before connecting" body=safety %}

## Supported boards

Check the [supported boards]({{ '/manual/supported-boards/' | relative_url }}) before choosing a controller or its Vektor firmware.

## 1. Choose your platform

The desktop and Android apps share much of the same interface. Their communication and file handling capabilities differ.

| Platform | How to start | Connection options |
| --- | --- | --- |
| Desktop | Use a packaged desktop build or build from source on Windows, macOS (OS X), or Linux. Install the runtime required by the desktop project if needed. | Serial (including a supported USB serial device) or UDP. |
| Android | Install the Vektor APK on your tablet and open the app. | Compatible USB CDC ACM device or UDP. |

If you are building from source, run the desktop application from the repository root with a compatible .NET SDK:

```powershell
dotnet run --project Vektor.Desktop
```

## 2. Establish the communication link

Choose one of the connection methods below. A wired connection is a useful starting point for a newly installed controller because it eliminates the wireless network as a possible source of problems.

### Desktop serial or USB

1. Connect the controller using a suitable USB data cable or supported serial interface.
2. In Vektor's connection bar, select the controller's serial port. If you are unsure which entry belongs to it, compare the port list before and after plugging it in.
3. Choose the baud rate expected by the controller's MAVLink port.
4. Select **Connect**. Watch the connection status while the application waits for a heartbeat.

### Android USB

Attach a compatible USB CDC ACM device using the appropriate USB host connection for your tablet. Select the device and matching baud rate in Vektor, then select **Connect**. Grant USB permission when Android prompts you. If permission is denied or the device is unplugged, reconnect and check the permission again.

{% capture serial %}
A serial port is a channel through which bytes travel between two devices. The baud rate describes the signaling speed. MAVLink is the message protocol carried over that connection. A port can open successfully even if the two devices use different baud rates or the controller is sending a different protocol.

The controller's serial settings are represented by `SERIALx_PROTOCOL` and `SERIALx_BAUD`, where `x` is the firmware's port number. A connector marked on the board is not necessarily numbered the same way in software. Consult the board documentation. In Vektor's Serial Ports editor the protocol **MAVLink 2** corresponds to `2`, while **RC Input** corresponds to `23`. The latter is for the receiver, not the app connection.
{% endcapture %}
{% include details.html title="Understanding serial ports, baud rates and MAVLink" body=serial %}

### Desktop or Android UDP

UDP carries MAVLink messages over a network rather than a local serial cable. Vektor acts as a listener on port `14550`.

1. Connect your computer or tablet to the network used by the controller's telemetry bridge or simulator.
2. Configure the sender to send MAVLink to the receiving computer or tablet's IP address on UDP port `14550`.
3. Select the `udp:14550` listener in Vektor and select **Connect**.
4. Check for a heartbeat and verify that you can read the vehicle's parameters.

The receiving address is the address of the device running Vektor, not necessarily the address of the telemetry bridge. An active Wi-Fi connection alone does not establish a working MAVLink link. A bridge must support traffic in both directions for configuration requests and writes to succeed.

### Recommended Wi-Fi setup for wireless configuration {#dronebridge}

For wireless configuration on Desktop or Android, the Vektor documentation recommends a **DroneBridge for ESP32 Wi-Fi adapter**. It bridges MAVLink between the controller's UART and the computer or tablet. [DroneBridge for ESP32](https://github.com/DroneBridge/ESP32)

1. Connect the adapter to an available UART using the controller board and adapter pinouts. Retain a working configuration connection while setting up the additional port.
2. Under **Hardware → Serial Ports**, set that port to **MAVLink 2** (`SERIALx_PROTOCOL = 2`), match the UART baud rate in Vektor and DroneBridge, and reboot after applying the port settings.
3. Join the DroneBridge Wi-Fi network. Use the adapter's access point mode and configure forwarding to UDP port `14550`. See the [DroneBridge configuration documentation](https://dronebridge.gitbook.io/docs/dronebridge-for-esp32/configuration).
4. Select the UDP listener in Vektor, connect and verify the heartbeat and parameter list.

{% capture separate %}
The Wi-Fi link is for the app. Keep your transmitter and serial RC receiver connected for ordinary manual control. Do not rely on disconnecting Wi-Fi as a means of stopping a vessel.
{% endcapture %}
{% include admonition.html type="note" title="Two independent communication links" body=separate %}

A matched pair of bidirectional serial telemetry radios can also carry MAVLink. See [detailed telemetry and serial radio setup]({{ '/manual/receiver-telemetry/' | relative_url }}#view-detailed-telemetry-directly-in-vektor).

## 3. Understand the connection status

A successful connection happens in stages. The serial port or UDP listener must open, the controller must identify itself, and the application must obtain the current parameter values before it can safely offer configuration editing.

| Status | Meaning | What to do |
| --- | --- | --- |
| Disconnected / Connecting | No active session, or Vektor is opening the transport. | Select the correct connection and wait for it to open. |
| Waiting for heartbeat | The transport is open, but Vektor has not identified a vehicle. | Check power, baud rate, protocol and network forwarding. |
| Heartbeat acquired / Syncing parameters | A vehicle has been detected and its configuration is being synchronized. | Allow synchronization to finish. |
| Ready | The vehicle session and parameter synchronization are ready. | Check the vehicle identity and begin configuration if unlocked. |
| Degraded / Heartbeat lost | The link or synchronization is not healthy enough for ordinary editing. | Stop configuration work and resolve the communication problem. |
| Reconnecting | The app is retrying the previous endpoint. | Wait for Ready or select Disconnect to cancel the retry. |

A heartbeat is a recurring MAVLink message that helps Vektor identify the controller and monitor the connection. The system ID identifies a vehicle on a MAVLink network, while the component ID identifies a component within that system. Check these against the expected vehicle when more than one device may be transmitting.

{% capture ready %}
**Ready** refers to the communication and configuration session. It does not mean that the motor outputs are safe, that the receiver is working, or that the vessel is ready for autonomous operation. Those checks are separate.
{% endcapture %}
{% include admonition.html type="info" title="Connection readiness is not propulsion readiness" body=ready %}

## 4. Verify your first session

1. Check that the connection status reaches **Ready** and the reported MAVLink system and component IDs are the expected ones.
2. Open **Hardware → Overview** and check which controller is connected and record the installed firmware image filename.
3. Open **Parameters**. The list should contain the parameters reported by this controller. Use **Refresh** if you need to request them again.
4. Open **Hardware → MAVLink** and confirm that messages from the controller arrive. Inspect a stream to see its latest reported values.
5. With propulsion safely isolated, check **Hardware → RC Input** when the receiver is powered and the transmitter is connected. Move one control at a time and observe which channels respond.

<figure class="manual-figure">
  <a href="{{ '/assets/images/compass-reported-sensors.png' | relative_url }}"><img src="{{ '/assets/images/compass-reported-sensors.png' | relative_url }}" alt="Hardware Overview with firmware identity, MAVLink rates, and health flags for each sensor" width="1480" height="870" loading="lazy"></a>
  <figcaption>In this live USB session on COM4, the connection bar shows Ready and Hardware → Overview shows the controller identity and incoming MAVLink traffic.</figcaption>
</figure>

{% capture checks %}
- The expected controller is connected and its session is Ready.
- The firmware identity has been recorded.
- The parameter list has loaded.
- Live telemetry is arriving; receiver signals are checked separately.
- No propulsion test or configuration write was needed just to establish the connection.
{% endcapture %}
{% include checklist.html title="First connection checklist" body=checks %}

## If the connection stalls

| Symptom | What to check |
| --- | --- |
| Serial device missing or busy | Use a USB data cable, check the OS driver or USB permission, and close other apps using the port. |
| Transport open, no heartbeat | Verify controller power, baud and MAVLink protocol. For UDP, check the destination IP, port and local firewall. |
| Heartbeat but no parameter list | Confirm the vehicle identity, allow synchronization, and use Refresh in Parameters when available. Check the return path on wireless bridges. |
| Values visible but editing unavailable | Check that the session is Ready, configuration is unlocked and another operation is not in progress. |
| Repeated degraded or lost sessions | Check cables, power and network reliability. Do not repeatedly submit writes while the link is unstable. |
| Receiver channels not moving | The MAVLink link can work without RC. Check receiver power, binding and the RC Input serial port separately. |

When finished, select **Disconnect**. Keep the vessel safely powered down as appropriate. Continue with [Check your boat]({{ '/manual/meet-your-boat/' | relative_url }}) and [Save your setup]({{ '/manual/save-your-setup/' | relative_url }}) before changing the configuration.

To start configuring a new model, open **Vessel → Layout** and select **Choose layout…**. See the [layout chooser screenshots]({{ '/app/vessel/' | relative_url }}#vessel-layout) for the VSP and AZI previews.

For a comparison of desktop and Android capabilities, see [Choose the right Vektor platform]({{ '/manual/platforms/' | relative_url }}).
