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

foreach (var caps in new[] { SequencerCapabilities.Light, SequencerCapabilities.Expanded })
{
    var document = VektorSequencerProtocol.Empty();
    var encoded = VektorSequencerProtocol.Encode(document, caps, 0);
    var decoded = VektorSequencerProtocol.Decode(encoded, caps).Document;
    var parameters = VektorSequencerProtocol.ParameterValues(decoded, caps).ToDictionary(p => p.Key, p => int.Parse(p.Value));
    var roundtrip = VektorSequencerProtocol.FromParameters(parameters, caps);
    Check(roundtrip.Revision != 0 && roundtrip.Document.Lanes.Count >= caps.LaneCount, "Sequencer profile parameter roundtrip");
}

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
