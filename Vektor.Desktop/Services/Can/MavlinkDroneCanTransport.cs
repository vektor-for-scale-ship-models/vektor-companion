using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Vektor.DroneCan;

namespace Vektor.Desktop.Services.Can;

/// <summary>
/// DroneCAN v0 over the shared, operator-enabled MAVLink CAN forwarding link.
/// Never opens a second connection. Control requests are the only CAN transmissions.
/// </summary>
public sealed class MavlinkDroneCanTransport : IDroneCanTransportService, IDisposable
{
    private readonly MavlinkCanLink _link;
    private readonly DroneCanDataTypeRegistry _registry;
    private readonly DroneCanTransferAssembler _assembler = new();
    private readonly object _gate = new();
    private readonly List<Channel<DroneCanTransfer>> _listeners = [];
    private readonly ConcurrentQueue<DroneCanTransfer> _recent = new();
    private int _pending;
    private int _enabled;

    public MavlinkDroneCanTransport(MavlinkCanLink link, DroneCanDataTypeRegistry registry)
    {
        _link = link;
        _registry = registry;
        _link.FrameReceived += FrameReceived;
    }

    public void SetEnabled(bool value)
    {
        Volatile.Write(ref _enabled, value ? 1 : 0);
        if (value) return;
        while (_recent.TryDequeue(out _)) Interlocked.Decrement(ref _pending);
        lock (_gate)
        {
            foreach (var channel in _listeners) channel.Writer.TryComplete();
            _listeners.Clear();
        }
    }

    public bool TryTake(out DroneCanTransfer? transfer) => Take(out transfer);
    private bool Take(out DroneCanTransfer? transfer)
    {
        if (!_recent.TryDequeue(out var item)) { transfer = null; return false; }
        Interlocked.Decrement(ref _pending);
        transfer = item;
        return true;
    }

    private void FrameReceived(CanFrame frame)
    {
        if (Volatile.Read(ref _enabled) == 0 || !frame.Extended || frame.CanFd || frame.Remote ||
            frame.Error || frame.Data.Length is < 1 or > 8) return;
        try
        {
            var canId = frame.Id | DroneCanFrameId.ExtendedFrameFlag;
            var (descriptor, _) = DroneCanFrameId.Parse(canId);
            if (descriptor.SourceNodeId == 0) return;
            var definition = _registry.Find(descriptor);
            // Unknown multi-frame transfers cannot be CRC-validated without a DSDL signature.
            var result = _assembler.Accept(new DroneCanFrame(canId, frame.Bus, frame.Data, frame.ReceivedAt),
                definition?.Signature);
            if (result is null) return;
            _recent.Enqueue(result);
            Interlocked.Increment(ref _pending);
            while (Volatile.Read(ref _pending) > 1024 && _recent.TryDequeue(out _))
                Interlocked.Decrement(ref _pending);
            lock (_gate)
                foreach (var channel in _listeners) channel.Writer.TryWrite(result);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or InvalidOperationException)
        {
            // A malformed or unrelated CAN packet must never interrupt MAVLink receive.
        }
    }

    public async IAsyncEnumerable<DroneCanTransfer> Transfers(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateBounded<DroneCanTransfer>(new BoundedChannelOptions(256)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropOldest
        });
        lock (_gate) _listeners.Add(channel);
        try
        {
            await foreach (var transfer in channel.Reader.ReadAllAsync(cancellationToken))
                yield return transfer;
        }
        finally
        {
            lock (_gate) _listeners.Remove(channel);
            channel.Writer.TryComplete();
        }
    }

    public async ValueTask SendAsync(DroneCanTransfer transfer, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _enabled) == 0 || _link.ActiveBus == 0)
            throw new InvalidOperationException("Start CAN monitoring before querying devices.");
        var bus = checked((byte)(_link.ActiveBus - 1));
        foreach (var frame in DroneCanTransferEncoder.Encode(transfer, bus))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _link.SendDroneCanFrameAsync(frame.Id, frame.Data, cancellationToken);
        }
    }

    public void Dispose()
    {
        SetEnabled(false);
        _link.FrameReceived -= FrameReceived;
    }
}
