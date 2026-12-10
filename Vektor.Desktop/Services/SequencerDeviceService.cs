using Vektor.Desktop.Models;

namespace Vektor.Desktop.Services;

internal sealed class SequencerDeviceService : IDisposable
{
    private readonly MavlinkConnection _connection;
    private readonly MavlinkParameterService _parameters;
    private readonly Func<ushort> _nextToken;
    private readonly SemaphoreSlim _operation = new(1, 1);
    private readonly object _gate = new();
    private readonly SequencerFrameDecoder _decoder = new();
    private CancellationToken _operationSession;
    private int _lanes = 16;
    private SequencerFrame? _latest;
    public event Action<SequencerFrame>? FrameReceived;
    public SequencerDeviceService(MavlinkConnection connection, MavlinkParameterService parameters, Func<ushort> nextToken)
    {
        _connection = connection; _parameters = parameters; _nextToken = nextToken;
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
    private async Task SendAsync(ushort command, int action, int target, uint revision, uint crc = 0, bool write = true)
    {
        Ensure(write);
        var token = _nextToken();
        var ack = await _connection.SendCommandLongAsync(command, action, target, revision & 65535, revision >> 16, token,
            crc & 65535, crc >> 16, TimeSpan.FromSeconds(12), retries: 2, returnOnInProgress: false);
        if (ack.Result != 0 || ack.ResultParam2 != 0)
        {
            string[] reasons = ["success", "locked", "busy", "stale revision or operation token", "invalid document", "unsupported", "storage error", "unavailable", "inhibited"];
            throw new IOException($"Sequencer: {(ack.ResultParam2 > 0 && ack.ResultParam2 < reasons.Length ? reasons[ack.ResultParam2] : $"command rejected (ACK {ack.Result}/{ack.ResultParam2})")}.");
        }
    }
    private async Task<SequencerFrame> StatusCoreAsync(Func<SequencerFrame, bool>? predicate = null)
    {
        // Install before sending: a complete response may precede the command ACK.
        var completion = new TaskCompletionSource<SequencerFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Receive(SequencerFrame frame) { if (predicate == null || predicate(frame)) completion.TrySetResult(frame); }
        FrameReceived += Receive;
        try
        {
            await SendAsync(VektorSequencerProtocol.ControlCommand, 8, 0, 0, write: false);
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(12), _operationSession);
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
    public async Task ControlAsync(int action, int lane, uint expectedRevision)
    {
        await EnterAsync();
        try
        {
            await SendAsync(VektorSequencerProtocol.ControlCommand, action, lane,
                action is 2 or 4 or 6 or 7 ? 0 : expectedRevision, write: action is not (2 or 4 or 6 or 7));
        }
        finally { _operation.Release(); }
    }
    private async Task<Dictionary<string, int>> ReadValuesAsync(SequencerCapabilities caps, uint revision)
    {
        // Connection discovery already downloaded these values. A matching content
        // revision proves the effective cached document is current; do not start
        // another global parameter download from inside a sequencer operation.
        var keys = VektorSequencerProtocol.ParameterValues(VektorSequencerProtocol.Empty(), caps).Keys.ToArray();
        var names = keys.ToHashSet(StringComparer.Ordinal);
        var cached = _parameters.Snapshot.Where(p => names.Contains(p.Name))
            .Where(p => double.IsFinite(p.Value) && p.Value == Math.Truncate(p.Value) && p.Value is >= 0 and <= 16777215)
            .ToDictionary(p => p.Name, p => (int)p.Value, StringComparer.Ordinal);
        if (keys.All(cached.ContainsKey))
        {
            try { if (VektorSequencerProtocol.FromParameters(cached, caps).Revision == revision) return cached; }
            catch (InvalidDataException) { }
            catch (OverflowException) { }
        }

        // A missing or stale cache needs only the sequencer fields, addressed by
        // name so disabled groups and unrelated parameter-list changes cannot block it.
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
    public async Task<(SequencerDocument Document, uint Revision)> ReadAsync(SequencerCapabilities caps)
    {
        await EnterAsync();
        try
        {
            var before = await StatusCoreAsync();
            var values = await ReadValuesAsync(caps, before.Revision);
            var result = VektorSequencerProtocol.FromParameters(values, caps);
            var after = await StatusCoreAsync(frame => frame.Revision == result.Revision);
            if (before.Revision != after.Revision || result.Revision != after.Revision || (after.State & 4) == 0)
                throw new IOException("Device configuration changed or is invalid. Read again; the local draft was preserved.");
            return result;
        }
        finally { _operation.Release(); }
    }
    public async Task<(SequencerDocument Document, uint Revision)> SaveAsync(SequencerDocument document, SequencerCapabilities caps)
    {
        var canonical = VektorSequencerProtocol.Decode(VektorSequencerProtocol.Encode(document, caps, 0), caps).Document;
        var desired = VektorSequencerProtocol.ParameterValues(canonical, caps)
            .ToDictionary(p => p.Key, p => int.Parse(p.Value, System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
        var revision = VektorSequencerProtocol.FromParameters(desired, caps).Revision;
        await EnterAsync();
        try
        {
            var newOwners = desired.Where(p => p.Key.StartsWith("SEQB_", StringComparison.Ordinal) && p.Key.EndsWith("_LANE", StringComparison.Ordinal) && p.Value != 0)
                .Where(p => !_parameters.TryGet(p.Key, out var current) || current.Value == 0)
                .Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var pair in desired)
            {
                Ensure(true);
                var block = pair.Key.StartsWith("SEQB_", StringComparison.Ordinal);
                var owner = block ? pair.Key[..(pair.Key.LastIndexOf('_') + 1)] + "LANE" : "";
                if (block && desired[owner] == 0 && !pair.Key.EndsWith("_LANE", StringComparison.Ordinal)) continue;
                // Initialize every field of a newly owned slot: dormant fields do
                // not participate in revisions and may have changed independently.
                var newBlock = block && newOwners.Contains(owner);
                if (newBlock || !_parameters.TryGet(pair.Key, out var current) || current.Value != pair.Value)
                    await WriteValueAsync(pair.Key, pair.Value);
            }
            // Parameter ACKs confirm individual writes; the engine must also accept
            // the complete effective document before the editor reports it saved.
            await StatusCoreAsync(frame => frame.Revision == revision && (frame.State & 4) != 0);
            return (canonical, revision);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            throw new IOException("Parameter save failed: " + error.Message, error);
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
