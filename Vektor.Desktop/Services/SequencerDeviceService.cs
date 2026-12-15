using Vektor.Desktop.Models;

namespace Vektor.Desktop.Services;

internal sealed class SequencerDeviceService : IDisposable
{
    private readonly MavlinkConnection _connection;
    private readonly MavlinkParameterService _parameters;
    private readonly SemaphoreSlim _operation = new(1, 1);
    private readonly object _gate = new();
    private readonly SequencerFrameDecoder _decoder = new();
    private CancellationToken _operationSession;
    private int _lanes = 16;
    private SequencerFrame? _latest;
    public event Action<SequencerFrame>? FrameReceived;
    public SequencerDeviceService(MavlinkConnection connection, MavlinkParameterService parameters, Func<ushort> nextToken)
    {
        _connection = connection; _parameters = parameters;
        connection.NamedValueIntReceived += OnValue;
    }
    public void Reset(int lanes = 16)
    {
        lock (_gate) { _lanes = lanes; _latest = null; _decoder.Reset(); }
    }
    private void OnValue(ReceivedNamedValueInt value)
    {
        if (!_connection.IsVehicleSessionActive) return;
        SequencerFrame? frame;
        lock (_gate)
        {
            frame = _decoder.Accept(value, _lanes);
            if (frame != null && _latest != null && unchecked((int)(frame.Serial - _latest.Serial)) <= 0) frame = null;
            if (frame != null) _latest = frame;
        }
        if (frame != null) FrameReceived?.Invoke(frame);
    }
    private async Task EnterAsync()
    {
        var session = _connection.VehicleSessionToken;
        await _operation.WaitAsync(session);
        _operationSession = session;
    }
    private void Ensure(bool write)
    {
        _operationSession.ThrowIfCancellationRequested();
        if (!_connection.IsVehicleSessionActive) throw new InvalidOperationException("Vehicle disconnected.");
    }
    // Status arrives unsolicited; never send removed VSEQ commands.
    private async Task<SequencerFrame> StatusCoreAsync(Func<SequencerFrame, bool>? predicate = null)
    {
        lock (_gate) if (_latest is { } latest && (predicate == null || predicate(latest))) return latest;
        var completion = new TaskCompletionSource<SequencerFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Receive(SequencerFrame frame) { if (predicate == null || predicate(frame)) completion.TrySetResult(frame); }
        FrameReceived += Receive;
        try
        {
            lock (_gate) if (_latest is { } latest && (predicate == null || predicate(latest))) return latest;
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(8), _operationSession);
        }
        finally { FrameReceived -= Receive; }
    }
    public async Task<SequencerFrame> StatusAsync()
    {
        await EnterAsync();
        try { return await StatusCoreAsync(); } finally { _operation.Release(); }
    }
    public async Task ActivateAsync(bool enabled)
    {
        await EnterAsync();
        try
        {
            Ensure(true);
            if (!_parameters.TryGet("SEQ_ENABLE", out _)) await _parameters.ReadAsync("SEQ_ENABLE");
            Ensure(true);
            var value = await _parameters.WriteAsync("SEQ_ENABLE", enabled ? 1 : 0);
            if (value.Value != (enabled ? 1 : 0)) throw new IOException("Firmware rejected sequencer activation change.");
        }
        finally { _operation.Release(); }
    }
    private async Task<TimedActionSettings> ReadTimedActionCoreAsync()
    {
        var values = new int[5];
        for (var i = 0; i < values.Length; i++)
        {
            Ensure(false);
            var value = (await _parameters.ReadAsync(TimedActionSettings.ParameterNames[i])).Value;
            if (!double.IsFinite(value) || value != Math.Truncate(value) || value is < 0 or > 60000)
                throw new InvalidDataException("Invalid timed action parameter readback.");
            values[i] = (int)value;
        }
        return new(values[0], values[1], values[2], values[3], values[4]);
    }
    public async Task<TimedActionSettings> ReadTimedActionAsync()
    {
        await EnterAsync();
        try { return await ReadTimedActionCoreAsync(); }
        finally { _operation.Release(); }
    }
    public async Task<TimedActionSettings> SaveTimedActionAsync(TimedActionSettings desired, TimedActionSettings expected)
    {
        desired.Validate();
        await EnterAsync();
        var writing = false;
        try
        {
            if (await ReadTimedActionCoreAsync() != expected)
                throw new IOException("Timed action changed on the controller. Read again before saving.");
            // Prevent a function edge from starting partially updated settings.
            writing = true;
            await WriteValueAsync("SEQ_START", 0);
            for (var i = 0; i < 4; i++)
                await WriteValueAsync(TimedActionSettings.ParameterNames[i], desired.Values[i]);
            await WriteValueAsync("SEQ_START", desired.Start);
            var confirmed = await ReadTimedActionCoreAsync();
            if (confirmed != desired) throw new IOException("Timed action readback differs. Read again before operating.");
            return confirmed;
        }
        catch (Exception error) when (writing && error is not OperationCanceledException)
        {
            throw new IOException("Timed-action save failed; settings may be partially written. Read again before operating. " + error.Message, error);
        }
        finally { _operation.Release(); }
    }
    public async Task ResizeAsync(int tracks, int slots)
    {
        await EnterAsync();
        try
        {
            if ((await _parameters.ReadAsync("SEQ_ENABLE")).Value != 0)
                throw new IOException("Disable multitrack playback in Settings before changing capacity.");
            await WriteValueAsync("SEQ_TRACKS", tracks);
            await WriteValueAsync("SEQ_SLOTS", slots);
        }
        finally { _operation.Release(); }
    }
    private async Task<Dictionary<string, int>> ReadValuesAsync(SequencerCapabilities caps)
    {
        var keys = VektorSequencerProtocol.ParameterValues(VektorSequencerProtocol.Empty(), caps).Keys;
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            Ensure(false);
            var p = await _parameters.ReadAsync(key);
            if (!double.IsFinite(p.Value) || p.Value != Math.Truncate(p.Value) || p.Value is < 0 or > 16777215)
                throw new InvalidDataException($"Invalid sequencer parameter {key}.");
            result[key] = (int)p.Value;
        }
        return result;
    }
    private async Task CheckCapacityAsync(SequencerCapabilities caps)
    {
        if ((await _parameters.ReadAsync("SEQ_TRACKS")).Value != caps.LaneCount ||
            (await _parameters.ReadAsync("SEQ_SLOTS")).Value != caps.TotalBlocks)
            throw new IOException("Track or block capacity changed. Refresh parameters before editing.");
    }
    public async Task<(SequencerDocument Document, uint Revision)> ReadAsync(SequencerCapabilities caps, SequencerCapabilities? expectedCapacity = null)
    {
        await EnterAsync();
        try
        {
            await CheckCapacityAsync(expectedCapacity ?? caps);
            uint before; lock (_gate) before = _latest?.Revision ?? 0;
            var values = await ReadValuesAsync(caps);
            await CheckCapacityAsync(expectedCapacity ?? caps);
            uint after; lock (_gate) after = _latest?.Revision ?? 0;
            if (before != 0 && after != before) throw new IOException("Configuration changed during reading. Read again.");
            return (VektorSequencerProtocol.FromParameters(values, caps).Document, after);
        }
        finally { _operation.Release(); }
    }
    public async Task<(SequencerDocument Document, uint Revision)> SaveAsync(SequencerDocument document, SequencerCapabilities caps,
        IReadOnlyDictionary<string, string>? expected, SequencerCapabilities? expectedCapacity = null)
    {
        // Take an independent snapshot before any asynchronous operation; edits during a save remain local.
        var draft = VektorSequencerProtocol.Canonical(document, caps);
        var currentCapacity = expectedCapacity ?? caps;
        if (caps.LaneCount < currentCapacity.LaneCount || caps.TotalBlocks < currentCapacity.TotalBlocks)
            throw new InvalidOperationException("Save may expand capacity only; reduce capacity in Settings.");
        await EnterAsync();
        var writing = false;
        try
        {
            await CheckCapacityAsync(currentCapacity);
            var current = await ReadValuesAsync(caps);
            var baseline = VektorSequencerProtocol.ParameterValues(VektorSequencerProtocol.FromParameters(current, currentCapacity).Document, currentCapacity);
            if (expected == null || expected.Count != baseline.Count || baseline.Any(p => !expected.TryGetValue(p.Key, out var value) || value != p.Value))
                throw new IOException("Controller settings changed or have not been read. Read from device before saving.");
            var reserved = Enumerable.Range(1, caps.TotalBlocks).Where(i => current[$"SEQB_{i}_LANE"] > caps.LaneCount).ToArray();
            var canonical = VektorSequencerProtocol.Canonical(draft, caps, reserved);
            var desired = VektorSequencerProtocol.ParameterValues(canonical, caps)
                .ToDictionary(p => p.Key, p => int.Parse(p.Value, System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
            bool Skip(string key)
            {
                if (!key.StartsWith("SEQB_", StringComparison.Ordinal)) return false;
                var owner = key[..(key.LastIndexOf('_') + 1)] + "LANE";
                return current[owner] > caps.LaneCount || (desired[owner] == 0 && key != owner);
            }
            var changes = desired.Where(p => !Skip(p.Key) && current[p.Key] != p.Value).ToArray();
            var capacityChanged = caps.LaneCount != currentCapacity.LaneCount || caps.TotalBlocks != currentCapacity.TotalBlocks;
            if (changes.Length != 0 || capacityChanged)
            {
                // Stop physical runs before changing the parameter set. Restore only after verified readback.
                var enabled = (await _parameters.ReadAsync("SEQ_ENABLE")).Value == 1;
                writing = true;
                if (enabled) await WriteValueAsync("SEQ_ENABLE", 0);
                if (caps.LaneCount != currentCapacity.LaneCount) await WriteValueAsync("SEQ_TRACKS", caps.LaneCount);
                if (caps.TotalBlocks != currentCapacity.TotalBlocks) await WriteValueAsync("SEQ_SLOTS", caps.TotalBlocks);
                foreach (var pair in changes.OrderBy(p => p.Key.EndsWith("_LANE", StringComparison.Ordinal) ? 1 : 0))
                    await WriteValueAsync(pair.Key, pair.Value);
                var confirmed = await ReadValuesAsync(caps);
                await CheckCapacityAsync(caps);
                if (desired.Any(p => !Skip(p.Key) && confirmed[p.Key] != p.Value))
                    throw new IOException("Sequencer parameter readback differs.");
                if (enabled) await WriteValueAsync("SEQ_ENABLE", 1);
                // SEQ_ENABLE changes discovery. Parameter readback above is authoritative; a subsequent
                // telemetry frame may additionally confirm the new engine revision.

            }
            // Telemetry may be disabled; successful readback is independent of it.
            uint revision; lock (_gate) revision = changes.Length == 0 && !capacityChanged ? _latest?.Revision ?? 0 : 0;
            return (canonical, revision);
        }
        catch (Exception error) when (writing && error is not OperationCanceledException)
        {
            throw new IOException("Save interrupted. The multitrack sequencer may be disabled and parameters partially saved. Read again before enabling. " + error.Message, error);
        }
        finally { _operation.Release(); }
    }
    private async Task WriteValueAsync(string name, int value)
    {
        Ensure(true);
        if (!_parameters.TryGet(name, out _)) await _parameters.ReadAsync(name);
        Ensure(true);
        var confirmed = await _parameters.WriteAsync(name, value);
        if (confirmed.Value != value) throw new IOException($"Firmware rejected {name} = {value}.");
    }
    public void Dispose() { _connection.NamedValueIntReceived -= OnValue; }
}
