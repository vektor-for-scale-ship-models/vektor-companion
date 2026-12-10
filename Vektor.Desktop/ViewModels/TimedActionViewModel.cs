using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

internal sealed class TimedActionViewModel : ViewModelBase
{
    public TimedActionViewModel() => UiLanguage.Changed += (_, _) => Notify();
    private TimedActionSettings? _confirmed;
    private SequencerDeviceService? _device;
    private bool _supported, _busy, _dirty;
    private int _session, _editVersion;
    private decimal _pwm, _idle = 1500, _value = 1700, _duration = 1000;
    private int _start;
    private string _message = "";
    public Func<bool> CanEditConfiguration { get; set; } = () => false;
    public Func<RoutingViewModel?> Router { get; set; } = () => null;
    public bool IsSupported => _supported;
    public bool IsBusy => _busy;
    public bool IsDirty => _dirty;
    public bool CanRead => _supported && !_busy;
    public bool CanEdit => CanRead && CanEditConfiguration();
    public bool CanSave => CanEdit && _confirmed != null;
    public string Message => _message;
    public string OutputStatus => UiLanguage.ResourceText(OutputError() ?? "SeqTimedOutputFree");
    private string? OutputError()
    {
        var router = Router();
        if (Pwm < 1 || Pwm > 32 || router?.HasVehicleSnapshot != true ||
            router.PhysicalPwmCount is not int count || Pwm > count) return "SeqTimedOutputUnknown";
        return router.Routes.Any(row => row.Destination == $"PWM{(int)Pwm}" ||
            router.VehicleRouteCodes(row.Slot).Destination == (int)Pwm) ? "SeqTimedOutputConflict" : null;
    }
    public decimal Pwm { get => _pwm; set => Edit(ref _pwm, value, nameof(Pwm)); }
    public decimal Idle { get => _idle; set => Edit(ref _idle, value, nameof(Idle)); }
    public decimal Value { get => _value; set => Edit(ref _value, value, nameof(Value)); }
    public decimal DurationMs { get => _duration; set => Edit(ref _duration, value, nameof(DurationMs)); }
    public int Start { get => _start; set { if (SetField(ref _start, value)) Edited(); } }
    public TimedActionSettings Draft => new((int)Pwm, (int)Idle, (int)Value, (int)DurationMs, Start);
    internal void Attach(SequencerDeviceService device) => _device = device;
    private void Edit(ref decimal field, decimal value, string name)
    {
        if (SetField(ref field, value, name)) Edited();
    }
    private void Edited() { _dirty = true; ++_editVersion; Notify(); }
    public void Notify()
    {
        foreach (var name in new[] { nameof(IsSupported), nameof(IsBusy), nameof(IsDirty), nameof(CanRead), nameof(CanEdit), nameof(CanSave), nameof(Message), nameof(OutputStatus) })
            OnPropertyChanged(name);
    }
    internal void Reset()
    {
        ++_session; _supported = _busy = false; _confirmed = null; _message = "";
        Notify();
    }
    internal void AcceptSnapshot(IReadOnlyList<ReceivedParameter> snapshot)
    {
        var values = snapshot.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        _supported = TimedActionSettings.ParameterNames.All(name => values.TryGetValue(name, out var value) &&
            double.IsFinite(value) && value == Math.Truncate(value) && value is >= 0 and <= 60000);
        if (_supported)
        {
            var n = TimedActionSettings.ParameterNames.Select(name => (int)values[name]).ToArray();
            // A discovery refresh must not silently rebase a dirty draft onto
            // another editor's changes. Explicit Read establishes a new base.
            if (!_dirty || _confirmed == null) _confirmed = new(n[0], n[1], n[2], n[3], n[4]);
            if (!_dirty) Load(_confirmed);
        }
        Notify();
    }
    private void Load(TimedActionSettings settings)
    {
        _pwm = settings.Pwm; _idle = settings.Idle; _value = settings.Value;
        _duration = settings.DurationMs; _start = settings.Start; _dirty = false;
        foreach (var name in new[] { nameof(Pwm), nameof(Idle), nameof(Value), nameof(DurationMs), nameof(Start) }) OnPropertyChanged(name);
    }
    public Task ReadAsync() => RunAsync(async () =>
    {
        var session = _session; var version = _editVersion;
        var settings = await _device!.ReadTimedActionAsync();
        if (session != _session) return;
        _confirmed = settings;
        if (version == _editVersion) Load(settings);
        _message = UiLanguage.ResourceText("SeqTimedRead");
    });
    public Task SaveAsync()
    {
        if (!CanSave) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            if (!CanEditConfiguration()) throw new InvalidOperationException(UiLanguage.ResourceText("SeqTimedLocked"));
            var desired = Draft; desired.Validate();
            if (new[] { Pwm, Idle, Value, DurationMs }.Any(n => n != decimal.Truncate(n)))
                throw new InvalidDataException(UiLanguage.ResourceText("SeqTimedIntegers"));
            if (desired.Start != 0 && OutputError() is { } outputError)
                throw new InvalidOperationException(UiLanguage.ResourceText(outputError));
            var session = _session; var version = _editVersion;
            var settings = await _device!.SaveTimedActionAsync(desired, _confirmed!);
            if (session != _session) return;
            _confirmed = settings;
            if (version == _editVersion) Load(settings);
            _message = UiLanguage.ResourceText("SeqTimedSaved");
        });
    }
    private async Task RunAsync(Func<Task> action)
    {
        if (!CanRead || _device == null) return;
        var session = _session;
        _busy = true; _message = ""; Notify();
        try { await action(); }
        catch (Exception error) { if (session == _session) _message = error.Message; }
        finally { if (session == _session) { _busy = false; Notify(); } }
    }
}
