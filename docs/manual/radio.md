---
title: Find your sticks and switches
description: Connect a serial RC receiver and verify each stick and switch.
permalink: /manual/radio/
---

For wireless configuration and live readings in the Vektor app, we recommend a [DroneBridge Wi-Fi adapter]({{ '/getting-started/' | relative_url }}#dronebridge). The adapter uses a separate MAVLink connection, while the serial receiver carries your transmitter controls.

## Connect the receiver

1. Keep propulsion and other mechanisms physically unable to move during the bench check. Vektor can produce output pulses at startup when routes are already configured.
2. Select a compatible serial output on the receiver. Check its pinout, supply voltage, and signal requirements against the controller documentation. Connect a common ground.
3. On **H7 controller boards**, assign RC Input to any available hardware UART. On **F405 controller boards**, use the dedicated **RC Input** pins. Follow the pinout for your controller board, especially when CRSF needs both RX and TX.
4. Open **Hardware → Serial Ports**, set the receiver’s port to **RC Input** (`SERIALx_PROTOCOL = 23`), apply, and reboot the controller. Use one RC Input port. The serial decoder detects the protocol and wire speed, so the baud selector does not choose SBUS, CRSF, SUMD, or i-BUS.

## Check the channels

1. Turn on the correct transmitter model and confirm the receiver has linked. Keep any **Virtual RC** override off while checking the physical receiver.
2. Open **Hardware → RC Input**. Check the reported protocol when available, then move one stick or switch at a time.
3. Record the channel that moves and check direction, centre or neutral, travel, and each switch position. Use your own transmitter model as the reference for channel order.
4. With mechanisms still unable to move, simulate loss of the radio link and check that the controller recognises receiver loss. Inspect **Hardware → PWM Output** and, where necessary, independently verify that the physical PWM signals are disabled.

## Receiver loss and failsafe behaviour

By default, Vektor disables **all PWM outputs** when the controller detects loss of the receiver signal. This applies to directly routed outputs as well as outputs supplied by propulsion components and scale functions. It is a system-wide response, rather than a separate neutral setting for each route.

Disabling an output means that the controller stops providing its PWM control signal. It does not send a neutral pulse or move a servo to a predetermined position. It also does not disconnect the electrical supply to the equipment. An ESC, servo or switching module determines its own physical response to the missing signal.

{% capture context %}
The receiver must allow the controller to recognise that radio control has been lost. Some receivers continue sending apparently valid channel values when the transmitter link is interrupted, either by holding their last values or by substituting preset values. Configure and test your receiver so the loss is detectable, following its manufacturer's instructions. Losing the app's MAVLink connection is a separate event and does not by itself establish receiver loss.
{% endcapture %}
{% include admonition.html type="caution" title="Disabling PWM is not the same as cutting power" body=context %}

More advanced failsafe functionality is planned for future firmware development. Do not assume that configurable per-output recovery positions, automatic return manoeuvres or other autonomous recovery actions are available today.

### Verify loss and recovery on the workbench

1. Physically isolate propulsion and moving mechanisms. Keep Virtual RC overrides off so the test represents the physical receiver.
2. Establish normal radio operation and confirm that the expected inputs and outputs respond.
3. Interrupt the transmitter link using the receiver manufacturer's recommended test procedure. Confirm that the controller recognises the loss and disables the PWM signals. Fresh telemetry is useful, but a signal tester or other suitable independent measurement provides stronger evidence of physical signal removal.
4. Return the transmitter controls to their intended safe positions before restoring the link. Verify the actual recovery behaviour and any component-specific neutral or rearm requirements before reconnecting equipment.

Repeat the test after changing the receiver, transmitter failsafe configuration, firmware or relevant routing. Do not perform the first loss test with a freely moving vessel.

## Record a channel map

Record which control changes each channel before connecting it to a function in **Routing**. Here is an example for a ship with two drive controls, a bow thruster, and a switched scale function. Use the channel numbers you actually see in **RC Input**.

| Transmitter control | Example channel | What to check in Vektor |
| --- | --- | --- |
| Throttle stick | RC1 | Moves smoothly through the range. On a centred bidirectional control, check that the centre reading is repeatable. |
| Steering stick | RC2 | Moves in the expected direction and returns to centre. |
| Bow thruster dial | RC3 | Small turns make small changes, with a repeatable neutral position if the thruster is bidirectional. |
| Three-position function switch | RC7 | Three distinct, stable values. Example readings are around 1000, 1500, and 2000 µs. |

### Check the raw values

The Router uses the decoded receiver pulse values. Inherited `RC1_MIN`, `RC1_MAX` and `RC1_TRIM` settings do not rescale that raw Router input. Use the actual readings in microseconds when choosing a function threshold or commissioning a component. Changing physical PWM limits is a separate operation and will not correct a missing or misassigned receiver channel.

{% capture checks %}
- Verify every required control and switch position.
- Record direction, neutral and travel using actual readings.
- Verify physical receiver behaviour without Virtual RC overrides.
- Check the effect of transmitter loss on downstream commands.
{% endcapture %}
{% include checklist.html title="Receiver verification" body=checks %}

## Test functions with Virtual RC {#virtual-rc}

Use the [Virtual RC controller guide]({{ '/manual/virtual-rc/' | relative_url }}) to test routes and functions on the workbench without a physical transmitter.

## Find where the signal stops

| What you see | Where to check |
| --- | --- |
| Receiver indicates no radio link | Check the selected transmitter model, RF module settings, and binding. |
| Receiver is linked and Vektor shows no moving channels | Check the receiver’s serial output mode, controller board pins, port role after reboot, common ground, and inversion where applicable. |
| The channel moves but skips positions or steps through a dial | Check the transmitter mix and the resolution or switch mode of that RF channel. |
| The correct input moves but the expected output stays still | Check [Routing]({{ '/app/routing/' | relative_url }}) and the assigned function. |

If the reported input or output remains unchanged, use the [RC Input reference]({{ '/app/hardware-rc/' | relative_url }}) and [PWM Output reference]({{ '/app/hardware-pwm/' | relative_url }}) to distinguish fresh output reports from missing or old telemetry. Verify signal removal independently when it matters to safety.

[Compare receiver protocols]({{ '/manual/receiver-protocols/' | relative_url }})

After identifying the receiver channels, continue with [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}), then [Choose what each control does]({{ '/manual/routing/' | relative_url }}) to assign them. For switch-controlled firmware actions, see [Triggered functions]({{ '/manual/triggered-functions/' | relative_url }}).
