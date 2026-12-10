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
checks += Task.Run(TimedActionDeviceChecks.RunAsync).WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
Console.WriteLine($"Passed {checks} firmware adaptation checks (headless UI, capabilities, drafts, validation, both sequence profiles and MAVLink save transactions).");
