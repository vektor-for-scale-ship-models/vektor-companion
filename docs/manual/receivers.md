---
title: Choose a transmitter and receiver
description: Match your radio module to a receiver that can send serial control channels to Vektor.
permalink: /manual/receivers/
---

For a wired radio setup, Vektor needs a receiver that outputs compatible **serial RC channels**. Check the manual for the exact receiver model and firmware before choosing it. A receiver with servo sockets may also have an assignable serial output. The signal configured on that socket determines how it connects to Vektor.

## Check compatibility before choosing a receiver

| Connection | What to check |
| --- | --- |
| **Transmitter → receiver** | The radio module and receiver must share an over-the-air protocol and compatible settings. |
| **Receiver → Vektor** | The receiver must output a supported serial channel protocol on the pins you plan to use. |
| **Vektor → transmitter (optional)** | Add a compatible return path if you want to see ship readings on the transmitter. Manual control works with the serial RC channel connection alone. |

We recommend **at least 10 usable control channels** for a scale ship. That gives you room to assign separate controls to the main drives, steering, thrusters, and scale functions such as a winch, lights, or sound.

Fewer channels can work if you make trade-offs. For example, you might pair two functions on one switch, trigger several movements as a sequence, or give up independent control of some accessories. Count the functions you want to operate independently before choosing a radio mode.

Check how many channels the selected radio mode actually transmits, which can differ from the receiver’s socket count. If a function uses a proportional dial or three-position switch, check that its channel has enough resolution and positions. [ExpressLRS switch modes](https://www.expresslrs.org/software/switch-config/)

## Plan the controls before buying hardware

Start with the model's intended operations rather than the receiver's number of sockets. For a twin-drive tug, decide whether each drive needs independent control or whether the controller should coordinate them. Count proportional controls separately from simple on/off requests. A three-position switch for navigation, for instance, needs three distinct received values, not three separate channels.

| Requirement | What to verify in the radio system |
| --- | --- |
| Independent drive or thruster control | Enough proportional channels, usable resolution and repeatable neutral positions. |
| Navigation selection | A stable three-position channel if using the supported NavMode function. |
| Several timed scale movements | One shared trigger may be sufficient for a coordinated sequence. |
| Battery or shaft readings on the transmitter | A supported return telemetry connection and appropriate sensor mapping. |

{% capture context %}
A serial receiver channel is a source in Vektor. It may feed more than one destination, and a propulsion component or sequence may generate several output signals from relatively few inputs. Count independent operator requests rather than assuming you need one receiver channel per servo. See [Understanding control signals]({{ '/manual/control-signals/' | relative_url }}).
{% endcapture %}
{% include admonition.html type="info" title="The Router separates channel count from output count" body=context %}

## Common equipment examples

These are examples of the compatibility checks above. Apply the same checks to any transmitter and receiver combination.

<figure class="manual-figure">
  <img src="{{ '/assets/images/rc/ardupilot-rc-systems.png' | relative_url }}" alt="Spektrum and RadioMaster transmitters pictured with a Graupner HoTT receiver and a small serial receiver" width="1469" height="1140" loading="lazy">
  <figcaption>Examples of RC equipment. Image by the ArduPilot documentation contributors. <a href="https://ardupilot.org/plane/docs/common-rc-systems.html">Source</a> · <a href="https://creativecommons.org/licenses/by-sa/3.0/">CC BY-SA 3.0</a></figcaption>
</figure>

### RadioMaster TX16S Mark II with EdgeTX

1. Identify the installed RF module. With an **ExpressLRS** module, use a matching ExpressLRS receiver with a wired **CRSF** output. With a **4-in-1** module, choose the RF protocol that matches your receiver and verify the receiver’s wired output separately. The available protocols depend on the module and regional variant.
2. Create a model for the ship, select the matching **Internal RF** or **External RF** module in EdgeTX, and bind the receiver using the module’s procedure.
3. In **Mixes**, assign each stick or switch to a channel. For example, assign a three-position switch to a spare channel for a scale function. Use **Outputs** to review direction, centre, and limits.
4. Configure the receiver’s serial output and [verify the same channels in Vektor]({{ '/manual/radio/' | relative_url }}).

[RadioMaster TX16S Mark II](https://radiomasterrc.com/collections/newest-product/products/tx16s-mark-ii-radio-controller) · [EdgeTX RF setup](https://manual.edgetx.org/color-radios/model-settings/model-setup/internal-external-rf) · [EdgeTX model settings](https://manual.edgetx.org/color-radios/model-settings)

With ExpressLRS, check the selected channel mode in addition to the EdgeTX mixer. Some modes give auxiliary channels fewer steps than the main sticks. For example, a two-position auxiliary channel cannot carry a middle switch position, and a low-resolution channel may make a proportional winch or crane control move in steps. Verify all positions in Vektor before assigning the function. [ExpressLRS switch modes](https://www.expresslrs.org/software/switch-config/)

### Graupner HoTT

On a HoTT receiver that offers **SUMD**, enable that serial channel output and check which socket carries it. **SUMO** is Graupner’s PPM sum mode. Use the receiver’s telemetry connection separately if you want to send Vektor readings back to the radio. [Graupner programming manual](https://asset.conrad.com/media10/add/160267/c1/-/en/001385044ML02/mode-demploi-1385044-radiocommande-avec-pupitre-graupner-mc-20-hott-avec-recepteur-24-ghz-nombre-de-canaux-12.pdf#page=250)

### FlySky

Match the receiver to your FlySky radio system, then select **i-BUS OUT** for channels. On some receivers this is a shared **SERVO/S.BUS** socket with a selectable output mode. **SENS** is the receiver’s i-BUS sensor connection for return telemetry. [FlySky FS-ST8 manual](https://www.flysky-cn.com/s/FS-ST8Usermanual20250422-EN.pdf#page=12)

[Compare receiver protocols]({{ '/manual/receiver-protocols/' | relative_url }})

For workbench setup and function checks, [test with Vektor’s Virtual RC controller]({{ '/manual/virtual-rc/' | relative_url }}).

{% capture checks %}
- Verify the exact transmitter module and receiver RF compatibility.
- Verify the wired serial output and the board’s electrical interface.
- Check the actual channel count, resolution and available switch positions.
- Identify the intended loss-of-link behaviour and test it before sailing.
{% endcapture %}
{% include checklist.html title="Before choosing a radio system" body=checks %}
