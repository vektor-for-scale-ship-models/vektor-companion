using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using Vektor.Desktop.Services.Can;

namespace Vektor.Desktop.Services;

public readonly record struct DeviceHeartbeat(byte SystemId, byte ComponentId, int Version, DateTimeOffset ReceivedAt,
    byte Type, byte Autopilot, byte BaseMode, uint CustomMode, byte SystemStatus, byte MavlinkVersion);
public readonly record struct VehicleRebootEvidence(uint PreviousTimeBootMs, uint CurrentTimeBootMs);
public readonly record struct ReceivedParameter(string Name, double Value, float WireValue, ushort Count, ushort Index, byte Type, MavlinkParameterEncoding Encoding);
public readonly record struct ReceivedRawImu(long TimeUsec, short XAcc, short YAcc, short ZAcc, short XGyro, short YGyro, short ZGyro, short XMag, short YMag, short ZMag, byte SensorId, short? Temperature);
public readonly record struct ReceivedAttitude(uint TimeBootMs, float Roll, float Pitch, float Yaw, float RollSpeed, float PitchSpeed, float YawSpeed);
public readonly record struct ReceivedRcChannels(uint TimeBootMs, byte Count, ushort[] Channels, byte Rssi);
public readonly record struct ReceivedNamedValueString(uint TimeBootMs, string Name, string Value);
public readonly record struct ReceivedNamedValueFloat(uint TimeBootMs, string Name, float Value, byte? Sequence = null);
public readonly record struct ReceivedNamedValueInt(uint TimeBootMs, string Name, int Value);
public readonly record struct ReceivedServoOutputs(uint TimeUsec, byte Port, ushort[] Outputs)
{
    internal bool IsVehicleComponent { get; init; }
}
public readonly record struct ReceivedGpsRaw(
    long TimeUsec,
    int Lat,
    int Lon,
    int AltMm,
    ushort Eph,
    ushort Epv,
    ushort VelocityCms,
    ushort CogCdeg,
    byte FixType,
    byte Satellites,
    int? AltEllipsoidMm = null,
    uint? HorizontalAccuracyMm = null,
    uint? VerticalAccuracyMm = null,
    uint? VelocityAccuracyMmPerSec = null,
    uint? HeadingAccuracyDegE5 = null,
    ushort? YawCdeg = null);
public readonly record struct ReceivedGlobalPosition(
    uint TimeBootMs,
    int Lat,
    int Lon,
    int AltMm,
    int RelativeAltMm,
    short VxCms,
    short VyCms,
    short VzCms,
    ushort HeadingCdeg);
public readonly record struct ReceivedStatusText(byte Severity, string Text);
public readonly record struct ReceivedSystemStatus(uint Present, uint Enabled, uint Healthy, ushort Load, ushort VoltageMv, short CurrentCentiAmp, sbyte BatteryRemaining, ushort DropRate, ushort CommErrors);
public readonly record struct ReceivedAutopilotVersion(ulong Capabilities, ulong Uid, uint FlightSoftware, uint MiddlewareSoftware, uint OsSoftware, uint BoardVersion, ushort VendorId, ushort ProductId);
public readonly record struct ReceivedEkfStatusReport(ushort Flags, float VelocityVariance, float PositionHorizontalVariance, float PositionVerticalVariance, float CompassVariance, float TerrainAltitudeVariance, float? AirspeedVariance);
public readonly record struct ReceivedEstimatorStatus(ulong TimeUsec, ushort Flags, float VelocityRatio, float PositionHorizontalRatio, float PositionVerticalRatio, float MagnetometerRatio, float HeightAboveGroundRatio, float TrueAirspeedRatio, float PositionHorizontalAccuracy, float PositionVerticalAccuracy);
public readonly record struct ReceivedCommandAck(ushort Command, byte Result, byte Progress, int ResultParam2, byte TargetSystem, byte TargetComponent);
public readonly record struct ReceivedCommandLong(ushort Command, float Param1, float Param2, float Param3, float Param4, float Param5, float Param6, float Param7, byte TargetSystem, byte TargetComponent, byte Confirmation);
public readonly record struct ReceivedMagCalProgress(byte CompassId, byte CalMask, byte CalStatus, byte Attempt, byte CompletionPercent, byte[] CompletionMask, float DirectionX, float DirectionY, float DirectionZ);
public readonly record struct ReceivedMagCalReport(byte CompassId, byte CalMask, byte CalStatus, bool Autosaved, float Fitness, float OffsetX, float OffsetY, float OffsetZ, float? OrientationConfidence, byte? OldOrientation, byte? NewOrientation, float? ScaleFactor);

public readonly record struct ReceivedFileTransferProtocol(
    byte SourceSystem, byte SourceComponent, byte TargetNetwork, byte TargetSystem, byte TargetComponent, byte[] Payload);

public sealed record HardwareTelemetryRequestSummary(
    int Accepted,
    IReadOnlyList<string> Rejected,
    IReadOnlyList<string> TimedOut)
{
    public string Display
    {
        get
        {
            var parts = new List<string> { $"{Accepted} commands accepted" };
            if (Rejected.Count > 0) parts.Add($"rejected: {string.Join(", ", Rejected)}");
            if (TimedOut.Count > 0) parts.Add($"ACK timeout: {string.Join(", ", TimedOut)}");
            return string.Join(" · ", parts);
        }
    }
}

public sealed record LinkStatisticsSnapshot(
    double RxPacketsPerSecond,
    double TxPacketsPerSecond,
    double RxBytesPerSecond,
    double TxBytesPerSecond,
    long RxPacketsTotal,
    long TxPacketsTotal,
    long CrcErrors,
    long SequenceGaps,
    double EstimatedLossPercent,
    IReadOnlyDictionary<int, double> MessageRates)
{
    public double MessageRate(int messageId) => MessageRates.TryGetValue(messageId, out var rate) ? rate : 0.0;
}

public sealed class MavlinkConnection : IAsyncDisposable
{
    private const byte MavAutopilotArduPilotMega = 3;
    private const byte MavAutopilotPx4 = 12;
    private const ulong CapabilityParamEncodeBytewise = 16;
    private const ulong CapabilityParamEncodeCCast = 131072;
    private const byte MavResultAccepted = 0;
    private const byte MavResultInProgress = 5;

    private readonly MavlinkCodec _codec = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ReceivedParameter>> _parameterWaiters = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (byte Type, MavlinkParameterEncoding Encoding)> _parameterMetadata = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<ushort, Channel<ReceivedCommandAck>> _commandWaiters = new();
    private readonly object _statsGate = new();
    private readonly object _vehicleSessionGate = new();
    private readonly Stopwatch _statsClock = Stopwatch.StartNew();
    private readonly Dictionary<(byte SystemId, byte ComponentId), byte> _lastSequences = new();
    private readonly Dictionary<int, long> _messageTotals = new();
    private readonly Dictionary<int, long> _messagePrevious = new();
    private readonly Dictionary<int, double> _messageRates = new();

    private CancellationTokenSource? _stop;
    private CancellationTokenSource? _vehicleSession;
    private volatile bool _vehicleSessionActive;
    private uint? _lastAttitudeBootMs;
    private Stream? _serial;
    private UdpClient? _udp;
    private IPEndPoint? _peer;
    private Task? _reader;
    private Task? _sender;
    private DeviceHeartbeat? _target;
    private long _lastHeartbeatUtcTicks;
    private MavlinkParameterEncoding _parameterEncoding = MavlinkParameterEncoding.CStyleCast;
    private ulong _autopilotCapabilities;
    private TaskCompletionSource<ReceivedAutopilotVersion>? _autopilotVersionWaiter;

    private long _rxPacketsTotal;
    private long _txPacketsTotal;
    private long _rxBytesTotal;
    private long _txBytesTotal;
    private long _sequenceGapsTotal;
    private long _crcBaseline;
    private long _lastCrcErrors;
    private long _sampleRxPackets;
    private long _sampleTxPackets;
    private long _sampleRxBytes;
    private long _sampleTxBytes;
    private long _sampleSequenceGaps;
    private double _lastStatsSeconds;
    private double _rxPacketsPerSecond;
    private double _txPacketsPerSecond;
    private double _rxBytesPerSecond;
    private double _txBytesPerSecond;
    private double _estimatedLossPercent;

    public event Action<DeviceHeartbeat>? HeartbeatReceived;
    public event Action<IncomingMavlinkPacket>? PacketReceived;
    public event Action<CanFrame>? CanFrameReceived;
    public event Action<ReceivedParameter>? ParameterReceived;
    public event Action<ReceivedRawImu>? RawImuReceived;
    public event Action<ReceivedAttitude>? AttitudeReceived;
    public event Action<ReceivedRcChannels>? RcChannelsReceived;
    public event Action<ReceivedNamedValueString>? NamedValueStringReceived;
    public event Action<ReceivedNamedValueFloat>? NamedValueFloatReceived;
    public event Action<ReceivedNamedValueInt>? NamedValueIntReceived;
    public event Action<ReceivedServoOutputs>? ServoOutputsReceived;
    public event Action<ReceivedGpsRaw>? GpsRawReceived;
    public event Action<ReceivedGlobalPosition>? GlobalPositionReceived;
    public event Action<ReceivedStatusText>? StatusTextReceived;
    public event Action<ReceivedSystemStatus>? SystemStatusReceived;
    public event Action<ReceivedAutopilotVersion>? AutopilotVersionReceived;
    public event Action<ReceivedEkfStatusReport>? EkfStatusReportReceived;
    public event Action<ReceivedEstimatorStatus>? EstimatorStatusReceived;
    public event Action<ReceivedCommandAck>? CommandAcknowledged;
    public event Action<ReceivedCommandLong>? CommandLongReceived;
    public event Action<ReceivedMagCalProgress>? MagCalProgressReceived;
    public event Action<ReceivedMagCalReport>? MagCalReportReceived;
    public event Action<ReceivedFileTransferProtocol>? FileTransferProtocolReceived;
    public event Action<VehicleRebootEvidence>? VehicleRebootDetected;
    public event Action<string>? ConnectionEnded;

    public bool IsOpen => _stop is not null;
    public bool CanSendVirtualRc => IsOpen && _vehicleSessionActive && _target is { Version: >= 2 };
    public bool IsVehicleSessionActive => _vehicleSessionActive;
    public DeviceHeartbeat? SelectedVehicle => _target;
    // Published by the decoder before UI callbacks, including while the dispatcher
    // is busy. A delayed presentation update must not cause false heartbeat loss.
    public DateTimeOffset? LastHeartbeatReceivedAt
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastHeartbeatUtcTicks);
            return ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }
    internal CancellationToken VehicleSessionToken
    {
        get
        {
            lock (_vehicleSessionGate)
                return _vehicleSessionActive && _vehicleSession is not null
                    ? _vehicleSession.Token
                    : new CancellationToken(canceled: true);
        }
    }
    public MavlinkParameterEncoding ParameterEncoding => _parameterEncoding;
    public ulong AutopilotCapabilities => _autopilotCapabilities;
    public static IReadOnlyList<SerialEndpointInfo> AvailablePorts() => PlatformSerialPorts.GetPorts();

    public async Task ConnectAsync(string endpoint, int baud)
    {
        if (IsOpen) throw new InvalidOperationException("Already connected.");
        _target = null;
        Interlocked.Exchange(ref _lastHeartbeatUtcTicks, 0);
        _peer = null;
        _parameterEncoding = MavlinkParameterEncoding.CStyleCast;
        _autopilotCapabilities = 0;
        _parameterMetadata.Clear();
        ResetLinkStatistics();
        _stop = new CancellationTokenSource();
        lock (_vehicleSessionGate)
        {
            _vehicleSession?.Dispose();
            _vehicleSession = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            _vehicleSessionActive = false;
            _lastAttitudeBootMs = null;
        }
        try
        {
            if (endpoint.StartsWith("udp:", StringComparison.OrdinalIgnoreCase))
            {
                if (OperatingSystem.IsBrowser())
                    throw new PlatformNotSupportedException("Direct UDP is not available in Chrome. Select USB Serial.");
                if (!int.TryParse(endpoint.AsSpan(4), out var port) || port is < 1 or > 65535)
                    throw new ArgumentException("Use udp:<local port>, for example udp:14550.");
                _udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
                _reader = ReadUdpAsync(_stop.Token);
            }
            else
            {
                _serial = await PlatformSerialPorts.OpenAsync(endpoint, baud, _stop.Token).ConfigureAwait(false);
                _reader = ReadSerialAsync(_stop.Token);
            }
            _sender = SendHeartbeatsAsync(_stop.Token);
            return;
        }
        catch
        {
            _serial?.Dispose();
            _udp?.Dispose();
            _serial = null;
            _udp = null;
            lock (_vehicleSessionGate)
            {
                _vehicleSession?.Cancel();
                _vehicleSession?.Dispose();
                _vehicleSession = null;
                _vehicleSessionActive = false;
                _lastAttitudeBootMs = null;
            }
            _stop.Dispose();
            _stop = null;
            throw;
        }
    }

    /// <summary>
    /// Starts a new logical vehicle session without reopening the serial/UDP transport.
    /// All in-flight requests from the previous session are canceled first.
    /// </summary>
    public void BeginVehicleSession()
    {
        var stop = _stop ?? throw new InvalidOperationException("Transport is not connected.");
        CancellationTokenSource? previous;
        lock (_vehicleSessionGate)
        {
            previous = _vehicleSession;
            _vehicleSession = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            _vehicleSessionActive = true;
            _lastAttitudeBootMs = null;
        }

        CancelPendingVehicleOperations(previous);
        ResetVehicleSessionMetadata();
    }

    /// <summary>
    /// Cancels the current logical vehicle session while leaving the transport open.
    /// Heartbeats are still parsed so the same target can be reacquired cleanly.
    /// </summary>
    public void SuspendVehicleSession()
    {
        CancellationTokenSource? previous;
        lock (_vehicleSessionGate)
        {
            if (!_vehicleSessionActive && _vehicleSession is null) return;
            previous = _vehicleSession;
            _vehicleSession = _stop is { } stop
                ? CancellationTokenSource.CreateLinkedTokenSource(stop.Token)
                : null;
            _vehicleSessionActive = false;
            _lastAttitudeBootMs = null;
        }

        CancelPendingVehicleOperations(previous);
        ResetVehicleSessionMetadata();
    }

    private void CancelPendingVehicleOperations(CancellationTokenSource? previous)
    {
        try { previous?.Cancel(); } catch (ObjectDisposedException) { }

        foreach (var waiter in _parameterWaiters.Values) waiter.TrySetCanceled();
        _parameterWaiters.Clear();
        _commandWaiters.Clear();
        _autopilotVersionWaiter?.TrySetCanceled();
        _autopilotVersionWaiter = null;

        previous?.Dispose();
    }

    private void ResetVehicleSessionMetadata()
    {
        _autopilotCapabilities = 0;
        _parameterMetadata.Clear();
        if (_target is { } target)
        {
            _parameterEncoding = target.Autopilot switch
            {
                MavAutopilotArduPilotMega => MavlinkParameterEncoding.CStyleCast,
                MavAutopilotPx4 => MavlinkParameterEncoding.ByteWise,
                _ => MavlinkParameterEncoding.CStyleCast
            };
        }
        else
        {
            _parameterEncoding = MavlinkParameterEncoding.CStyleCast;
        }
    }

    public async Task RequestParametersAsync()
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        await SendAsync(_codec.RequestParameters(target.SystemId, target.ComponentId, target.Version), VehicleSessionToken);
    }

    public async Task<IReadOnlyList<ReceivedParameter>> DownloadParametersAsync(
        TimeSpan? timeout = null,
        int retries = 3,
        Action<int, int>? progress = null)
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();
        var totalTimeout = timeout ?? TimeSpan.FromSeconds(20);
        const int maxRestartsForChangingCount = 2;

        for (var restart = 0; restart <= maxRestartsForChangingCount; restart++)
        {
            var gate = new object();
            ReceivedParameter?[] byIndex = [];
            var receivedCount = 0;
            var indexByName = new Dictionary<string, ushort>(StringComparer.Ordinal);
            ushort expectedCount = 0;
            var layoutChanged = false;
            var lastProgress = Stopwatch.GetTimestamp();
            var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            void ReceiveParameter(ReceivedParameter parameter)
            {
                // PARAM_VALUE index 65535 is used by some stacks for non-list pseudo values/hashes.
                if (parameter.Index == ushort.MaxValue || parameter.Count == 0) return;
                lock (gate)
                {
                    if (expectedCount == 0)
                    {
                        expectedCount = parameter.Count;
                        byIndex = new ReceivedParameter?[expectedCount];
                        indexByName.EnsureCapacity(expectedCount);
                    }
                    else if (parameter.Count != expectedCount)
                    {
                        layoutChanged = true;
                        changed.TrySetResult(true);
                        return;
                    }

                    if (parameter.Index < expectedCount)
                    {
                        // A dynamic parameter table can theoretically change while retaining the
                        // same total count. Detect index/name remapping too, otherwise two epochs
                        // could be silently merged into one apparently complete snapshot.
                        if ((byIndex[parameter.Index] is { } priorAtIndex
                             && !string.Equals(priorAtIndex.Name, parameter.Name, StringComparison.Ordinal))
                            || (indexByName.TryGetValue(parameter.Name, out var priorIndex)
                                && priorIndex != parameter.Index))
                        {
                            layoutChanged = true;
                            changed.TrySetResult(true);
                            return;
                        }

                        var isNew = !byIndex[parameter.Index].HasValue;
                        byIndex[parameter.Index] = parameter;
                        indexByName[parameter.Name] = parameter.Index;
                        // An existing/repeated PARAM_VALUE is not download progress.
                        // Refreshing this timestamp on duplicates indefinitely postponed
                        // missing-index recovery on devices that publish live parameters.
                        if (isNew)
                        {
                            receivedCount++;
                            lastProgress = Stopwatch.GetTimestamp();
                        }
                        if (receivedCount == expectedCount) completed.TrySetResult(true);
                    }
                }
            }

            ParameterReceived += ReceiveParameter;
            try
            {
                await RequestParametersAsync();
                // Large dynamically enabled groups can take longer than the initial
                // timeout even on a healthy link. Allow unique parameters to extend
                // the transfer, while retaining a bounded overall duration and the
                // existing finite missing-index recovery passes. Duplicates do not
                // update lastProgress and therefore cannot keep a download alive.
                var hardDeadline = Stopwatch.GetTimestamp() + (long)(
                    Math.Max(300, totalTimeout.TotalSeconds) * Stopwatch.Frequency);
                var recoveryPass = 0;
                var lastReported = -1;
                var lastReportTime = 0L;

                while (Stopwatch.GetTimestamp() < hardDeadline)
                {
                    if (changed.Task.IsCompleted || layoutChanged) break;
                    if (completed.Task.IsCompleted)
                    {
                        lock (gate)
                        {
                            progress?.Invoke(receivedCount, expectedCount);
                            return byIndex.Select(parameter => parameter!.Value).ToArray();
                        }
                    }

                    ushort expected;
                    int received;
                    ushort[] missing = [];
                    double quietSeconds;
                    lock (gate)
                    {
                        expected = expectedCount;
                        received = receivedCount;
                        quietSeconds = (Stopwatch.GetTimestamp() - lastProgress) / (double)Stopwatch.Frequency;
                        // The hot path is O(1). Build a gap list only after streaming
                        // has stopped, not once per polling tick throughout the transfer.
                        if (expected > 0 && quietSeconds >= 0.75)
                            missing = Enumerable.Range(0, expected).Where(index => !byIndex[index].HasValue)
                                .Select(index => (ushort)index).ToArray();
                    }
                    var reportTime = Stopwatch.GetTimestamp();
                    if (received != lastReported && (lastReportTime == 0 ||
                        (reportTime - lastReportTime) / (double)Stopwatch.Frequency >= 0.1))
                    {
                        progress?.Invoke(received, expected);
                        lastReported = received; lastReportTime = reportTime;
                    }
                    if (quietSeconds >= totalTimeout.TotalSeconds) break;

                    // Some devices miss the initial PARAM_REQUEST_LIST entirely. Retry
                    // the list only while *no* count has arrived; never mix a second
                    // full stream with an already partially received table.
                    if (expected == 0 && quietSeconds >= 1.5 && recoveryPass < retries)
                    {
                        await RequestParametersAsync();
                        recoveryPass++;
                        lock (gate) lastProgress = Stopwatch.GetTimestamp();
                    }

                    // Let the initial list stream run without competing request traffic. Once it
                    // goes quiet, request only exact missing indices instead of restarting the list.
                    if (expected > 0 && missing.Length > 0 && quietSeconds >= 0.75)
                    {
                        if (recoveryPass >= retries) break;

                        // Cover the complete missing set on every recovery round. Pace requests
                        // in short bursts so a lossy serial/radio link is not flooded, but never
                        // starve higher missing indices behind an unresponsive low index.
                        for (var missingPosition = 0; missingPosition < missing.Length; missingPosition++)
                        {
                            var index = missing[missingPosition];
                            lock (gate)
                            {
                                if (layoutChanged) break;
                                if (byIndex[index].HasValue) continue;
                            }
                            await SendAsync(_codec.RequestParameterByIndex(target.SystemId, target.ComponentId, (short)index, target.Version), token);
                            // Batch requests: a tiny timer per index is often rounded
                            // up by Windows, making a thousand gaps take many seconds.
                            if ((missingPosition + 1) % 16 == 0) await Task.Delay(50, token);
                        }
                        recoveryPass++;
                        lock (gate) lastProgress = Stopwatch.GetTimestamp();
                    }

                    await Task.Delay(50, token);
                }

                if (layoutChanged)
                {
                    // Parameter groups can change dynamically. Never merge two different index/name
                    // layouts into one cache, even if the total param_count happens to be unchanged.
                    continue;
                }

                ushort finalExpected;
                ushort[] finalMissing;
                lock (gate)
                {
                    finalExpected = expectedCount;
                    finalMissing = finalExpected == 0
                        ? []
                        : Enumerable.Range(0, finalExpected).Where(index => !byIndex[index].HasValue)
                            .Select(index => (ushort)index).ToArray();
                }

                if (finalExpected == 0)
                    throw new TimeoutException("Parameter download timed out before the vehicle reported param_count.");

                var preview = string.Join(", ", finalMissing.Take(12));
                if (finalMissing.Length > 12) preview += ", …";
                throw new TimeoutException(
                    $"Parameter download incomplete: received {finalExpected - finalMissing.Length} / {finalExpected}. " +
                    $"Missing indices: {preview}.");
            }
            finally
            {
                ParameterReceived -= ReceiveParameter;
            }
        }

        throw new IOException("Vehicle parameter count changed repeatedly during synchronization.");
    }

    public async Task<ReceivedParameter> RequestParameterValueAsync(string name, TimeSpan? timeout = null, int retries = 2)
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        var wait = timeout ?? TimeSpan.FromMilliseconds(900);

        for (var attempt = 0; attempt <= retries; attempt++)
        {
            token.ThrowIfCancellationRequested();
            var waiter = new TaskCompletionSource<ReceivedParameter>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!_parameterWaiters.TryAdd(name, waiter))
                throw new InvalidOperationException($"Parameter {name} already has a pending request.");

            try
            {
                await SendAsync(_codec.RequestParameter(target.SystemId, target.ComponentId, name, target.Version), token);
                return await waiter.Task.WaitAsync(wait, token);
            }
            catch (TimeoutException) when (attempt < retries)
            {
                // Retry only this parameter, never the whole parameter set.
            }
            finally
            {
                TryRemoveExact(_parameterWaiters, name, waiter);
            }
        }

        throw new TimeoutException($"No PARAM_VALUE received for {name}.");
    }

    public async Task<ReceivedParameter> SetParameterValueAsync(
        string name,
        double value,
        byte? paramType = null,
        MavlinkParameterEncoding? paramEncoding = null,
        TimeSpan? timeout = null,
        int retries = 2)
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        byte type;
        MavlinkParameterEncoding encoding;
        if (paramType is { } explicitType)
        {
            type = explicitType;
            encoding = paramEncoding ?? _parameterEncoding;
        }
        else if (_parameterMetadata.TryGetValue(name, out var metadata))
        {
            type = metadata.Type;
            encoding = metadata.Encoding;
        }
        else
        {
            throw new InvalidOperationException($"Parameter type for {name} is unknown. Synchronize parameters before writing.");
        }
        var wireValue = MavlinkParameterCodec.Encode(value, type, encoding);
        var readbackWait = timeout ?? TimeSpan.FromMilliseconds(850);
        var acknowledgementWait = TimeSpan.FromMilliseconds(Math.Min(220, readbackWait.TotalMilliseconds));

        string? rejection = null;
        void ReceiveWriteStatus(ReceivedStatusText status)
        {
            const string prefix = "Sequencer parameter denied (";
            if (!status.Text.StartsWith(prefix, StringComparison.Ordinal)) return;
            var end = status.Text.IndexOf("): ", prefix.Length, StringComparison.Ordinal);
            if (end < 0 || !string.Equals(status.Text[(end + 3)..].Trim(), name, StringComparison.Ordinal)) return;
            var code = status.Text[prefix.Length..end];
            var reason = code switch
            {
                "1" => "locked: unlock vehicle configuration before editing",
                "2" => "busy: wait for the current device operation to finish",
                "4" => "invalid value: outside the sequencer parameter's allowed range, or a read-only capability",
                _ => $"rejected by firmware (reason {code})"
            };
            Volatile.Write(ref rejection, $"Sequencer {name}: {reason}.");
        }
        void CheckRejection()
        {
            if (Volatile.Read(ref rejection) is { } reason) throw new IOException(reason);
        }

        StatusTextReceived += ReceiveWriteStatus;
        try
        {
            for (var attempt = 0; attempt <= retries; attempt++)
            {
                token.ThrowIfCancellationRequested();
                ReceivedParameter? acknowledgement = null;
                var waiter = new TaskCompletionSource<ReceivedParameter>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (!_parameterWaiters.TryAdd(name, waiter))
                    throw new InvalidOperationException($"Parameter {name} already has a pending request.");

                try
                {
                    await SendAsync(_codec.SetParameter(target.SystemId, target.ComponentId, name, wireValue, type, target.Version), token);
                    try
                    {
                        acknowledgement = await waiter.Task.WaitAsync(acknowledgementWait, token);
                    }
                    catch (TimeoutException)
                    {
                        // ArduPilot commonly does not echo PARAM_VALUE after PARAM_SET.
                    }
                }
                finally
                {
                    TryRemoveExact(_parameterWaiters, name, waiter);
                }

                CheckRejection();
                if (acknowledgement is { } ack && MavlinkParameterCodec.Equivalent(ack.Value, value, type))
                    return ack;

                try
                {
                    var readback = await RequestParameterValueAsync(name, readbackWait, retries: 0);
                    CheckRejection();
                    if (readback.Type != type && readback.Type != 0)
                        throw new IOException($"{name} changed MAV_PARAM_TYPE from {MavlinkParameterCodec.TypeName(type)} to {MavlinkParameterCodec.TypeName(readback.Type)}.");
                    if (MavlinkParameterCodec.Equivalent(readback.Value, value, type)) return readback;
                }
                catch (TimeoutException) when (attempt < retries)
                {
                    // Retry complete write + explicit readback.
                }
                CheckRejection();
            }

            throw new IOException($"Vehicle did not confirm {name} = {value:G17} ({MavlinkParameterCodec.TypeName(type)}).");
        }
        finally
        {
            StatusTextReceived -= ReceiveWriteStatus;
        }
    }

    public async Task<ReceivedAutopilotVersion?> PrimeAutopilotCapabilitiesAsync()
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();
        var waiter = new TaskCompletionSource<ReceivedAutopilotVersion>(TaskCreationOptions.RunContinuationsAsynchronously);
        _autopilotVersionWaiter = waiter;
        try
        {
            try
            {
                var ack = await ExecuteCommandAsync(512,
                    (t, confirmation) => _codec.RequestMessage(t.SystemId, t.ComponentId, 148, t.Version, confirmation),
                    TimeSpan.FromMilliseconds(650), retries: 1);
                if (ack.Result != MavResultAccepted) return null;
            }
            catch (TimeoutException)
            {
                // Some older implementations emit the requested message but omit COMMAND_ACK.
                if (!waiter.Task.IsCompleted) return null;
            }

            try { return await waiter.Task.WaitAsync(TimeSpan.FromMilliseconds(900), token); }
            catch (TimeoutException) { return null; }
        }
        finally
        {
            if (ReferenceEquals(_autopilotVersionWaiter, waiter)) _autopilotVersionWaiter = null;
        }
    }

    /// <summary>Send a MAVLink COMMAND_LONG to the currently selected vehicle and return its first terminal or in-progress ACK.</summary>
    public Task<ReceivedCommandAck> SendCommandLongAsync(
        ushort command,
        float param1 = 0, float param2 = 0, float param3 = 0, float param4 = 0,
        float param5 = 0, float param6 = 0, float param7 = 0,
        TimeSpan? timeout = null, int retries = 1, bool returnOnInProgress = true)
    {
        return ExecuteCommandAsync(
            command,
            (target, confirmation) => _codec.CommandLong(
                target.SystemId, target.ComponentId, command,
                param1, param2, param3, param4, param5, param6, param7,
                target.Version, confirmation),
            timeout ?? TimeSpan.FromMilliseconds(900), retries, returnOnInProgress);
    }

    internal const ushort AzipodCalibrationCommand = 31012;

    internal bool CanSendAzipodCalibration => IsOpen && _vehicleSessionActive &&
        _target is { Version: 2, SystemId: > 0, ComponentId: > 0 };

    internal Task<ReceivedCommandAck> SendAzipodCalibrationAsync(
        int operation, int pod, int steering, int motor, int token, CancellationToken session)
    {
        session.ThrowIfCancellationRequested();
        if (!CanSendAzipodCalibration || session != VehicleSessionToken)
            throw new InvalidOperationException("Azipod calibration requires an active MAVLink 2 vehicle session.");
        return ExecuteCommandAsync(AzipodCalibrationCommand,
            (target, _) => _codec.CommandLong(target.SystemId, target.ComponentId, AzipodCalibrationCommand,
                operation, pod, steering, motor, token, 0, 0, 2, 0),
            TimeSpan.FromMilliseconds(350), retries: 0, returnOnInProgress: true, expectedSession: session);
    }

    /// <summary>CAN forwarding lease renewal. No COMMAND_ACK waiter is needed per renewal.</summary>
    public async Task SendCanForwardAsync(byte bus, CancellationToken cancellationToken = default)
    {
        if (bus > 3) throw new ArgumentOutOfRangeException(nameof(bus));
        if (_target is not { Version: >= 2 } target || !_vehicleSessionActive)
            throw new InvalidOperationException("CAN forwarding requires an active MAVLink 2 vehicle session.");
        var session = VehicleSessionToken;
        session.ThrowIfCancellationRequested();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(session, cancellationToken);
        await SendAsync(_codec.CommandLong(target.SystemId, target.ComponentId, 32000,
            bus, 0, 0, 0, 0, 0, 0, target.Version, 0), linked.Token).ConfigureAwait(false);
    }

    /// <summary>Send one explicit DroneCAN request frame through ArduPilot over the active MAVLink 2 connection.</summary>
    public async Task SendDroneCanFrameAsync(uint rawCanId, ReadOnlyMemory<byte> bytes, byte bus, CancellationToken cancellationToken)
    {
        if (_target is not { Version: >= 2 } target || !IsOpen || !_vehicleSessionActive)
            throw new InvalidOperationException("An active MAVLink 2 vehicle session is required for DroneCAN requests.");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, VehicleSessionToken);
        await SendAsync(_codec.CanFrame(target.SystemId, target.ComponentId, bus, rawCanId, bytes.Span, target.Version),
            linked.Token).ConfigureAwait(false);
    }

    /// <summary>Request one of the standard MAV_DATA_STREAM groups from the active vehicle.</summary>
    public async Task RequestDataStreamAsync(byte streamId, ushort rateHz)
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();
        await SendAsync(_codec.RequestDataStream(target.SystemId, target.ComponentId, streamId, rateHz, target.Version), token);
    }

    /// <summary>Send one MAVLink FTP v1 payload to the active vehicle inside FILE_TRANSFER_PROTOCOL (message 110).</summary>
    public async Task SendFileTransferProtocolAsync(ReadOnlyMemory<byte> ftpPayload)
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();
        await SendAsync(_codec.FileTransferProtocol(target.SystemId, target.ComponentId, ftpPayload.Span, target.Version), token);
    }

    /// <summary>Sends the standard MAV_CMD_PREFLIGHT_REBOOT_SHUTDOWN autopilot reboot command.</summary>
    /// <summary>Send one standard MAVLink RC override frame. The caller owns any
    /// repeating-send lifetime. A vehicle-session cancellation stops pending writes.</summary>
    public async Task SendRcChannelsOverrideAsync(ushort[] channels, CancellationToken cancellationToken)
    {
        if (_target is not { } target || !IsOpen || !_vehicleSessionActive)
            throw new InvalidOperationException("A connected vehicle heartbeat is required for RC override.");
        if (target.Version < 2)
            throw new InvalidOperationException("Virtual RC with channels 9-16 requires MAVLink 2.");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, VehicleSessionToken);
        await SendAsync(_codec.RcChannelsOverride(target.SystemId, target.ComponentId, channels, target.Version),
            linked.Token);
    }

    public async Task SendRebootAsync()
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();
        // Do not wait for COMMAND_ACK here. A controller is allowed to reset immediately,
        // which can tear down the vehicle session before an acknowledgement reaches us.
        await SendAsync(_codec.RebootAutopilot(target.SystemId, target.ComponentId, target.Version), token);
    }

    public async Task<HardwareTelemetryRequestSummary> RequestHardwareTelemetryAsync()
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();

        foreach (var stream in new (byte StreamId, ushort RateHz)[]
                 {
                     (1, 10),
                     (2, 2),
                     (3, 10),
                     (6, 5),
                     (10, 10)
                 })
            await SendAsync(_codec.RequestDataStream(target.SystemId, target.ComponentId, stream.StreamId, stream.RateHz, target.Version), token);

        var accepted = 0;
        var rejected = new List<string>();
        var timedOut = new List<string>();

        foreach (var request in new (int MessageId, int IntervalUs)[]
                 {
                     (1, 500_000),
                     (27, 20_000),
                     (30, 20_000),
                     (65, 50_000),
                     (36, 50_000),
                     (24, 200_000),
                     (33, 200_000),
                     (193, 200_000),
                     (230, 200_000)
                 })
        {
            try
            {
                var ack = await ExecuteCommandAsync(511,
                    (t, confirmation) => _codec.SetMessageInterval(t.SystemId, t.ComponentId, request.MessageId, request.IntervalUs, t.Version, confirmation),
                    TimeSpan.FromMilliseconds(650), retries: 1);
                if (ack.Result == MavResultAccepted) accepted++;
                else rejected.Add($"msg {request.MessageId} ({MavResultName(ack.Result)})");
            }
            catch (TimeoutException) { timedOut.Add($"msg {request.MessageId}"); }
        }

        foreach (var messageId in new[] { 148, 193, 230 })
        {
            try
            {
                var ack = await ExecuteCommandAsync(512,
                    (t, confirmation) => _codec.RequestMessage(t.SystemId, t.ComponentId, messageId, t.Version, confirmation),
                    TimeSpan.FromMilliseconds(650), retries: 1);
                if (ack.Result == MavResultAccepted) accepted++;
                else rejected.Add($"request {messageId} ({MavResultName(ack.Result)})");
            }
            catch (TimeoutException) { timedOut.Add($"request {messageId}"); }
        }

        return new HardwareTelemetryRequestSummary(accepted, rejected, timedOut);
    }

    public LinkStatisticsSnapshot GetLinkStatistics()
    {
        lock (_statsGate)
        {
            var now = _statsClock.Elapsed.TotalSeconds;
            var elapsed = now - _lastStatsSeconds;
            if (elapsed >= 0.20)
            {
                var rxPackets = _rxPacketsTotal - _sampleRxPackets;
                var txPackets = _txPacketsTotal - _sampleTxPackets;
                var rxBytes = _rxBytesTotal - _sampleRxBytes;
                var txBytes = _txBytesTotal - _sampleTxBytes;
                var gaps = _sequenceGapsTotal - _sampleSequenceGaps;

                _rxPacketsPerSecond = rxPackets / elapsed;
                _txPacketsPerSecond = txPackets / elapsed;
                _rxBytesPerSecond = rxBytes / elapsed;
                _txBytesPerSecond = txBytes / elapsed;
                _estimatedLossPercent = rxPackets + gaps > 0 ? gaps * 100.0 / (rxPackets + gaps) : 0.0;

                foreach (var pair in _messageTotals)
                {
                    _messagePrevious.TryGetValue(pair.Key, out var previous);
                    _messageRates[pair.Key] = (pair.Value - previous) / elapsed;
                    _messagePrevious[pair.Key] = pair.Value;
                }

                _sampleRxPackets = _rxPacketsTotal;
                _sampleTxPackets = _txPacketsTotal;
                _sampleRxBytes = _rxBytesTotal;
                _sampleTxBytes = _txBytesTotal;
                _sampleSequenceGaps = _sequenceGapsTotal;
                _lastStatsSeconds = now;
                _lastCrcErrors = _codec.CrcErrors;
            }

            return new LinkStatisticsSnapshot(
                _rxPacketsPerSecond,
                _txPacketsPerSecond,
                _rxBytesPerSecond,
                _txBytesPerSecond,
                _rxPacketsTotal,
                _txPacketsTotal,
                Math.Max(0, _lastCrcErrors - _crcBaseline),
                _sequenceGapsTotal,
                _estimatedLossPercent,
                new Dictionary<int, double>(_messageRates));
        }
    }

    public async Task DisconnectAsync()
    {
        var stop = _stop;
        if (stop is null) return;
        _stop = null;
        stop.Cancel();
        CancellationTokenSource? vehicleSession;
        lock (_vehicleSessionGate)
        {
            vehicleSession = _vehicleSession;
            _vehicleSession = null;
            _vehicleSessionActive = false;
            _lastAttitudeBootMs = null;
        }
        CancelPendingVehicleOperations(vehicleSession);
        _serial?.Dispose();
        _udp?.Dispose();
        _serial = null;
        _udp = null;
        if (_reader is not null) try { await _reader; } catch { }
        if (_sender is not null) try { await _sender; } catch { }
        stop.Dispose();
        _target = null;
        Interlocked.Exchange(ref _lastHeartbeatUtcTicks, 0);
        _peer = null;
    }

    private async Task<ReceivedCommandAck> ExecuteCommandAsync(
        ushort command,
        Func<DeviceHeartbeat, byte, byte[]> packetFactory,
        TimeSpan timeout,
        int retries,
        bool returnOnInProgress = false,
        CancellationToken? expectedSession = null)
    {
        if (_target is not { } target) throw new InvalidOperationException("Waiting for a device heartbeat.");
        var token = VehicleSessionToken;
        token.ThrowIfCancellationRequested();
        if (expectedSession is { } expected && (expected != token || target is not
                { Version: 2, SystemId: > 0, ComponentId: > 0 }))
            throw new OperationCanceledException();
        var channel = Channel.CreateUnbounded<ReceivedCommandAck>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
        if (!_commandWaiters.TryAdd(command, channel))
            throw new InvalidOperationException($"MAV_CMD {command} already has a pending request.");

        try
        {
            for (var attempt = 0; attempt <= retries; attempt++)
            {
                token.ThrowIfCancellationRequested();
                await SendAsync(packetFactory(target, (byte)Math.Min(attempt, byte.MaxValue)), token);
                try
                {
                    while (true)
                    {
                        using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        readTimeout.CancelAfter(timeout);
                        ReceivedCommandAck ack;
                        try
                        {
                            ack = await channel.Reader.ReadAsync(readTimeout.Token);
                        }
                        catch (OperationCanceledException) when (!token.IsCancellationRequested)
                        {
                            throw new TimeoutException($"No COMMAND_ACK received for MAV_CMD {command}.");
                        }
                        if (ack.Result == MavResultInProgress && !returnOnInProgress) continue;
                        return ack;
                    }
                }
                catch (TimeoutException) when (attempt < retries)
                {
                    // MAVLink command protocol requires retransmission on missing COMMAND_ACK.
                }
            }
        }
        finally
        {
            TryRemoveExact(_commandWaiters, command, channel);
            channel.Writer.TryComplete();
        }

        throw new TimeoutException($"No COMMAND_ACK received for MAV_CMD {command}.");
    }

    private bool ObserveAttitudeBootTime(uint current)
    {
        uint? previous;
        lock (_vehicleSessionGate)
        {
            previous = _lastAttitudeBootMs;
            _lastAttitudeBootMs = current;
        }

        if (previous is not { } prior) return false;

        // Ignore normal packet reordering and the uint32 time_boot_ms wrap (~49.7 days).
        var wrapLikely = prior > 0xF0000000u && current < 0x0FFFFFFFu;
        if (wrapLikely || prior <= current || prior < 10_000u || prior - current <= 5_000u) return false;

        // Cancel the old epoch immediately on the reader thread. Until the UI explicitly
        // begins a new vehicle session, non-heartbeat MAVLink traffic is quarantined.
        var evidence = new VehicleRebootEvidence(prior, current);
        SuspendVehicleSession();
        VehicleRebootDetected?.Invoke(evidence);
        return true;
    }

    private async Task ReadSerialAsync(CancellationToken token)
    {
        // Chrome Web Serial commonly delivers multi-kilobyte chunks. Reading 128
        // bytes at a time forces many extra decode passes/continuations on the
        // single-threaded WebAssembly UI. Native port sizing is unchanged.
        var browser = OperatingSystem.IsBrowser();
        var buffer = new byte[browser ? 4096 : 128];
        var browserChunksSinceYield = 0;
        var serial = _serial!;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var count = await serial.ReadAsync(buffer, token).ConfigureAwait(false);
                if (count == 0)
                {
                    // An unexpected zero-byte browser read is EOF, not a reason
                    // to hot-loop on the single browser UI thread.
                    if (browser && !token.IsCancellationRequested)
                        throw new IOException("Chrome USB serial reached end of stream.");
                    continue;
                }
                Process(buffer.AsSpan(0, count));
                // A burst of already-buffered Web Serial reads can complete in a
                // chain of JS/.NET microtasks without giving Chrome a chance to
                // paint or service UI input. Yield occasionally through a timer;
                // never throttle the native desktop/Android serial loop.
                if (browser && ++browserChunksSinceYield >= 8)
                {
                    browserChunksSinceYield = 0;
                    await Task.Delay(1, token).ConfigureAwait(false);
                }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            if (!token.IsCancellationRequested) ConnectionEnded?.Invoke(e.Message);
        }
    }

    private async Task ReadUdpAsync(CancellationToken token)
    {
        var udp = _udp!;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var datagram = await udp.ReceiveAsync(token);
                Process(datagram.Buffer, datagram.RemoteEndPoint);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            if (!token.IsCancellationRequested) ConnectionEnded?.Invoke(e.Message);
        }
    }

    private void Process(ReadOnlySpan<byte> bytes, IPEndPoint? sourcePeer = null)
    {
        foreach (var frame in _codec.Feed(bytes))
        {
            PacketReceived?.Invoke(new IncomingMavlinkPacket(
                DateTimeOffset.UtcNow, frame.MessageId, frame.SystemId, frame.ComponentId,
                frame.Sequence, frame.Version, frame.IsSupported, sourcePeer?.ToString() ?? "Serial",
                frame.Payload, frame.RawPacket,
                _target is { } selected && selected.SystemId == frame.SystemId && selected.ComponentId == frame.ComponentId
                    ? _parameterEncoding : null));
            TrackReceivedFrame(frame);
            var p = frame.Payload;
            if (!frame.IsSupported) continue;

            if (frame.MessageId == 0 && p.Length >= 9 && p[5] != 8 && frame.SystemId != 255)
            {
                var heartbeat = new DeviceHeartbeat(frame.SystemId, frame.ComponentId, frame.Version, DateTimeOffset.UtcNow,
                    p[4], p[5], p[6], BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)), p[7], p[8]);
                _target ??= heartbeat;
                if (_target.Value.SystemId == frame.SystemId && _target.Value.ComponentId == frame.ComponentId)
                {
                    // Lock UDP replies to the endpoint that is actually producing the selected
                    // vehicle heartbeat. Unrelated datagrams must never redirect outbound commands.
                    if (sourcePeer is not null) _peer = sourcePeer;

                    // Keep the target identity lock, but refresh the heartbeat record itself so
                    // protocol/autopilot metadata reflects the current vehicle epoch.
                    _target = heartbeat;
                    Interlocked.Exchange(ref _lastHeartbeatUtcTicks, heartbeat.ReceivedAt.UtcTicks);
                    if (_autopilotCapabilities == 0)
                        _parameterEncoding = heartbeat.Autopilot switch
                        {
                            // Both stacks have historically omitted their corresponding capability
                            // bit despite having a stable, documented encoding convention.
                            MavAutopilotArduPilotMega => MavlinkParameterEncoding.CStyleCast,
                            MavAutopilotPx4 => MavlinkParameterEncoding.ByteWise,
                            _ => _parameterEncoding
                        };
                    HeartbeatReceived?.Invoke(heartbeat);
                }
                continue;
            }

            if (_target is not { } target || frame.SystemId != target.SystemId || !_vehicleSessionActive) continue;
            switch (frame.MessageId)
            {
                case 386 or 387 when frame.Version == 2:
                    if (MavlinkCanFrameCodec.TryDecode(frame.MessageId, p, DateTimeOffset.UtcNow,
                        255, 190, out var canFrame) && canFrame is not null)
                        CanFrameReceived?.Invoke(canFrame);
                    break;

                case 1 when p.Length >= 31:
                    SystemStatusReceived?.Invoke(new(
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)),
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(4, 4)),
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8, 4)),
                        BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(12, 2)),
                        BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(14, 2)),
                        BinaryPrimitives.ReadInt16LittleEndian(p.AsSpan(16, 2)),
                        unchecked((sbyte)p[30]),
                        BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(18, 2)),
                        BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(20, 2))));
                    break;

                case 22 when p.Length >= 25 && frame.ComponentId == target.ComponentId:
                    var name = Encoding.ASCII.GetString(p, 8, 16).TrimEnd('\0');
                    if (name.Length > 0)
                    {
                        var wireValue = F32(p, 0);
                        var type = p[24];
                        double decoded;
                        try { decoded = MavlinkParameterCodec.Decode(wireValue, type, _parameterEncoding); }
                        catch (NotSupportedException) { decoded = wireValue; }
                        var parameter = new ReceivedParameter(
                            name,
                            decoded,
                            wireValue,
                            BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(4)),
                            BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(6)),
                            type,
                            _parameterEncoding);
                        _parameterMetadata[name] = (type, _parameterEncoding);
                        if (_parameterWaiters.TryGetValue(name, out var waiter)) waiter.TrySetResult(parameter);
                        ParameterReceived?.Invoke(parameter);
                    }
                    break;

                case 24 when p.Length >= 30:
                    GpsRawReceived?.Invoke(new(
                        BinaryPrimitives.ReadInt64LittleEndian(p.AsSpan(0, 8)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(8, 4)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(12, 4)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(16, 4)),
                        U16(p, 20), U16(p, 22), U16(p, 24), U16(p, 26), p[28], p[29],
                        p.Length >= 34 ? BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(30, 4)) : null,
                        p.Length >= 38 ? BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(34, 4)) : null,
                        p.Length >= 42 ? BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(38, 4)) : null,
                        p.Length >= 46 ? BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(42, 4)) : null,
                        p.Length >= 50 ? BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(46, 4)) : null,
                        p.Length >= 52 ? U16(p, 50) : null));
                    break;

                case 33 when frame.ComponentId == target.ComponentId && (p.Length >= 28 || frame.Version == 2 && p.Length > 0):
                    // MAVLink 2 omits trailing zero bytes, including a heading of exactly north.
                    if (p.Length < 28) Array.Resize(ref p, 28);
                    GlobalPositionReceived?.Invoke(new(
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(4, 4)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(8, 4)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(12, 4)),
                        BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(16, 4)),
                        BinaryPrimitives.ReadInt16LittleEndian(p.AsSpan(20, 2)),
                        BinaryPrimitives.ReadInt16LittleEndian(p.AsSpan(22, 2)),
                        BinaryPrimitives.ReadInt16LittleEndian(p.AsSpan(24, 2)),
                        BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(26, 2))));
                    break;

                case 27 when p.Length >= 26:
                    RawImuReceived?.Invoke(new(
                        BinaryPrimitives.ReadInt64LittleEndian(p.AsSpan(0, 8)),
                        I16(p, 8), I16(p, 10), I16(p, 12), I16(p, 14), I16(p, 16), I16(p, 18), I16(p, 20), I16(p, 22), I16(p, 24),
                        p.Length > 26 ? p[26] : (byte)0,
                        p.Length >= 29 ? I16(p, 27) : null));
                    break;

                case 30 when p.Length >= 28:
                    var attitudeBootMs = BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4));
                    if (frame.ComponentId == target.ComponentId && ObserveAttitudeBootTime(attitudeBootMs)) break;
                    AttitudeReceived?.Invoke(new(
                        attitudeBootMs,
                        F32(p, 4), F32(p, 8), F32(p, 12), F32(p, 16), F32(p, 20), F32(p, 24)));
                    break;

                case 36 when p.Length >= 21 || frame.Version == 2 && p.Length > 0:
                    // MAVLink 2 can trim trailing zero bytes, including port 0 and
                    // the high byte of the last nonzero extension channel.
                    if (p.Length < 37) Array.Resize(ref p, 37);
                    var outputs = new ushort[16];
                    for (var i = 0; i < 8; i++) outputs[i] = U16(p, 4 + i * 2);
                    for (var i = 8; i < 16; i++) outputs[i] = U16(p, 21 + (i - 8) * 2);
                    ServoOutputsReceived?.Invoke(new(BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)), p[20], outputs)
                    {
                        IsVehicleComponent = frame.ComponentId == target.ComponentId
                    });
                    break;

                case 65 when p.Length >= 42:
                    var channels = new ushort[18];
                    for (var i = 0; i < 18; i++) channels[i] = U16(p, 4 + i * 2);
                    RcChannelsReceived?.Invoke(new(BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)), p[40], channels, p[41]));
                    break;

                case 76 when p.Length >= 33 && frame.ComponentId == target.ComponentId:
                    CommandLongReceived?.Invoke(new(
                        U16(p, 28),
                        F32(p, 0), F32(p, 4), F32(p, 8), F32(p, 12), F32(p, 16), F32(p, 20), F32(p, 24),
                        p[30], p[31], p[32]));
                    break;

                case 110 when p.Length >= 15 && frame.SystemId == target.SystemId && frame.ComponentId == target.ComponentId:
                    FileTransferProtocolReceived?.Invoke(new(
                        frame.SystemId, frame.ComponentId, p[0], p[1], p[2], p.AsSpan(3, Math.Min(251, p.Length - 3)).ToArray()));
                    break;

                case 191 when p.Length >= 27 && frame.ComponentId == target.ComponentId:
                    MagCalProgressReceived?.Invoke(new(
                        p[12], p[13], p[14], p[15], p[16],
                        p.AsSpan(17, 10).ToArray(),
                        F32(p, 0), F32(p, 4), F32(p, 8)));
                    break;

                case 192 when p.Length >= 44 && frame.ComponentId == target.ComponentId:
                    MagCalReportReceived?.Invoke(new(
                        p[40], p[41], p[42], p[43] != 0,
                        F32(p, 0), F32(p, 4), F32(p, 8), F32(p, 12),
                        p.Length >= 48 ? F32(p, 44) : null,
                        p.Length >= 49 ? p[48] : null,
                        p.Length >= 50 ? p[49] : null,
                        p.Length >= 54 ? F32(p, 50) : null));
                    break;

                case 77 when p.Length >= 3:
                    var ack = new ReceivedCommandAck(
                        U16(p, 0),
                        p[2],
                        p.Length >= 4 ? p[3] : byte.MaxValue,
                        p.Length >= 8 ? BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(4, 4)) : 0,
                        p.Length >= 9 ? p[8] : (byte)0,
                        p.Length >= 10 ? p[9] : (byte)0);
                    // COMMAND_ACK is matched to the component we actually commanded. Other
                    // components in the same MAVLink system may legitimately use the same command ID.
                    if (frame.ComponentId == target.ComponentId
                        && (ack.TargetSystem == 0 || ack.TargetSystem == 255)
                        && (ack.TargetComponent == 0 || ack.TargetComponent == 190)
                        && (ack.Command != AzipodCalibrationCommand ||
                            frame.Version == 2 && ack.TargetSystem == 255 && ack.TargetComponent == 190)
                        && _commandWaiters.TryGetValue(ack.Command, out var commandChannel))
                        commandChannel.Writer.TryWrite(ack);
                    CommandAcknowledged?.Invoke(ack);
                    break;

                case 148 when p.Length >= 60 && frame.ComponentId == target.ComponentId:
                    var version = new ReceivedAutopilotVersion(
                        BinaryPrimitives.ReadUInt64LittleEndian(p.AsSpan(0, 8)),
                        BinaryPrimitives.ReadUInt64LittleEndian(p.AsSpan(8, 8)),
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(16, 4)),
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(20, 4)),
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(24, 4)),
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(28, 4)),
                        U16(p, 32), U16(p, 34));
                    _autopilotCapabilities = version.Capabilities;
                    if ((version.Capabilities & CapabilityParamEncodeBytewise) != 0)
                        _parameterEncoding = MavlinkParameterEncoding.ByteWise;
                    else if ((version.Capabilities & CapabilityParamEncodeCCast) != 0)
                        _parameterEncoding = MavlinkParameterEncoding.CStyleCast;
                    else if (target.Autopilot == MavAutopilotArduPilotMega)
                        _parameterEncoding = MavlinkParameterEncoding.CStyleCast;
                    else if (target.Autopilot == MavAutopilotPx4)
                        _parameterEncoding = MavlinkParameterEncoding.ByteWise;
                    _autopilotVersionWaiter?.TrySetResult(version);
                    AutopilotVersionReceived?.Invoke(version);
                    break;

                case 193 when frame.ComponentId == target.ComponentId && (p.Length >= 22 || frame.Version == 2 && p.Length > 0):
                    var ekfLength = p.Length;
                    if (p.Length < 26 && frame.Version == 2) Array.Resize(ref p, 26);
                    EkfStatusReportReceived?.Invoke(new(
                        U16(p, 20), F32(p, 0), F32(p, 4), F32(p, 8), F32(p, 12), F32(p, 16),
                        ekfLength > 22 && p.Length >= 26 ? F32(p, 22) : null));
                    break;

                case 230 when frame.ComponentId == target.ComponentId && (p.Length >= 42 || frame.Version == 2 && p.Length > 0):
                    if (p.Length < 42) Array.Resize(ref p, 42);
                    EstimatorStatusReceived?.Invoke(new(
                        BinaryPrimitives.ReadUInt64LittleEndian(p.AsSpan(0, 8)),
                        U16(p, 40), F32(p, 8), F32(p, 12), F32(p, 16), F32(p, 20), F32(p, 24), F32(p, 28), F32(p, 32), F32(p, 36)));
                    break;

                case 252 when p.Length >= 9 && frame.ComponentId == target.ComponentId:
                    var intName = Encoding.ASCII.GetString(p, 8, Math.Min(10, p.Length - 8)).TrimEnd('\0', ' ');
                    if (intName.Length > 0)
                        NamedValueIntReceived?.Invoke(new(
                            BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)), intName,
                            BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(4, 4))));
                    break;

                case 251 when p.Length >= 9 && frame.ComponentId == target.ComponentId:
                    // MAVLink wire order is time_boot_ms, value, then the 10-byte name.
                    // MAVLink 2 may trim trailing zero bytes from the name, so accept any
                    // payload that contains at least one name byte rather than requiring 18.
                    var floatName = Encoding.ASCII.GetString(p, 8, Math.Min(10, p.Length - 8)).TrimEnd('\0', ' ');
                    if (floatName.Length > 0)
                    {
                        NamedValueFloatReceived?.Invoke(new(
                            BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)),
                            floatName,
                            F32(p, 4), frame.Sequence));
                    }
                    break;

                case 253 when p.Length >= 2 && frame.ComponentId == target.ComponentId:
                    // MAVLink 2 trims zero padding, including the unused tail of the text field.
                    StatusTextReceived?.Invoke(new(p[0], Encoding.ASCII.GetString(p, 1, Math.Min(50, p.Length - 1)).TrimEnd('\0')));
                    break;

                case 11060 when p.Length >= 14 && frame.ComponentId == target.ComponentId:
                    NamedValueStringReceived?.Invoke(new(
                        BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(0, 4)),
                        Encoding.ASCII.GetString(p, 4, 10).TrimEnd('\0', ' '),
                        Encoding.ASCII.GetString(p, 14, Math.Min(64, p.Length - 14)).TrimEnd('\0', ' ')));
                    break;
            }
        }
    }

    private void TrackReceivedFrame(MavlinkFrame frame)
    {
        lock (_statsGate)
        {
            _rxPacketsTotal++;
            _rxBytesTotal += frame.PacketLength;
            _messageTotals.TryGetValue(frame.MessageId, out var messageCount);
            _messageTotals[frame.MessageId] = messageCount + 1;

            var key = (frame.SystemId, frame.ComponentId);
            if (_lastSequences.TryGetValue(key, out var previous))
            {
                var delta = unchecked((byte)(frame.Sequence - previous));
                // A small forward jump means lost packets. Large backward-looking jumps are
                // treated as reorder/reboot/channel reset rather than hundreds of fake losses.
                if (delta is > 1 and < 128) _sequenceGapsTotal += delta - 1;
            }
            _lastSequences[key] = frame.Sequence;
        }
    }

    private void ResetLinkStatistics()
    {
        lock (_statsGate)
        {
            _rxPacketsTotal = _txPacketsTotal = _rxBytesTotal = _txBytesTotal = _sequenceGapsTotal = 0;
            _sampleRxPackets = _sampleTxPackets = _sampleRxBytes = _sampleTxBytes = _sampleSequenceGaps = 0;
            _rxPacketsPerSecond = _txPacketsPerSecond = _rxBytesPerSecond = _txBytesPerSecond = _estimatedLossPercent = 0;
            _crcBaseline = _codec.CrcErrors;
            _lastCrcErrors = _crcBaseline;
            _lastStatsSeconds = _statsClock.Elapsed.TotalSeconds;
            _lastSequences.Clear();
            _messageTotals.Clear();
            _messagePrevious.Clear();
            _messageRates.Clear();
        }
    }

    private static bool TryRemoveExact<TKey, TValue>(ConcurrentDictionary<TKey, TValue> dictionary, TKey key, TValue value)
        where TKey : notnull
    {
        // ConcurrentDictionary.TryRemove(key, out _) is not enough here: a canceled old
        // session could race with a new session that reused the same key. ICollection.Remove
        // removes the KeyValuePair only when both key and value still match atomically.
        return ((ICollection<KeyValuePair<TKey, TValue>>)dictionary)
            .Remove(new KeyValuePair<TKey, TValue>(key, value));
    }

    private static string MavResultName(byte result) => result switch
    {
        0 => "accepted",
        1 => "temporary reject",
        2 => "denied",
        3 => "unsupported",
        4 => "failed",
        5 => "in progress",
        6 => "cancelled",
        7 => "long-only",
        8 => "int-only",
        _ => $"result {result}"
    };

    private static ushort U16(byte[] payload, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(offset, 2));
    private static short I16(byte[] payload, int offset) => BinaryPrimitives.ReadInt16LittleEndian(payload.AsSpan(offset, 2));
    private static float F32(byte[] payload, int offset) => BinaryPrimitives.ReadSingleLittleEndian(payload.AsSpan(offset, 4));

    private async Task SendHeartbeatsAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (_serial is not null || _peer is not null) await SendAsync(_codec.Heartbeat(_target?.Version ?? 2), token);
                await Task.Delay(1000, token);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or SocketException or ObjectDisposedException or InvalidOperationException)
        {
            if (!token.IsCancellationRequested) ConnectionEnded?.Invoke(e.Message);
        }
    }

    private async Task SendAsync(byte[] packet, CancellationToken token)
    {
        await _sendLock.WaitAsync(token);
        try
        {
            if (_serial is { } serial) await serial.WriteAsync(packet, token).ConfigureAwait(false);
            else if (_udp is { } udp && _peer is { } peer) await udp.SendAsync(packet, peer, token);
            else return;

            lock (_statsGate)
            {
                _txPacketsTotal++;
                _txBytesTotal += packet.Length;
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _sendLock.Dispose();
    }
}
