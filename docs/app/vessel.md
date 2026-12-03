---
title: Vessel
description: Understand layout selection, propulsion parameters, route presets and commissioning status in the Vessel workspace.
permalink: /app/vessel/
---

The **Vessel** workspace is the starting point for matching Vektor to your model. It shows the selected propulsion arrangement, the reported running configuration and the commissioning checks. The task-oriented procedure is in [Check your boat]({{ '/manual/meet-your-boat/' | relative_url }}). This page explains the controls and the information behind them.

## Vessel layout

Start configuring a model in **Vessel → Layout**. Select **Choose layout…** for a new setup or **Change layout…** to review another arrangement. Under **Propulsion type**, select **VSP** or **AZI**, then use the **Layout** list to pick the arrangement that matches the installed drives. The app may preselect the current layout when you open the chooser. You can inspect the preview while disconnected and select **Cancel** to close the chooser without applying the choice.

<figure class="manual-figure">
  <a href="{{ '/assets/images/vessel-setup-vsp.png' | relative_url }}"><img src="{{ '/assets/images/vessel-setup-vsp.png' | relative_url }}" alt="Vessel layout chooser showing the aft-mounted VSP preview, the Bow tunnel thruster checkbox, and the Apply layout and Cancel buttons" width="1480" height="610" loading="lazy"></a>
  <figcaption>The VSP AFT layout preview shows the two stern drives. Select Bow tunnel thruster if your model has one and you want to include it in the route preset.</figcaption>
</figure>

<figure class="manual-figure">
  <a href="{{ '/assets/images/vessel-setup-azi.png' | relative_url }}"><img src="{{ '/assets/images/vessel-setup-azi.png' | relative_url }}" alt="Vessel layout chooser previewing twin aft azipods, with AZI1 on port and AZI2 on starboard" width="1480" height="610" loading="lazy"></a>
  <figcaption>The AZI AFT preview identifies the port and starboard drives. It is shown here before applying the layout.</figcaption>
</figure>

| Family | Layout | Configuration represented by the app |
| --- | --- | --- |
| VSP | AFT · aft mounted | `VSP_CONF = 1` |
| VSP | VWT · Voith water tractor | `VSP_CONF = 2` |
| VSP | Ferry | `VSP_CONF = 3` in the bundled app preset |
| AZI | AFT · twin aft azipods | `AZI_CONF = 1` |

The AFT VSP layout also offers an optional bow tunnel thruster checkbox for the baseline preset. It changes the suggested routes and connection guidance. It does not by itself configure the thruster's motor, PWM calibration or navigation participation.

{% capture ferry %}
`VSP_CONF` defines 0 as unspecified, 1 as AFT and 2 as VWT. The app also offers a Ferry preset (3) for layout selection. The documented coordinated VSP geometry covers AFT and VWT. Verify automatic drive control separately before using Ferry for assisted navigation.
{% endcapture %}
{% include admonition.html type="compatibility" title="Ferry and firmware support" body=ferry %}

<figure class="manual-figure">
  <a href="{{ '/assets/images/live-vessel.png' | relative_url }}"><img src="{{ '/assets/images/live-vessel.png' | relative_url }}" alt="Vessel workspace showing a Voith water tractor layout above recommended routes and installation connections" width="1480" height="870" loading="lazy"></a>
  <figcaption>The selected layout and its suggested connections are shown together for review. The running propulsion type is reported separately.</figcaption>
</figure>

## Apply layout

The effect of **Apply layout** depends on whether Vektor is connected.

| State | Effect |
| --- | --- |
| Disconnected | Stores the offline layout choice for preview. No controller write occurs. |
| Ready and configuration unlocked | Writes the advertised layout parameter and, where available, the main propulsion family parameter. Values are verified after writing. |
| Vehicle unavailable, configuration locked or incompatible firmware | The connected layout change cannot be completed. Review the reported error. |

The connected workflow writes the layout value before the main propulsion type if both are needed. It is not a single atomic operation. If one write fails or the session changes, reconnect and inspect the confirmed configuration before retrying.

### Parameters behind the layout

| Parameter | Meaning | Metadata default / values |
| --- | --- | --- |
| `MAIN_PROP_TYPE` | Main propulsion family selected at firmware boot. Tunnel thrusters are independent. | Default 0; 0 = VSP, 1 = Azipod. |
| `AZI_CONF` | Boot-latched azipod arrangement; drive 1 is port and drive 2 starboard in AFT. | Default 0; 0 = unspecified, 1 = AFT. |
| `VSP_CONF` | Vessel layout used by VSP geometry and coordinated allocation checks. Does not configure the individual rod mapping. | Default 0; documented layouts 1 = AFT, 2 = VWT. |

These are metadata defaults, not necessarily the values on your model. Older VSP-only firmware may lack `MAIN_PROP_TYPE`; AZI selection on a connected vessel requires discovery of both `MAIN_PROP_TYPE` and `AZI_CONF`. Workspace visibility preferences can also affect the choices offered.

{% capture reboot %}
Changing the main propulsion family or AZI layout requires a controller reboot. The app may show a saved configuration that differs from the running propulsion workspace until that reboot. Do not test the new drive arrangement until you have safely restarted, reconnected and checked the reported configuration and routes.
{% endcapture %}
{% include admonition.html type="caution" title="Configured versus running propulsion" body=reboot %}

## Commissioning panel

Select **Show commissioning** to reveal the commissioning guidance if it is hidden. The panel combines the recommended connections for the selected layout and six status checks. It is an inspection aid, not a series of automatic calibration actions.

| Check | What Vektor evaluates | What you still need to verify |
| --- | --- | --- |
| Connection | Open transport, heartbeat, link health and parameter readiness. | Correct physical controller and a reliable connection. |
| Serial receiver | Reported serial ports, RC Input assignment and receiver activity. | Correct connector, wiring and receiver protocol. |
| RC Input | Whether live RC channels are reported. | Which stick controls which channel, actual neutral and travel. |
| PWM Outputs | Available output calibration, invalid settings and activity. | Suitable mechanical limits, stop signals and actual movement. |
| Routing | Route count, validation conflicts and pending modifications. | Each route corresponds to your intended control path. |
| Verification | Combined core check states and reboot requirement. | Physical commissioning, failsafe behaviour and safe operation. |

A check may be **Waiting**, **OK**, **Warning** or **Needs attention**. Waiting commonly means that the data required for the check has not arrived yet. Warning identifies an incomplete or questionable condition. Needs attention identifies a reported issue, such as conflicting routes or invalid PWM calibration. OK is limited to the condition that the app checked.

{% capture status %}
The overall summary counts the six status checks. Even if all six are OK, the controller has not automatically checked the mechanical installation, actual actuator movement or on-water behaviour. Keep the final manual verification separate from the displayed summary.
{% endcapture %}
{% include admonition.html type="info" title="What the status does and does not establish" body=status %}

### Recommended routes and connections

The VSP presets contain ordered route pairs. AFT, VWT and Ferry use the same 12-route dual-drive baseline; AFT can include two optional bow thruster routes. The AZI preset contains connection guidance without a route list, so its outputs must be assigned to actual channels in Routing.

With an editable, synchronized vehicle, **Load / replace local routes** stages the nonempty preset into the local route table and clears remaining slots. Review the result in **Routing** before applying it to the controller. Layout selection and route replacement are separate operations. In particular, applying a new propulsion family does not rebuild your existing routes automatically.

{% capture router %}
The Router is the biggest difference from common ArduPilot workflows. A drive's input and output connections are explicit: the layout identifies the component arrangement, but the routes determine which receiver signals reach the component and which physical outputs receive its calculated commands. Read [Understanding Vektor]({{ '/manual/understanding-vektor/' | relative_url }}) and the [Routing reference]({{ '/app/routing/' | relative_url }}) for details.
{% endcapture %}
{% include admonition.html type="note" title="Layout and routing are separate" body=router %}

## Vessel visualization settings

Do not confuse the Vessel chooser with the **Vessel Layout Configurator** available for native hosts under the VSP and vessel visualization preferences. That editor lets you position symbols and captions, adjust the displayed hull and save a local visual arrangement. Moving a marker does not move a drive in firmware, alter wiring or change the physical geometry used by navigation.

See [Settings]({{ '/app/settings/' | relative_url }}) for the visualization preferences.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No layout selected | Choose a supported layout offline or connect and inspect the current configuration. |
| AZI unavailable | Check that the workspace is enabled and connected firmware reports the required parameters. |
| Apply layout fails | Check Ready state, configuration lock, pending writes, test activity and supported parameters. |
| Propulsion page still shows the previous family | Check the reboot requirement and running propulsion status. |
| No recommended routes for AZI | Expected for the bundled AZI preset; use the connection guidance and assign channels manually. |
| RC or PWM checks show a warning | Inspect the relevant Hardware tabs rather than repeatedly applying the layout. |
| Route count is nonzero but the vessel behaves incorrectly | Verify the actual source/destination assignments and calibration. A route count does not establish correct wiring. |

Return to [Check your boat]({{ '/manual/meet-your-boat/' | relative_url }}) for the complete workbench checklist.
