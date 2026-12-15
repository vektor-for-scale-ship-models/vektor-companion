using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Views;

AppBuilder.Configure<Application>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
UiLanguage.Apply("en");
var checks = 0;
checks += Task.Run(CompanionReleaseChecks.RunAsync).GetAwaiter().GetResult();
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    checks++;
}
void Invalid(TimedActionSettings settings)
{
    try { settings.Validate(); throw new Exception("Accepted invalid timed action"); }
    catch (InvalidDataException) { checks++; }
}
ReceivedParameter Parameter(string name, double value) => new(name, value, (float)value, 0, 0, MavlinkParamType.Real32, default);
// FTP capabilities arrive after the heartbeat; discovery must clear the pending status.
var storageConnection = new MavlinkConnection();
using (var storage = new StorageBrowserViewModel(new MavlinkFtpClient(storageConnection)))
{
    storage.UpdateVehicleSupport(true, 0);
    Check(!storage.CanBrowse && storage.Status.Contains("not been advertised"), "Storage claimed missing firmware before capabilities arrived");
    storage.UpdateVehicleSupport(true, MavlinkFtpClient.CapabilityFlag);
    Check(storage.CanBrowse && storage.Status == "MAVLink FTP explorer is ready.", "FTP discovery retained unavailable status");
    storage.ReportClientError("Directory read failed.");
    storage.UpdateVehicleSupport(true, MavlinkFtpClient.CapabilityFlag);
    Check(storage.Status == "Directory read failed.", "Repeated capabilities overwrote storage operation status");
    storage.UpdateVehicleSupport(false, 0);
    Check(!storage.CanBrowse && storage.Entries.Count == 0 && storage.Status == "Storage disconnected.", "Disconnect retained storage availability");
}
storageConnection.DisposeAsync().AsTask().GetAwaiter().GetResult();
// OMNI+ wire IDs, fixed-axis geometry and illustrative commissioning scale.
var omni = OmniGeometry.Barge();
Check(OmniGeometry.Valid(omni), "OMNI barge draft invalid");
var nominal = OmniGeometry.Capacity(omni);
Check(Math.Abs(nominal.Surge-30)<1e-8 && Math.Abs(nominal.Sway-30)<1e-8 && Math.Abs(nominal.Yaw-30)<1e-8, "OMNI nominal capacity differs from firmware");
var screen = OmniGeometry.ToCanvas(-.73,.27,new Point(200,150),103);
var converted = OmniGeometry.FromCanvas(screen,new Point(200,150),103);
Check(converted == (-.73,.27), "OMNI coordinate transform sign/scale mismatch");
Check(OmniGeometry.FromCanvas(OmniGeometry.ToCanvas(-.73,.27,new Point(600,300),281),new Point(600,300),281)==converted, "OMNI resize changed physical coordinates");
omni["OMNI1_X"]=-.95;
Check(OmniGeometry.Capacity(omni)==nominal, "Longitudinal screw X incorrectly changes yaw");
omni["OMNI1_Y"]=omni["OMNI2_Y"]; omni["OMNIB_X"]=omni["OMNIS_X"];
Check(!OmniGeometry.Valid(omni), "Singular OMNI geometry accepted");
Check(OmniRouteEndpoints.Decode(161,true)=="OMNI1.MOT_OUT" && OmniRouteEndpoints.Decode(161,false)=="OMNI1.SURGE_IN", "OMNI directional wire endpoint collision");
Check(OmniRouteEndpoints.Decode(162,true) is null && OmniRouteEndpoints.Decode(171,false) is null, "Unsupported OMNI endpoint exposed");
Check(OmniRouteEndpoints.TryEncode("OMNI1.YAW_IN",false,out var omniYawCode) && omniYawCode==163, "OMNI yaw route mismatch");
var omniChoice = Vektor.Desktop.Commissioning.CommissioningPresetCatalog.LoadAll().Single(c=>c.Id=="omni-plus");
Check(omniChoice.PropulsionFamily==PropulsionFamily.Omni && omniChoice.Configuration==1 && omniChoice.Routes.Count==8, "OMNI commissioning catalog mismatch");
Check(ParameterMetadataCatalog.TryGet("OMNI1_X",out var omniMeta) && omniMeta.Units=="m", "OMNI metadata missing");
// Router presentation is family-scoped; switching never rewrites RT slots.
var groupedRouter = new RoutingViewModel();
var familyNames = new[] { "VSP", "AZI", "OMNI+" };
foreach(var family in new[]{PropulsionFamily.Vsp,PropulsionFamily.Azi,PropulsionFamily.Omni})
{
    groupedRouter.SetOmniRoutingState(true,family==PropulsionFamily.Omni,family);
    var nodes=groupedRouter.Graph.Nodes.Where(n=>familyNames.Contains(n.Title)).ToArray();
    Check(nodes.Length==1 && nodes[0].Title==familyNames[(int)family], "Router exposed inactive propulsion nodes");
    Check(nodes[0].Inputs.Count==(family==PropulsionFamily.Vsp?6:family==PropulsionFamily.Azi?4:3), "Grouped inputs missing");
    Check(nodes[0].Outputs.Count==(family==PropulsionFamily.Vsp?6:4), "Grouped outputs missing");
}
Check(!groupedRouter.Graph.ContainsEndpoint("VSP1.IN1") && !groupedRouter.Graph.ContainsEndpoint("AZI1.X_IN") && groupedRouter.Graph.ContainsEndpoint("OMNI1.SURGE_IN"), "Router endpoint picker did not follow active family");
(int Src,int Dst)[] routePreset=[(1,161),(2,162),(3,163),(161,1),(171,2),(121,3),(131,4)];
groupedRouter.AcceptVehicleSnapshot(Enumerable.Range(1,32).SelectMany(slot=>new[]{Parameter($"RT{slot}_SRC",slot<=routePreset.Length?routePreset[slot-1].Src:0),Parameter($"RT{slot}_DST",slot<=routePreset.Length?routePreset[slot-1].Dst:0)}).ToArray());
groupedRouter.SetPhysicalPwmCount(4);
Check(groupedRouter.OmniRouteReadiness(true).Contains("3 RC / 4 PWM"), "Complete OMNI group not recognized");
Check(groupedRouter.ConfirmedOmniOutputs(0).SequenceEqual(new[]{"PWM1"}), "Confirmed OMNI route missing");
groupedRouter.Routes[1].Source="RC1";
Check(groupedRouter.OmniRouteReadiness(false).Contains("distinct RC"), "Duplicate RC axes accepted");
Check(groupedRouter.OmniRouteReadiness(true).Contains("3 RC / 4 PWM"), "Draft route contaminated confirmed readiness");
groupedRouter.Routes[1].Source="RC2";
groupedRouter.SetOmniRoutingState(true,false,PropulsionFamily.Vsp);
Check(groupedRouter.Routes[0].Destination=="OMNI1.SURGE_IN" && groupedRouter.Routes[0].Status=="Dormant", "Hidden OMNI route was lost or marked invalid");
groupedRouter.SetOmniRoutingState(true,true,PropulsionFamily.Omni);
Check(groupedRouter.Routes[0].Destination=="OMNI1.SURGE_IN" && groupedRouter.Graph.Connections.Count==7, "Restored OMNI group lost stored routes");
var commandDraft=OmniGeometry.Barge();
Check(OmniGeometry.Command(commandDraft,0,1750)==.5 && OmniGeometry.Command(commandDraft,0,null) is null,"OMNI command normalization/freshness");
commandDraft["OMNI1_SIGN"]=-1;
Check(OmniGeometry.Command(commandDraft,0,1750)==-.5,"OMNI polarity normalization");
Check(OmniGeometry.FromCanvas(new Point(200.9,150.9),new Point(200,150),100)==(-.01,.01), "OMNI drag snap must be one centimetre");
var valid = new TimedActionSettings(1, 1500, 1700, 1000, 1);
valid.Validate();
(valid with { Pwm = 32, DurationMs = 60000, Start = 2 }).Validate();
(valid with { Pwm = 0, Start = 0 }).Validate();
foreach (var settings in new[] { valid with { Pwm = 0 }, valid with { Pwm = 33 }, valid with { Idle = 999 },
             valid with { Value = 2001 }, valid with { DurationMs = 99 }, valid with { DurationMs = 60001 }, valid with { Start = 3 } }) Invalid(settings);

var timedParameters = TimedActionSettings.ParameterNames.Zip(valid.Values, (name, value) => Parameter(name, value)).ToArray();
var timed = new TimedActionViewModel { CanEditConfiguration = () => true };
timed.AcceptSnapshot(timedParameters);
Check(timed.IsSupported && timed.CanSave && timed.Draft == valid, "Timed action discovery/readback");
timed.DurationMs = 2000;
timed.AcceptSnapshot(timedParameters);
Check(timed.IsDirty && timed.DurationMs == 2000, "Discovery overwrote timed-action edits");
var router = new RoutingViewModel();
router.AcceptVehicleSnapshot(Enumerable.Range(1, 32).SelectMany(slot => new[]
    { Parameter($"RT{slot}_SRC", 0), Parameter($"RT{slot}_DST", 0) }).ToArray());
router.SetPhysicalPwmCount(4);
timed.Router = () => router;
timed.Pwm = 2.0m;
router.Routes[0].Source = "RC6";
router.Routes[0].Destination = "PWM2";
Check(timed.OutputStatus == UiLanguage.ResourceText("SeqTimedOutputConflict"), "Timed output missed pending route conflict");
timed.Pwm = 5;
Check(timed.OutputStatus == UiLanguage.ResourceText("SeqTimedOutputUnknown"), "Timed output exceeded physical board capacity");
timed.CanEditConfiguration = () => false;
timed.Notify();
Check(!timed.CanSave && timed.CanRead, "Configuration lock must permit inspection only");
timed.Reset();
Check(!timed.IsSupported && !timed.CanSave, "Disconnect left timed controls active");
timed.AcceptSnapshot(timedParameters.Take(4).ToArray());
Check(!timed.IsSupported, "Partial/older firmware must not expose timed action");

// Keep function-name migration and draft persistence isolated from user settings.
var store = new ApplicationSettingsStore();
var settingsDirectory = Path.Combine(Path.GetTempPath(), "vektor-adaptation-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(settingsDirectory);
typeof(ApplicationSettingsStore).GetField("_filePath", BindingFlags.Instance | BindingFlags.NonPublic)!
    .SetValue(store, Path.Combine(settingsDirectory, "settings.json"));
// First launch opens Vessel; subsequent launches obey the configured startup rule.
Check(store.LoadStartupPage() == "LastUsed" && store.LoadMainTabKey() == "StartTab",
    "Fresh settings must open Vessel without overriding the startup rule");
store.SaveMainTabKey("RoutingTab");
Check(store.LoadStartupPage() == "LastUsed" && store.LoadMainTabKey() == "RoutingTab",
    "Last used startup must retain the user's most recent page");
store.SaveStartupPage("DpTab");
Check(store.LoadStartupPage() == "DpTab", "Explicit startup page must be preserved");
store.SaveStartupPage("LastUsed");
var functions = new FunctionsViewModel(store);
var functionParameters = new List<ReceivedParameter> { Parameter("VFN_TEL_HZ", 1) };
for (var lane = 1; lane <= 10; lane++)
    foreach (var (field, value) in new[] { ("ENABLE", 0), ("TYPE", 0), ("MODE", 0), ("LOW", 1700), ("HIGH", 2000) })
        functionParameters.Add(Parameter($"VFN{lane}_{field}", value));
var before = new FunctionConfiguration(1, 0, 0, 0, 1700, 2000);
var sequence = before with { Type = 8, Enable = 1 };
functions.AcceptSnapshot(functionParameters);
Check(!functions.SupportsStartSequence && functions.ConfigurationError(before, sequence) != null, "Old firmware allowed type 8");
functions.AcceptSnapshot(functionParameters.Concat(timedParameters));
Check(functions.SupportsStartSequence && functions.ConfigurationError(before, sequence) == null, "New firmware rejected type 8");
Check(functions.ConfigurationError(before, sequence with { Mode = 1 }) != null, "Type 8 allowed Toggle");
functions.Slots[0].Load(sequence);
Check(functions.Slots[0].Action == "StartSequence" && functions.Slots[0].IsConfigured, "Type 8 readback lost action identity");
Check(functions.Slots[0].TriggerChoices.Count == 1, "Start Sequence must offer only mode 0");
functions.ClearVehicle();
Check(!functions.SupportsStartSequence, "Disconnect retained type 8 capability");

Check(VspGovernorViewModel.ValidValue("VRPM_START_TMO", .1) && VspGovernorViewModel.ValidValue("VRPM_START_TMO", 60), "Timeout bounds");
Check(!VspGovernorViewModel.ValidValue("VRPM_START_TMO", .09) && !VspGovernorViewModel.ValidValue("VRPM_START_TMO", double.NaN), "Invalid timeout accepted");
var propulsion = new VspLiveParametersViewModel(() => false, (_, _) => throw new Exception("Unexpected hardware write"));
var governor = new VspGovernorViewModel(propulsion, () => true);
propulsion.AcceptSnapshot([Parameter("VRPM_START_MAX", 1200)]);
Check(!governor.Settings.Single(s => s.Name == "VRPM_START_TMO").IsAvailable, "Old firmware exposed timeout");
propulsion.AcceptSnapshot([Parameter("VRPM_START_MAX", 1200), Parameter("VRPM_START_TMO", 10)]);
Check(governor.Settings.Single(s => s.Name == "VRPM_START_TMO").Value == 10, "Timeout not discovered");

// v4 direct parameter roundtrip (including dynamic visibility and reserved hidden slots).
foreach (var caps in new[] { SequencerCapabilities.Light, SequencerCapabilities.Expanded, new SequencerCapabilities(1,16,8,16), new SequencerCapabilities(0,16,0,16) })
{
    var document = VektorSequencerProtocol.Empty();
    if (caps.LaneCount > 0)
    {
        document.Lanes[0].Enabled = true;
        document.Lanes[0].Independent = true;
        document.Lanes[0].Name = "Crane";
        document.Lanes[0].Blocks.Add(new SequenceBlock(SequenceBlockKind.Set, 1000, 0, 1700));
    }
    var parameters = VektorSequencerProtocol.ParameterValues(document, caps).ToDictionary(p => p.Key, p => int.Parse(p.Value));
    var roundtrip = VektorSequencerProtocol.FromParameters(parameters, caps);
    Check(roundtrip.Revision == 0 && roundtrip.Document.Lanes.Count == 16, "Revision is not a content hash");
    Check(!parameters.Keys.Any(k => k.EndsWith("_EDGE") || k.EndsWith("_LOW") || k.EndsWith("_HIGH")), "Removed trigger parameter leaked");
    Check(parameters.Count == 1 + caps.LaneCount * 10 + caps.TotalBlocks * 6, "Configured parameter count mismatch");
    if (caps.LaneCount > 0)
    {
        Check(roundtrip.Document.Lanes[0].Name == "Crane" && roundtrip.Document.Lanes[0].Blocks.Single().To == 1700, "Track parameter roundtrip");
        var canonical = VektorSequencerProtocol.Canonical(document, caps, new[] { 1 });
        Check(canonical.Lanes[0].Blocks.Single().Slot == 2, "Hidden block slot must not be overwritten");
    }
}
// Boot activation needs no RC switch, and disabled actions explain their prerequisites.
var sequencer = new SequencerViewModel(store);
try
{
    sequencer.SetConnection(true);
    sequencer.MayWrite = () => true;
    var caps = new SequencerCapabilities(1, 16, 8, 16);
    var snapshot = VektorSequencerProtocol.ParameterValues(VektorSequencerProtocol.Empty(), caps)
        .Select(p => Parameter(p.Key, int.Parse(p.Value))).Concat(new[] {
            Parameter("SEQ_VER", 4), Parameter("SEQ_LANES", 4), Parameter("SEQ_PER_LANE", 16),
            Parameter("SEQ_BLOCKS", 48), Parameter("SEQ_TYPES", 7), Parameter("SEQ_OUTPUTS", 3),
            Parameter("SEQ_TRACKS", 1), Parameter("SEQ_SLOTS", 8), Parameter("SEQ_ENABLE", 1)
        }).ToArray();
    sequencer.AcceptSnapshot(snapshot);
    Check(sequencer.ResizeBlockedReason == SequencerText.Get("DisableBeforeResize"), "Enabled playback capacity change lacks explanation");
    var lane = sequencer.Document.Lanes[0];
    lane.Enabled = lane.Independent = lane.Autostart = true;
    lane.Blocks.Add(new SequenceBlock(SequenceBlockKind.Wait, 1000));
    sequencer.SaveEdit();
    Check(sequencer.CanApply && !sequencer.HasRcStartTracks, "Boot-only draft incorrectly requires an RC switch");
    Check(sequencer.ResizeBlockedReason == SequencerText.Get("SaveBeforeResize"), "Dirty capacity change lacks explanation");
    Check(sequencer.CapacityChangeBlockedReason(1, 16) == "", "Active playback or dirty draft blocks pool growth");
    Check(sequencer.CapacityChangeBlockedReason(1, 4) == SequencerText.Get("SaveBeforeResize"), "Pool shrink bypasses dirty-draft protection");
    var capacityView = new SequencerView { DataContext = sequencer };
    typeof(SequencerView).GetMethod("BuildSetup", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(capacityView, [sequencer]);
    var capacitySlots = (NumericUpDown)typeof(SequencerView).GetField("_capacitySlots", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(capacityView)!;
    var capacityUpdate = (Button)typeof(SequencerView).GetField("_resizeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(capacityView)!;
    capacitySlots.Text = "16";
    Check(capacityUpdate.IsEnabled && (int)typeof(SequencerView).GetMethod("ReadEnteredNumber", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [capacitySlots, 8])! == 16,
        $"Typed block capacity did not enable Update: value={capacitySlots.Value}, text={capacitySlots.Text}");
    capacitySlots.Text = "4";
    Check(!capacityUpdate.IsEnabled, "Settings permits an unsafe dirty-draft capacity reduction");
    capacitySlots.Text = "999";
    Check(!capacityUpdate.IsEnabled, "Out-of-range typed capacity enabled Update");
    capacitySlots.Text = "invalid";
    Check(!capacityUpdate.IsEnabled, "Invalid typed capacity enabled Update");
    sequencer.ReceiveStatusText(new(4, "Seq stopped: loop gap 125 ms (limit 100 ms)"));
    Check(sequencer.FirmwareDiagnostic.Contains("125 ms"), "Firmware stop diagnostic is not visible in Sequencer");
    sequencer.ReceiveStatusText(new(6, "Unrelated status"));
    Check(sequencer.FirmwareDiagnostic.Contains("125 ms"), "Unrelated status replaced sequencer diagnostic");
    lane.Autostart = false;
    Check(sequencer.HasRcStartTracks, "RC-started track omitted from save guidance");
    sequencer.MayWrite = () => false;
    Check(!sequencer.CanApply && sequencer.ApplyBlockedReason == SequencerText.Get("UnlockToSave"), "Locked save lacks explanation");
    var stoppedFrame = new SequencerFrame(1, 1000, 1, 15, 0,
        [new SequencerLaneFrame(1500U | (1500U << 16), (1U << 16) | (1U << 19) | (5U << 21), 0, 0, 7)]);
    typeof(SequencerViewModel).GetField("_frame", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(sequencer, stoppedFrame);
    typeof(SequencerViewModel).GetField("_lastFrame", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(sequencer, System.Diagnostics.Stopwatch.GetTimestamp());
    Check(sequencer.PlaybackReadout(0).Contains(SequencerText.Get("StopReason5")) &&
        sequencer.PlaybackReadout(0).Contains(SequencerText.Get("Run") + " 7"), "Idle readout hides actual stop reason or run ID");
    Check(sequencer.DeviceDetails(0).Contains(SequencerText.Get("StopReason5")), "Tooltip and readout disagree about device stop reason");
    sequencer.MayWrite = () => true;
    sequencer.Document.RequestedTracks = 2;
    sequencer.Document.RequestedBlocks = 16;
    sequencer.SaveEdit();
    var pendingLane = sequencer.Document.Lanes[0];
    sequencer.SetConnection(true);
    sequencer.AcceptSnapshot(snapshot);
    Check(sequencer.Capabilities.LaneCount == 2 && sequencer.Capabilities.TotalBlocks == 16 && sequencer.CanApply &&
        ReferenceEquals(sequencer.Document.Lanes[0], pendingLane), "Reconnect lost draft capacity or read baseline using unsaved capacity");
    Check(store.LoadSequencerWorkspace() is { RequestedTracks: 2, RequestedBlocks: 16 }, "Staged capacity was not persisted with the draft");
    for (var n = sequencer.Document.Lanes[0].Blocks.Count; n < 8; n++)
        sequencer.Document.Lanes[0].Blocks.Add(new(SequenceBlockKind.Wait, 1000));
    Check(sequencer.CanAdd(0), "Expanded draft still blocks adding a ninth block");
}
finally { sequencer.Dispose(); }
var localCapacityDraft = VektorSequencerProtocol.Empty();
localCapacityDraft.Lanes[0].Name = "Local edit";
localCapacityDraft.Lanes[0].Blocks.Add(new(SequenceBlockKind.Set, 1000, 0, 1600) { Slot = 1 });
var hiddenCapacitySettings = VektorSequencerProtocol.Empty();
hiddenCapacitySettings.Lanes[0].Blocks.Add(new(SequenceBlockKind.Set, 1000, 0, 1800) { Slot = 1 });
hiddenCapacitySettings.Lanes[0].Blocks.Add(new(SequenceBlockKind.Wait, 1000) { Slot = 9 });
hiddenCapacitySettings.Lanes[1].Name = "Hidden";
hiddenCapacitySettings.Lanes[1].Blocks.Add(new(SequenceBlockKind.Wait, 1000) { Slot = 10 });
var mergedCapacityDraft = SequencerViewModel.ExpandedCapacityDraft(localCapacityDraft, hiddenCapacitySettings,
    new(1, 16, 8, 16), new(2, 16, 16, 16));
Check(mergedCapacityDraft.Lanes[0].Name == "Local edit" && mergedCapacityDraft.Lanes[0].Blocks[0].To == 1600 &&
    mergedCapacityDraft.Lanes[0].Blocks[1].Slot == 9, "Capacity increase replaced local edits or lost restored hidden blocks");
Check(mergedCapacityDraft.Lanes[1].Name == "Hidden" && mergedCapacityDraft.Lanes[1].Blocks.Single().Slot == 10 &&
    localCapacityDraft.Lanes[0].Blocks.Count == 1, "Capacity merge lost hidden track settings or modified the source draft");
functions.AcceptSnapshot(functionParameters.Concat(timedParameters).Concat(new[] { Parameter("SEQ_VER",4), Parameter("SEQ_TRACKS",4) }));
Check(functions.Slots[0].ActionChoices.Any(c => c.Id == "SequenceShared") && functions.Slots[0].ActionChoices.Any(c => c.Id == "SequenceTrack4"), "v4 function choices missing");
Check(!functions.Slots[0].ActionChoices.Any(c => c.Id == "SequenceTrack5"), "Hidden track offered as new action");
var trackSwitch = before with { Type = 10, Enable = 1, Mode = 1, Low = 2000, High = 1000 };
Check(functions.ConfigurationError(before, trackSwitch) == null, "Switch mode and thresholds must be ignored");
functions.Slots[0].Load(trackSwitch);
Check(functions.Slots[0].IsSequenceSwitch && functions.Slots[0].SequenceTrack == 1 && !functions.Slots[0].HasEditableRange, "Track function readback identity");
functions.ClearVehicle();
var decoder = new SequencerFrameDecoder();
SequencerFrame? DecodeFrame(int count, int exposed, int state)
{
    var fields = new List<ReceivedNamedValueInt> { new(100,"VS_BEGIN",7), new(100,"VS_REV",42), new(100,"VS_STATE",state), new(100,"VS_SHARED",0) };
    for (var n = 1; n <= count; n++)
        foreach (var suffix in new[] { "OUT", "BLK", "TIME", "EL", "RUN" }) fields.Add(new(100,$"VSL{n:00}_{suffix}",0));
    fields.Add(new(100,"VS_END",7));
    SequencerFrame? frame = null;
    foreach (var field in fields) frame = decoder.Accept(field, exposed);
    return frame;
}
Check(DecodeFrame(0,4,0)?.Lanes.Length == 0, "Disabled frame must decode without tracks");
Check(DecodeFrame(1,1,1)?.Lanes.Length == 1, "Dynamic track frame must decode");
Check(DecodeFrame(1,2,1) == null, "Incomplete active frame accepted");

foreach (var language in new[] { "en", "de" })
{
    UiLanguage.Apply(language);
    var panel = new TimedActionView { DataContext = timed };
    ((Expander)panel.Content!).IsExpanded = true;
    panel.Measure(new Size(800, 400));
    var inputs = panel.GetLogicalDescendants().OfType<NumericUpDown>().ToArray();
    Check(inputs.Length == 4 && inputs[0].Value == timed.Pwm && inputs[3].Value == timed.DurationMs, "Timed-action numeric bindings");
    Check(panel.GetLogicalDescendants().OfType<ComboBox>().Single().SelectedIndex == timed.Start, "Timed-action start-mode binding");
    Check(UiLanguage.ResourceText("SeqTimedTitle") != "SeqTimedTitle", "Missing panel translation");
    Check(UiLanguage.Text("Startup timeout") != "Startup timeout" || language == "en", "Missing timeout translation");
}
// Check the actual card layout at desktop and narrow widths, including MFD styles.
Application.Current!.Styles.Add(new Avalonia.Themes.Simple.SimpleTheme());
Application.Current.Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://Vektor.Desktop/"))
{
    Source = new Uri("avares://Vektor.Desktop/Styles/MfdControls.axaml")
});
var tileView = new StartView
{
    DataContext = new
    {
        Settings = new { ShowVspPage = true, ShowCommissioningTool = true },
        Parameters = new { CanImport = true },
        Routing = new { Commissioning = new { HasSelectedVessel = false, OverallSummary = "" } }
    }
};
var tileWindow = new Window { Width = 900, Height = 450, Content = tileView };
tileWindow.Classes.Add("mfd");
tileWindow.Show();
Avalonia.Threading.Dispatcher.UIThread.RunJobs();
var tileButtons = new[] { "FromScratchTile", "VeloxApexTile", "EddaFloraTile" }
    .Select(name => tileView.FindControl<Button>(name)!).ToArray();
Check(tileButtons.All(tile => tile.Bounds.Width == 240 && tile.Bounds.Height == 126), "Vessel tiles must be compact equal-size cards");
Check(tileButtons.Skip(1).All(tile => tile.GetLogicalDescendants().OfType<Image>().Any(image => image.Height == 46)),
    "Named ship tiles must retain small vessel images");
Check(tileButtons.All(tile => tile.Bounds.Y == tileButtons[0].Bounds.Y), "Desktop vessel tiles should fit side by side");
Check(!tileView.FindControl<Border>("LayoutPanel")!.IsVisible, "Layout editor must be hidden until requested");
Check(!tileView.FindControl<Expander>("CommissioningDetails")!.IsExpanded, "Commissioning must start collapsed");
tileWindow.Width = 420;
Avalonia.Threading.Dispatcher.UIThread.RunJobs();
Check(tileButtons[1].Bounds.Y > tileButtons[0].Bounds.Y && tileButtons[2].Bounds.Y > tileButtons[1].Bounds.Y,
    "Narrow vessel cards must wrap without expanding");
Check(tileButtons.All(tile => tile.Bounds.Width == 240 && tile.Bounds.Height == 126), "Wrapped vessel cards changed size");
tileWindow.Close();

// Commissioning exposes staged route writes in place, with the Router's guards.
var routeFlow = new StartView { DataContext = new { Routing = router } };
var routeApply = routeFlow.FindControl<Button>("ApplyCommissioningRoutesButton")!;
Check(routeApply.IsVisible == router.HasModifiedRoutes && routeApply.IsEnabled == router.CanApply,
    "Commissioning Apply must reflect pending routes and Router validation");
router.SetEditingAllowed(false);
Check(!routeApply.IsEnabled, "Commissioning Apply must respect configuration lock");
router.SetEditingAllowed(true);

// Exercise the routed tile click with normal inherited bindings. Assigning the
// Parameters page DataContext directly bypasses hidden-tab initialization.
foreach (var tileName in new[] { "VeloxApexTile", "EddaFloraTile" })
{
    var clickParameters = new ParametersViewModel();
    var clickShell = new MainView
    {
        DataContext = new
        {
            Parameters = clickParameters,
            Settings = new { ShowVspPage = true, ShowCommissioningTool = false }
        }
    };
    var clickTabs = clickShell.FindControl<TabControl>("MainTabs")!;
    clickTabs.SelectedItem = clickShell.FindControl<TabItem>("StartTab");
    var clickWindow = new Window { Width = 900, Height = 600, Content = clickShell };
    clickWindow.Show();
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    var clickPage = clickShell.FindControl<ParametersView>("ParametersPage")!;
    var clickTile = clickShell.FindControl<StartView>("StartPage")!.FindControl<Button>(tileName)!;
    var beforeContext = clickPage.DataContext;
    clickTile.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    var clickOverlay = clickPage.FindControl<Grid>("ParameterImportOverlay")!;
    var clickDeadline = DateTime.UtcNow.AddSeconds(5);
    while (!clickOverlay.IsVisible && DateTime.UtcNow < clickDeadline)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Thread.Sleep(1);
    }
    Check(clickOverlay.IsVisible,
        $"{tileName}: actual tile click did nothing (before context={beforeContext?.GetType().Name ?? "null"}, after={clickPage.DataContext?.GetType().Name ?? "null"}, command={clickTile.CommandParameter ?? "null"}, enabled={clickTile.IsEnabled})");
    Check(clickTabs.SelectedItem == clickShell.FindControl<TabItem>("StartTab"), "Tile click navigated away from commissioning");
    Check(clickOverlay.Parent == clickShell.FindControl<Grid>("ShipPresetOverlayHost"), "Preset popup is not hosted over commissioning");
    clickPage.FindControl<Button>("ParameterImportCancelButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    clickWindow.Close();
}

// Review a ship through the shell, not just its parser: manually loaded shell
// XAML must resolve its Parameters child before opening the comparison overlay.
foreach (var presetId in new[] { "velox-apex", "edda-flora" })
{
var presetShell = new MainView();
var presetPage = presetShell.FindControl<ParametersView>("ParametersPage")!;
Check(presetPage is not null, "Ship review Parameters page not found in shell namescope");
var presetParameters = new ParametersViewModel { CanEdit = true };
presetParameters.CompleteDownload([Parameter("VSP_CONF", 0), Parameter("VNAV_VSP1_X", 0), Parameter("THR_BOW_DST", 0)]);
var presetWrites = 0;
presetParameters.WriteRequested = (_, _) =>
{
    presetWrites++;
    throw new Exception("Preset review must not write before Apply");
};
presetPage!.DataContext = presetParameters;
var presetTab = presetShell.FindControl<TabItem>("ParametersTab")!;
presetTab.IsVisible = false;
var originalTab = presetShell.FindControl<TabControl>("MainTabs")!.SelectedItem;
var presetReview = presetShell.ReviewShipPresetAsync(presetId);
var presetOverlay = presetPage.FindControl<Grid>("ParameterImportOverlay")!;
var presetDeadline = DateTime.UtcNow.AddSeconds(5);
while (!presetOverlay.IsVisible && !presetReview.IsCompleted && DateTime.UtcNow < presetDeadline)
{
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    Thread.Sleep(1);
}
if (presetReview.IsFaulted) presetReview.GetAwaiter().GetResult();
Check(presetOverlay.IsVisible, "Ship review did not open its comparison overlay");
Check(!presetTab.IsVisible && presetShell.FindControl<TabControl>("MainTabs")!.SelectedItem == originalTab,
    "Ship review must leave navigation unchanged");
var comparisonRows = presetPage.FindControl<DataGrid>("ParameterImportCompareGrid")!.ItemsSource.Cast<object>().ToArray();
Check(comparisonRows.Length == (presetId == "edda-flora" ? 74 : 62),
    "Ship review must show the entire preset");
Check(comparisonRows.Count(row => (bool)row.GetType().GetProperty("Apply")!.GetValue(row)!) == (presetId == "edda-flora" ? 3 : 2),
    "Only validated changes should start checked");
string PresetFileValue(string name)
{
    var row = comparisonRows.Single(item => (string)item.GetType().GetProperty("Name")!.GetValue(item)! == name);
    return (string)row.GetType().GetProperty("FileValue")!.GetValue(row)!;
}
Check(PresetFileValue("VSP_CONF") == (presetId == "edda-flora" ? "1" : "2"), "Wrong ship layout in review");
Check(PresetFileValue("VNAV_VSP1_X") == (presetId == "edda-flora" ? "-0.5" : "0.091"), "Wrong ship geometry in review");
if (presetId == "edda-flora") Check(PresetFileValue("THR_BOW_DST") == "40", "Bow distance must be in centimetres");
Check(presetWrites == 0, "Opening ship review wrote parameters");
presetPage.FindControl<Button>("ParameterImportCancelButton")!.RaiseEvent(
    new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
while (!presetReview.IsCompleted && DateTime.UtcNow < presetDeadline)
{
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    Thread.Sleep(1);
}
Check(presetReview.IsCompleted, "Cancel left ship review pending");
presetReview.GetAwaiter().GetResult();
Check(!presetOverlay.IsVisible && presetWrites == 0, "Cancel wrote parameters or left review visible");

void CheckReadOnlyPreview(ParametersViewModel scenario, string state)
{
    presetPage.DataContext = scenario;
    var review = presetShell.ReviewShipPresetAsync(presetId);
    var deadline = DateTime.UtcNow.AddSeconds(5);
    while (!presetOverlay.IsVisible && !review.IsCompleted && DateTime.UtcNow < deadline)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Thread.Sleep(1);
    }
    if (review.IsFaulted) review.GetAwaiter().GetResult();
    Check(presetOverlay.IsVisible, $"{state}: clicking a preset gave no feedback");
    Check(!presetPage.FindControl<Button>("ParameterImportApplyButton")!.IsEnabled, $"{state}: Apply should be disabled");
    Check(presetPage.FindControl<TextBlock>("ParameterImportOverlayTitle")!.Text!.Contains(
        presetId == "edda-flora" ? "Edda Flora" : "VELOX / APEX"), $"{state}: preview did not identify the ship");
    presetPage.FindControl<Button>("ParameterImportCancelButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    while (!review.IsCompleted && DateTime.UtcNow < deadline)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Thread.Sleep(1);
    }
    Check(review.IsCompleted, $"{state}: Cancel left preview pending");
    review.GetAwaiter().GetResult();
    Check(presetWrites == 0, $"{state}: preview wrote parameters");
}
presetParameters.CanEdit = false;
CheckReadOnlyPreview(presetParameters, "Configuration locked");
CheckReadOnlyPreview(new ParametersViewModel(), "Disconnected");
using var presetStream = typeof(MainView).Assembly.GetManifestResourceStream($"Vektor.Desktop.Commissioning.Ships.{presetId}.param")!;
using var presetReader = new StreamReader(presetStream);
var matchingValues = presetReader.ReadToEnd().Split('\n').Select(line => line.Split('#')[0].Trim())
    .Where(line => line.Length > 0).Select(line => line.Split(',', 2))
    .Select(parts => Parameter(parts[0], double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture))).ToArray();
var matchingParameters = new ParametersViewModel { CanEdit = true };
matchingParameters.CompleteDownload(matchingValues);
CheckReadOnlyPreview(matchingParameters, "Already matches");

// Accept once through the same popup; only advertised changes may be written.
presetPage.DataContext = presetParameters;
presetParameters.CanEdit = true;
var acceptedWrites = new List<string>();
presetParameters.WriteRequested = (name, value) =>
{
    acceptedWrites.Add(name);
    return Task.FromResult(ParameterWriteResult.Ok(value, "Verified test write"));
};
var popupParent = presetOverlay.Parent;
var acceptedReview = presetShell.ReviewShipPresetAsync(presetId);
var acceptDeadline = DateTime.UtcNow.AddSeconds(5);
while (!presetOverlay.IsVisible && !acceptedReview.IsCompleted && DateTime.UtcNow < acceptDeadline)
{
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    Thread.Sleep(1);
}
Check(presetOverlay.IsVisible && acceptedWrites.Count == 0, "Preset wrote values before acceptance");
presetPage.FindControl<Button>("ParameterImportApplyButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
while (!acceptedReview.IsCompleted && DateTime.UtcNow < acceptDeadline)
{
    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    Thread.Sleep(1);
}
Check(acceptedReview.IsCompleted, "Accepted preset did not finish writing");
acceptedReview.GetAwaiter().GetResult();
Check(acceptedWrites.Count == (presetId == "edda-flora" ? 3 : 2) && acceptedWrites.Distinct().Count() == acceptedWrites.Count,
    "Preset acceptance must write each changed parameter once");
Check(presetShell.FindControl<TabControl>("MainTabs")!.SelectedItem == originalTab, "Applying preset switched pages");
Check(!presetShell.FindControl<Grid>("ShipPresetOverlayHost")!.IsVisible && presetOverlay.Parent == popupParent,
    "Preset popup did not restore its original host after acceptance");
}

checks += Task.Run(TimedActionDeviceChecks.RunAsync).WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
Console.WriteLine($"Passed {checks} firmware adaptation checks (headless UI, capabilities, drafts, validation, both sequence profiles and MAVLink save transactions).");
