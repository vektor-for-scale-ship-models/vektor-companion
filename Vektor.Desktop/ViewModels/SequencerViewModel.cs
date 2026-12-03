using System.Diagnostics;
using Avalonia.Threading;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

internal enum SequenceLaneStatus { Disabled, Idle, Armed, Running, Complete }

internal sealed partial class SequencerViewModel
{
    public const int MinDuration = 100;
    public const int MaxDuration = 60_000;
    private readonly ApplicationSettingsStore _store;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Dictionary<int, Run> _independent = [];
    private readonly HashSet<int> _completed = [];
    private readonly Dictionary<int, double> _elapsed = [];
    private Run? _shared;

    private sealed record Run(long Start, int Duration, int[] Lanes);

    public SequencerViewModel(ApplicationSettingsStore store)
    {
        _store = store;
        var saved = store.LoadSequencerWorkspace();
        Document = saved is not null && IsValidDocument(saved) ? saved : VektorSequencerProtocol.Empty();
        IsDirty = Document.HasUnappliedChanges;
        RememberDraft();
        _timer.Tick += (_, _) => Tick();
    }

    public SequencerDocument Document { get; private set; }
    public SequencerCapabilities Capabilities => IsConnected ? _deviceCapabilities : Document.Expanded ? SequencerCapabilities.Expanded : SequencerCapabilities.Light;
    public bool[] Inputs { get; } = new bool[SequencerCapabilities.Expanded.InputCount];
    private bool _previewPowered;
    public bool Powered => IsConnected ? _frame is { } f && (f.State & 2) != 0 : _previewPowered;
    public bool SharedRunning => IsConnected ? _frame is { } f && ((f.State >> 8) & 7) == 3 : _shared is not null;
    public bool AnyRunning => IsConnected ? _frame?.Lanes.Any(l => l.State == 3) == true : SharedRunning || _independent.Count != 0;
    public bool IsRunning(int slot) => IsConnected ? LaneFrame(slot)?.State == 3 : _elapsed.ContainsKey(slot);
    public double? Elapsed(int slot) => IsConnected ? DocumentMatchesDevice && !TelemetryStale && LaneFrame(slot) is { State: 3 } f ? f.Elapsed : null : _elapsed.TryGetValue(slot, out var elapsed) ? elapsed : null;
    public bool IsAvailable(int slot) => slot >= 0 && slot < Capabilities.LaneCount && Document.Lanes[slot].Enabled;
    public int BlockCount => Document.Lanes.Take(Capabilities.LaneCount).Sum(lane => lane.Blocks.Count);
    public bool Fits => Document.Lanes.Sum(l => l.Blocks.Count) <= Capabilities.TotalBlocks &&
        !Document.Lanes.Skip(Capabilities.LaneCount).Any(l => l.Enabled || l.Autostart || l.Repeat || l.Blocks.Count > 0) &&
        Document.Lanes.Take(Capabilities.LaneCount).All(l => l.Blocks.Count <= Capabilities.BlocksPerLane);
    public bool CanRun(int slot) => IsAvailable(slot) && Fits
        && Document.Lanes[slot].Blocks.Count is > 0
        && Document.Lanes[slot].Blocks.Count <= Capabilities.BlocksPerLane;
    public bool CanAdd(int slot) => BlockCount < Capabilities.TotalBlocks
        && Document.Lanes[slot].Blocks.Count < Capabilities.BlocksPerLane;
    public bool CanStartShared => IsConnected ? IsSupported : !SharedRunning && SharedLanes().Any();
    public string LaneName(int slot) => string.IsNullOrWhiteSpace(Document.Lanes[slot].Name)
        ? $"{SequencerText.Get("Lane")} {slot + 1}"
        : Document.Lanes[slot].Name;
    public event Action? DocumentChanged;
    public event Action? PlaybackChanged;
    public event Action? FrameChanged;
    public event Action<int, bool>? InputChanged;

    public int Duration(int slot) => Document.Lanes[slot].Blocks.Sum(block => block.DurationMs);
    public SequenceLaneStatus Status(int slot)
    {
        if (IsConnected) return LaneFrame(slot) is { } frame && frame.State <= 4 ? (SequenceLaneStatus)frame.State : SequenceLaneStatus.Disabled;
        if (!IsAvailable(slot)) return SequenceLaneStatus.Disabled;
        if (IsRunning(slot)) return SequenceLaneStatus.Running;
        if (_completed.Contains(slot)) return SequenceLaneStatus.Complete;
        var lane = Document.Lanes[slot];
        return Powered && CanRun(slot) && (lane.Independent ? lane.Trigger : Document.SharedTrigger) is not null
            ? SequenceLaneStatus.Armed : SequenceLaneStatus.Idle;
    }

    public int Output(int slot)
    {
        if (IsConnected) return LaneFrame(slot)?.Logical ?? Document.Lanes[slot].IdleValue;
        var lane = Document.Lanes[slot];
        var value = lane.IdleValue;
        if (Elapsed(slot) is not { } time) return value;
        foreach (var block in lane.Blocks)
        {
            value = block.Kind switch
            {
                SequenceBlockKind.Set => block.To,
                SequenceBlockKind.Ramp => block.From + (int)Math.Round(
                    (block.To - block.From) * Math.Min(1, time / block.DurationMs), MidpointRounding.AwayFromZero),
                _ => value
            };
            if (time < block.DurationMs) break;
            time -= block.DurationMs;
        }
        return value;
    }

    public void SaveEdit()
    {
        ++_editVersion;
        _completed.Clear();
        IsDirty = true;
        Document.HasUnappliedChanges = true;
        _store.SaveSequencerWorkspace(Document);
        var previous = _draftValues;
        RememberDraft();
        var changes = _draftValues?.Where(p => previous == null || !previous.TryGetValue(p.Key, out var old) || old != p.Value).ToArray();
        if (changes is { Length: > 0 })
            Feedback?.Invoke($"{SequencerText.Get("DraftSaved")}\n{DescribeChanges(changes)}", AppNotificationSeverity.Info);
        DocumentChanged?.Invoke();
    }

    private Dictionary<string, string>? _draftValues;
    private void RememberDraft()
    {
        try { _draftValues = VektorSequencerProtocol.ParameterValues(Document, SequencerCapabilities.Expanded); }
        catch (InvalidDataException) { _draftValues = null; }
    }

    public void SetExpanded(bool expanded)
    {
        if (IsConnected || AnyRunning || Document.Expanded == expanded) return;
        Document.Expanded = expanded;
        SaveEdit();
    }

    public void SetPower(bool powered)
    {
        if (IsConnected)
        {
            _ = DeviceActionAsync(powered ? () => StartDeviceAsync(null, start: false) : () => _device!.ControlAsync(2, 0, 0)); return;
        }
        if (!Activated || Powered == powered) return;
        _previewPowered = powered;
        if (!powered)
        {
            _shared = null;
            _independent.Clear();
            _completed.Clear();
            _elapsed.Clear();
            _timer.Stop();
        }
        PlaybackChanged?.Invoke();
    }

    public void SetInput(int number, bool state)
    {
        if (IsConnected) return;
        if (number < 1 || number > Inputs.Length || Inputs[number - 1] == state) return;
        Inputs[number - 1] = state;
        InputChanged?.Invoke(number, state);
        if (!Powered) return;
        var edge = new SequenceTrigger(SequenceEventKind.Input, number, state);
        if (edge == Document.SharedTrigger) StartShared();
        for (var slot = 0; slot < Capabilities.LaneCount; slot++)
            if (Document.Lanes[slot].Independent && edge == Document.Lanes[slot].Trigger)
                StartLane(slot);
    }

    public void StartShared()
    {
        if (!CanStartShared) return;
        if (IsConnected) { _ = DeviceActionAsync(() => StartDeviceAsync(null)); return; }
        SetPower(true);
        _shared = CreateRun(SharedLanes().ToArray());
        RunStarted(_shared);
    }

    public void StartLane(int slot)
    {
        if (IsConnected)
        {
            if (!Document.Lanes[slot].Enabled) { Document.Lanes[slot].Enabled = true; SaveEdit(); }
            _ = DeviceActionAsync(() => StartDeviceAsync(slot)); return;
        }
        if (!Powered || !CanRun(slot) || !Document.Lanes[slot].Independent || IsRunning(slot)) return;
        var run = CreateRun([slot]);
        _independent.Add(slot, run);
        RunStarted(run);
    }

    public void StopShared()
    {
        if (IsConnected) { _ = DeviceActionAsync(() => _device!.ControlAsync(4, 0, Revision)); return; }
        if (_shared is not { } run) return;
        _shared = null;
        Finish(run, completed: false);
        RunStopped();
    }

    public void StopLane(int slot)
    {
        if (IsConnected) { _ = DeviceActionAsync(() => _device!.ControlAsync(6, slot + 1, Revision)); return; }
        if (!_independent.Remove(slot, out var run)) return;
        Finish(run, completed: false);
        RunStopped();
    }

    private IEnumerable<int> SharedLanes() => Enumerable.Range(0, Capabilities.LaneCount)
        .Where(slot => CanRun(slot) && !Document.Lanes[slot].Independent);

    private Run CreateRun(int[] slots) => new(Stopwatch.GetTimestamp(), slots.Max(Duration), slots);

    private void RunStarted(Run run)
    {
        foreach (var slot in run.Lanes)
        {
            _completed.Remove(slot);
            _elapsed[slot] = 0;
        }
        _timer.Start();
        PlaybackChanged?.Invoke();
    }

    private void Finish(Run run, bool completed)
    {
        foreach (var slot in run.Lanes)
        {
            _elapsed.Remove(slot);
            if (completed) _completed.Add(slot);
            else _completed.Remove(slot);
        }
    }

    private void RunStopped()
    {
        if (!AnyRunning) _timer.Stop();
        PlaybackChanged?.Invoke();
    }

    private void Tick()
    {
        if (IsConnected) return;
        var now = Stopwatch.GetTimestamp();
        var finished = false;
        if (_shared is { } shared && Advance(shared, now))
        {
            _shared = null;
            finished = true;
        }

        foreach (var pair in _independent.ToArray())
        {
            if (!Advance(pair.Value, now)) continue;
            _independent.Remove(pair.Key);
            finished = true;
        }
        if (finished) RunStopped();
        else FrameChanged?.Invoke();
    }

    private bool Advance(Run run, long now)
    {
        var elapsed = Stopwatch.GetElapsedTime(run.Start, now).TotalMilliseconds;
        if (elapsed >= run.Duration)
        {
            foreach (var slot in run.Lanes.Where(slot => !Document.Lanes[slot].Repeat))
            {
                _elapsed.Remove(slot); _completed.Add(slot);
            }
            if (!run.Lanes.Any(slot => Document.Lanes[slot].Repeat)) return true;
            elapsed %= run.Duration;
        }
        foreach (var slot in run.Lanes.Where(slot => !_completed.Contains(slot)))
            _elapsed[slot] = Math.Min(elapsed, Duration(slot));
        return false;
    }

    private static bool IsValidDocument(SequencerDocument document)
    {
        try { VektorSequencerProtocol.Validate(document, SequencerCapabilities.Expanded); return true; }
        catch { return false; }
    }
}
