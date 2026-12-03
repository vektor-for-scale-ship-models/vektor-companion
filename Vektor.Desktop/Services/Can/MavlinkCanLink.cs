namespace Vektor.Desktop.Services.Can;

/// <summary>
/// Owns one short-lived ArduPilot MAVLink-CAN forwarding lease on the shared MAVLink
/// connection. Only received frames are exposed. No CAN transmit API is provided.
/// </summary>
public sealed class MavlinkCanLink : IDisposable
{
    private const ushort ForwardCommand = 32000;
    private readonly MavlinkConnection _connection;
    private CancellationTokenSource? _lease;
    private Task? _keepalive;
    private int _activeBus;
    private string _lastError = "";

    public event Action<CanFrame>? FrameReceived;
    public int ActiveBus => Volatile.Read(ref _activeBus);
    public string LastError => _lastError;
    public bool CanStart => _connection.IsOpen && _connection.IsVehicleSessionActive &&
                            _connection.SelectedVehicle is { Version: >= 2, Autopilot: 3 };

    public MavlinkCanLink(MavlinkConnection connection)
    {
        _connection = connection;
        _connection.CanFrameReceived += OnFrameReceived;
    }

    private void OnFrameReceived(CanFrame frame)
    {
        if (ActiveBus == frame.Bus + 1 && _connection.IsVehicleSessionActive)
            FrameReceived?.Invoke(frame);
    }

    public async Task StartAsync(int bus)
    {
        if (bus is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(bus));
        await StopAsync().ConfigureAwait(false);
        if (!CanStart)
            throw new InvalidOperationException("A live ArduPilot MAVLink 2 session is required.");
        var lease = CancellationTokenSource.CreateLinkedTokenSource(_connection.VehicleSessionToken);
        _lease = lease;
        _lastError = "";
        try
        {
            var ack = await _connection.SendCommandLongAsync(ForwardCommand, param1: bus,
                timeout: TimeSpan.FromMilliseconds(1100), retries: 1).ConfigureAwait(false);
            lease.Token.ThrowIfCancellationRequested();
            if (ack.Result != 0)
                throw new NotSupportedException($"MAV_CMD_CAN_FORWARD was not accepted (ACK result {ack.Result}).");
            Volatile.Write(ref _activeBus, bus);
            _keepalive = RenewAsync(bus, lease);
        }
        catch (Exception error)
        {
            if (ReferenceEquals(_lease, lease)) _lease = null;
            Volatile.Write(ref _activeBus, 0);
            _lastError = error is TimeoutException ? "No CAN forwarding ACK from the vehicle." : error.Message;
            try { lease.Cancel(); } catch (ObjectDisposedException) { }
            lease.Dispose();
            throw;
        }
    }

    private async Task RenewAsync(int bus, CancellationTokenSource lease)
    {
        try
        {
            while (!lease.IsCancellationRequested)
            {
                // ArduPilot expires CAN forwarding shortly after the last request.
                await Task.Delay(TimeSpan.FromSeconds(1), lease.Token).ConfigureAwait(false);
                await _connection.SendCanForwardAsync((byte)bus, lease.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (lease.IsCancellationRequested) { }
        catch (Exception error)
        {
            _lastError = $"CAN forwarding refresh failed: {error.Message}";
            if (ReferenceEquals(_lease, lease))
            {
                _lease = null;
                Volatile.Write(ref _activeBus, 0);
            }
        }
        finally
        {
            // The session token may be revoked by the transport before the UI hears
            // about the loss. Never expose a stale active bus after lease expiry.
            if (ReferenceEquals(_lease, lease))
            {
                _lease = null;
                Volatile.Write(ref _activeBus, 0);
            }
            lease.Dispose();
        }
    }

    /// <summary>Cancel locally on reboot/heartbeat loss. No packets to a stale session.</summary>
    public void CancelSession()
    {
        var lease = _lease;
        _lease = null;
        Volatile.Write(ref _activeBus, 0);
        try { lease?.Cancel(); } catch (ObjectDisposedException) { }
    }

    /// <summary>Stop local capture first, then make a best-effort disable on a valid session.</summary>
    public async Task StopAsync(bool disableRemote = true)
    {
        var wasActive = _lease is not null || ActiveBus != 0;
        CancelSession();
        var task = _keepalive;
        _keepalive = null;
        if (task is not null)
        {
            try { await task.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        if (disableRemote && wasActive && _connection.IsVehicleSessionActive)
        {
            try { await _connection.SendCanForwardAsync(0).ConfigureAwait(false); }
            catch (Exception error) { _lastError = $"Could not disable CAN forwarding: {error.Message}"; }
        }
    }

    /// <summary>Only explicit node-identification and parameter requests use the transmit path.</summary>
    public Task SendDroneCanFrameAsync(uint rawCanId, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        var bus = ActiveBus;
        if (bus == 0 || !CanStart)
            throw new InvalidOperationException("CAN forwarding is no longer active.");
        return _connection.SendDroneCanFrameAsync(rawCanId, bytes, checked((byte)(bus - 1)), cancellationToken);
    }

    public void Dispose()
    {
        CancelSession();
        _connection.CanFrameReceived -= OnFrameReceived;
    }
}
