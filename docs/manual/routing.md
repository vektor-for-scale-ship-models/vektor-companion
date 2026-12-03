---
title: Choose what each control does
description: Build and verify the signal paths that connect your radio, control components and onboard equipment.
permalink: /manual/routing/
---

The Router is where Vektor differs most from common ArduPilot workflows. Standard ArduPilot vehicles offer flexible output-function assignments, commonly through `SERVOx_FUNCTION`, as well as RC options. Vektor exposes individual connections between signal producers and consumers instead. You decide not only which output drives the equipment, but also which input feeds the component that calculates the output.

For a conventional rudder and motor, the distinction may seem small. On a ship with two Voith Schneider drives, two azipods, auxiliary thrusters or a collection of moving scale features, it makes the control system much easier to adapt to the actual model. The same radio channel can be used in several places, and a component can be configured independently of the pins to which its actuators are connected.

Read [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}) first if receiver pulse values and logical outputs are new to you.

## Think in connections, not channel numbers

A **source** produces a signal. A **destination** receives that signal. A **route** is the connection between one source and one destination. Each route occupies one of 32 numbered slots in the controller.

A useful way to plan the setup is to start at the equipment and work backwards. Ask which physical connector drives it, whether its command must come from a control component, and which radio control should supply the component's input. Then build the path in that order on paper before editing the Router.

| Question | Example answer |
| --- | --- |
| What equipment should move? | A bow thruster ESC. |
| Where is it connected? | The physical output associated with PWM6. |
| Who should calculate its command? | The bow thruster component. |
| Which radio control requests thrust? | RC3, verified in the input monitor. |
| Which routes are required? | RC3 → THRBOW.IN and THRBOW.OUT → PWM6. |

The numbers in this chapter are illustrative. Do not use a PWM destination without checking the actual board connectors and wiring.

{% capture concept %}
Selecting a vessel layout, configuring a drive and connecting its inputs and outputs are separate jobs. A component may have all its parameters configured correctly but still receive no usable input, or have no route to the equipment it is supposed to operate.
{% endcapture %}
{% include admonition.html type="info" title="Configuration is not wiring" body=concept %}

## Before editing

{% capture warning %}
Isolate propulsion power and make moving equipment safe before changing routes. Applying a route can interrupt a previously working signal or deliver a different command to an ESC or servo. Neither the configuration lock nor the application's validation summary is an emergency stop. Keep the controller powered only as required for safe configuration and have a reliable way to remove actuator power.
{% endcapture %}
{% include admonition.html type="danger" title="Prevent unintended movement" body=warning %}

Connect to the controller and wait for parameter synchronization. Save a parameter backup, record the existing route assignments, and identify the radio channels and actual output connectors. If the configuration lock is enabled, unlock editing only when you are ready to make changes.

Open **Routing**. The Table and Graph represent the same route slots. Use whichever is easier to understand. The Table is particularly helpful for reviewing a small number of precise assignments. The Graph is useful for tracing several component inputs and outputs at once.

## Example 1: a direct servo connection

Suppose a spare receiver channel controls a simple hatch servo, with no automatic sequence. The servo is connected to the board output identified as PWM5, and the control is on RC4. This example assumes the output is confirmed physical, the servo is suitable for the signal, and the mechanism can be tested without binding.

1. In **Routing → Table**, select **+ Add route** if unused slots are hidden, or choose a completely empty slot if all slots are shown.
2. Set **Source** to `RC4`.
3. Set **Destination** to `PWM5`. If it is unavailable, inspect the existing assignment instead of creating a second producer.
4. Check the route status and the validation summary. Review the intended change against the saved configuration.
5. Select **Apply Changes**, check **Current vehicle** against **Pending**, then confirm the review with **Apply changes**.
6. Wait for the applied-and-verified result. Check the output mapping in Hardware before powering the servo.
7. Under safe conditions, test limited travel and verify that the hatch moves in the intended direction without hitting its stops.

{% capture note %}
The route connects the receiver signal to the PWM endpoint. It does not establish servo travel limits, physical movement direction or a safe mechanical neutral. Those need independent verification. See [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}).
{% endcapture %}
{% include admonition.html type="note" title="One route does not complete actuator calibration" body=note %}

## Example 2: route through a bow thruster component

A thruster component can interpret a requested thrust signal using its configured behaviour. A direct RC-to-PWM connection bypasses this processing, so it is not equivalent to connecting the component's output to the ESC.

For the example above, create both connections:

| Route | Source | Destination | Role |
| --- | --- | --- | --- |
| First | `RC3` | `THRBOW.IN` | Supplies the requested command. |
| Second | `THRBOW.OUT` | `PWM6` | Supplies the calculated output to the ESC's PWM endpoint. |

Configure the bow thruster itself using its supported settings. In particular, check neutral, output direction and limits before testing. A valid route does not automatically enable a disabled component or grant navigation authority. Consult [Use bow and stern thrusters]({{ '/manual/thrusters/' | relative_url }}) for the component-specific setup.

Observe RC3, the component output when available, and PWM6. If the first signal changes but the component output does not, investigate component enablement, input interpretation and status. If the component reports an output but PWM6 does not respond, inspect the second route and the physical output mapping.

## Example 3: a component with multiple inputs and outputs

A VSP drive illustrates why the Router is useful. A drive can receive two axis commands, calculate rod positions and produce a separate speed command. Connecting the sticks directly to the rod servos would bypass the drive's calculation.

The following example is a signal-path illustration for one VSP component, not a complete commissioning preset. It assumes the selected vessel arrangement and running firmware support VSP1. Determine the real axis assignments, linkage geometry and actuator wiring from your installation.

| Source | Destination | Purpose |
| --- | --- | --- |
| `RC1` | `VSP1.IN1` | First axis request |
| `RC2` | `VSP1.IN2` | Second axis request |
| `RC3` | `VSP1.RPM_IN` | Speed request |
| `VSP1.OUT1` | `PWM1` | First rod command |
| `VSP1.OUT2` | `PWM2` | Second rod command |
| `VSP1.RPM_OUT` | `PWM3` | Motor speed command |

The six routes are independent connections. For example, changing `VSP1.OUT2` to a different free PWM destination need not change the radio assignment to `VSP1.IN2`. It does require reviewing the new output's calibration and the actual wiring.

See [Set up Voith Schneider drives]({{ '/manual/vsp/' | relative_url }}) for the specific drive arrangement. Use the Vessel commissioning guidance as a starting point for the complete vessel, not this isolated example.

## One source can supply several destinations

The general Router rule is one producer per destination. Two different destinations can normally receive the same source. For example, a switch may be connected to two distinct function inputs if the actions and their configuration permit that combination. Each connection consumes a separate route slot.

The opposite arrangement is not valid. Two sticks cannot both be routed to `PWM5` with the expectation that the Router will choose between them, add their values or apply a priority. Such a combination needs an explicitly supported processing component or a different control arrangement.

{% capture compatibility %}
Azipod actuator outputs have additional restrictions when the firmware supports them: a steering or motor output must go directly to PWM and may have only one PWM destination. Each pod needs one steering and one motor route. A stored azipod route can remain dormant when its actuator support or running layout is unavailable.
{% endcapture %}
{% include admonition.html type="compatibility" title="Not every source can be copied freely" body=compatibility %}

## Change or remove an existing connection

To move an existing command to another destination, edit its row or remove and recreate the graph connection. Inspect the original destination and make sure its equipment will remain in a safe state when disconnected. Clearing both endpoints to `--` removes the route from the draft. It does not renumber the remaining routes.

When exchanging destinations between two rows, it may be necessary to clear the affected connections first to make the destination choices available. Complete the intended assignments before applying the batch. A half-completed route is not a usable connection.

Use **Revert** to discard pending Router changes. This restores the last accepted vehicle snapshot, not an earlier configuration that has already been applied. Use **Reload** to read the controller again when the device state is uncertain, after reviewing any pending work. A backup is needed to recover an older setup.

## Understand the validation result

The Router checks its proposed connections for unavailable endpoints, conflicting destinations and unsupported component feedback loops. It also checks for modified or draft rows that lack one endpoint. A valid graph is an important check, but it does not prove that the correct equipment is wired to each output or that the running firmware will grant every component control authority.

Some stored routes are marked **Dormant** because the selected propulsion family is not running or the required actuator arrangement is incomplete. Do not treat this as a request to delete every dormant route. First determine whether the controller needs a reboot, whether the hardware is supported and whether the stored route is intentional.

The [Routing workspace reference]({{ '/app/routing/' | relative_url }}) explains all route states and the apply workflow in greater detail.

{% capture caution %}
Router Apply changes the controller in several verified parameter-write steps. It is not an all-or-nothing transaction. During a failure, some edited destinations may be detached or some changes may already be stored. Keep the equipment safe, read back the actual configuration and repair it deliberately before testing again.
{% endcapture %}
{% include admonition.html type="caution" title="If an apply operation fails" body=caution %}

## Verify the complete path

{% capture checks %}
- The transmitter control changes the expected raw RC channel and no unexpected mixed channels.
- The applied route source and destination match the wiring record.
- Every required component input and output is connected, and component status permits the intended operation.
- Every actuator destination corresponds to a real output on the installed controller.
- Output calibration and direction have been verified for the connected equipment.
- A small, safe physical test confirms the expected movement and return to the intended resting condition.
- Receiver-loss behaviour has been checked under controlled conditions according to the installed receiver, firmware and equipment requirements.
- The commissioned configuration has been backed up.
{% endcapture %}
{% include checklist.html title="Signal path commissioning checklist" body=checks %}

## Troubleshooting

| Symptom | What to investigate |
| --- | --- |
| A source does not change when moving a stick | Inspect RC input telemetry and transmitter channel assignment. |
| Destination cannot be selected | Check existing routes and supported endpoints. |
| Component output does not change | Check input route, component settings, running propulsion family and reported readiness. |
| Output differs from receiver pulse | Determine whether the route passes through a component and inspect PWM mapping. |
| Servo or ESC does not react | Verify physical output availability, wiring, power and equipment requirements. |
| Changes appear in the graph but not on the controller | Check pending changes, Apply and readback results. |
| Function does not activate | Check its input route, trigger settings, enabled state and effective firmware gates. |

Continue with [Understanding physical outputs]({{ '/manual/physical-outputs/' | relative_url }}) and [Triggered functions]({{ '/manual/triggered-functions/' | relative_url }}). These chapters explain the two different ways a routed command can be used.
