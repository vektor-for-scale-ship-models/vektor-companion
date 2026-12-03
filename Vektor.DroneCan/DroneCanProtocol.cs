using System.Buffers.Binary;
using System.Threading.Channels;

namespace Vektor.DroneCan;

public static class DroneCanFrameId
{
    public const uint ExtendedFrameFlag = 0x80000000;
    public const uint IdentifierMask = 0x1FFFFFFF;

    public static uint Create(DroneCanTransferDescriptor descriptor, byte priority)
    {
        if (priority > 31)
        {
            throw new ArgumentOutOfRangeException(nameof(priority));
        }

        ValidateNodeId(descriptor.SourceNodeId, nameof(descriptor.SourceNodeId));
        uint identifier = (uint)priority << 24;
        if (descriptor.Kind == DroneCanTransferKind.Message)
        {
            identifier |= (uint)descriptor.DataTypeId << 8;
            identifier |= descriptor.SourceNodeId;
            return identifier;
        }

        if (descriptor.DataTypeId > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Service type IDs are 8 bits.");
        }

        if (descriptor.DestinationNodeId is not { } destination)
        {
            throw new ArgumentException("Service transfers require a destination node ID.", nameof(descriptor));
        }

        ValidateNodeId(destination, nameof(descriptor.DestinationNodeId));
        identifier |= (uint)descriptor.DataTypeId << 16;
        identifier |= (uint)destination << 8;
        identifier |= 1u << 7;
        identifier |= descriptor.SourceNodeId;
        if (descriptor.Kind == DroneCanTransferKind.ServiceRequest)
        {
            identifier |= 1u << 15;
        }

        return identifier;
    }

    public static (DroneCanTransferDescriptor Descriptor, byte Priority) Parse(uint rawIdentifier)
    {
        var identifier = rawIdentifier & IdentifierMask;
        var priority = (byte)((identifier >> 24) & 0x1F);
        var source = (byte)(identifier & 0x7F);
        var service = (identifier & (1u << 7)) != 0;
        if (!service)
        {
            var typeId = (ushort)((identifier >> 8) & 0xFFFF);
            return (new DroneCanTransferDescriptor(
                DroneCanTransferKind.Message,
                typeId,
                source,
                null), priority);
        }

        var request = (identifier & (1u << 15)) != 0;
        var destination = (byte)((identifier >> 8) & 0x7F);
        var serviceId = (ushort)((identifier >> 16) & 0xFF);
        return (new DroneCanTransferDescriptor(
            request ? DroneCanTransferKind.ServiceRequest : DroneCanTransferKind.ServiceResponse,
            serviceId,
            source,
            destination), priority);
    }

    private static void ValidateNodeId(byte nodeId, string parameterName)
    {
        if (nodeId is 0 or > 127)
        {
            throw new ArgumentOutOfRangeException(parameterName, "DroneCAN node IDs must be in the range 1..127.");
        }
    }
}

public readonly record struct DroneCanTailByte(
    bool StartOfTransfer,
    bool EndOfTransfer,
    bool Toggle,
    byte TransferId)
{
    public byte Encode()
    {
        if (TransferId > 31)
        {
            throw new ArgumentOutOfRangeException(nameof(TransferId));
        }

        return (byte)(
            (StartOfTransfer ? 0x80 : 0) |
            (EndOfTransfer ? 0x40 : 0) |
            (Toggle ? 0x20 : 0) |
            TransferId);
    }

    public static DroneCanTailByte Decode(byte value) => new(
        (value & 0x80) != 0,
        (value & 0x40) != 0,
        (value & 0x20) != 0,
        (byte)(value & 0x1F));
}

public struct DroneCanTransferCrc
{
    public DroneCanTransferCrc()
    {
        Value = 0xFFFF;
    }

    public ushort Value { get; private set; }

    public void Add(byte value)
    {
        Value ^= (ushort)(value << 8);
        for (var bit = 0; bit < 8; bit++)
        {
            Value = (ushort)((Value & 0x8000) != 0 ? (Value << 1) ^ 0x1021 : Value << 1);
        }
    }

    public void Add(ReadOnlySpan<byte> values)
    {
        foreach (var value in values)
        {
            Add(value);
        }
    }

    public static ushort Compute(ulong dataTypeSignature, ReadOnlySpan<byte> payload)
    {
        var crc = new DroneCanTransferCrc();
        Span<byte> signature = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(signature, dataTypeSignature);
        crc.Add(signature);
        crc.Add(payload);
        return crc.Value;
    }
}

public static class DroneCanTransferEncoder
{
    public static IReadOnlyList<DroneCanFrame> Encode(
        DroneCanTransfer transfer,
        byte bus = 0,
        bool includeExtendedFrameFlag = true)
    {
        if (transfer.TransferId > 31)
        {
            throw new ArgumentOutOfRangeException(nameof(transfer.TransferId));
        }

        var identifier = DroneCanFrameId.Create(transfer.Descriptor, transfer.Priority);
        if (includeExtendedFrameFlag)
        {
            identifier |= DroneCanFrameId.ExtendedFrameFlag;
        }

        var payload = transfer.Payload.Span;
        if (payload.Length <= 7)
        {
            var data = new byte[payload.Length + 1];
            payload.CopyTo(data);
            data[^1] = new DroneCanTailByte(true, true, false, transfer.TransferId).Encode();
            return [new DroneCanFrame(identifier, bus, data, transfer.Timestamp)];
        }

        if (transfer.DataTypeSignature is not { } signature)
        {
            throw new InvalidOperationException("Multi-frame DroneCAN transfers require a data type signature.");
        }

        var crc = DroneCanTransferCrc.Compute(signature, payload);
        var stream = new byte[payload.Length + 2];
        BinaryPrimitives.WriteUInt16LittleEndian(stream, crc);
        payload.CopyTo(stream.AsSpan(2));

        var frames = new List<DroneCanFrame>();
        var offset = 0;
        var toggle = false;
        while (offset < stream.Length)
        {
            var count = Math.Min(7, stream.Length - offset);
            var data = new byte[count + 1];
            stream.AsSpan(offset, count).CopyTo(data);
            var first = offset == 0;
            var last = offset + count == stream.Length;
            data[^1] = new DroneCanTailByte(first, last, toggle, transfer.TransferId).Encode();
            frames.Add(new DroneCanFrame(identifier, bus, data, transfer.Timestamp));
            offset += count;
            toggle = !toggle;
        }

        return frames;
    }
}

public sealed class DroneCanTransferAssembler
{
    private sealed class State
    {
        public required byte TransferId { get; init; }
        public required bool NextToggle { get; set; }
        public required DateTimeOffset StartedAt { get; init; }
        public List<byte> Bytes { get; } = [];
    }

    private readonly Dictionary<DroneCanTransferDescriptor, State> _states = [];
    private readonly Dictionary<DroneCanTransferDescriptor, (byte TransferId, DateTimeOffset Timestamp)>
        _completed = [];

    public TimeSpan TransferTimeout { get; init; } = TimeSpan.FromSeconds(2);

    public DroneCanTransfer? Accept(DroneCanFrame frame, ulong? dataTypeSignature)
    {
        if (frame.Data.Length is < 1 or > 8)
        {
            return null;
        }

        var (descriptor, priority) = DroneCanFrameId.Parse(frame.Id);
        var data = frame.Data.Span;
        var tail = DroneCanTailByte.Decode(data[^1]);
        var payloadPart = data[..^1];
        if (_completed.TryGetValue(descriptor, out var completed) &&
            completed.TransferId == tail.TransferId &&
            frame.Timestamp - completed.Timestamp <= TransferTimeout)
        {
            return null;
        }

        if (tail.StartOfTransfer && tail.EndOfTransfer)
        {
            if (tail.Toggle)
            {
                return null;
            }

            _states.Remove(descriptor);
            var transfer = new DroneCanTransfer(
                descriptor,
                priority,
                tail.TransferId,
                payloadPart.ToArray(),
                frame.Timestamp,
                dataTypeSignature);
            _completed[descriptor] = (tail.TransferId, frame.Timestamp);
            return transfer;
        }

        if (tail.StartOfTransfer)
        {
            if (tail.Toggle)
            {
                return null;
            }

            var state = new State
            {
                TransferId = tail.TransferId,
                NextToggle = true,
                StartedAt = frame.Timestamp
            };
            state.Bytes.AddRange(payloadPart.ToArray());
            _states[descriptor] = state;
            return null;
        }

        if (!_states.TryGetValue(descriptor, out var current) ||
            frame.Timestamp - current.StartedAt > TransferTimeout ||
            current.TransferId != tail.TransferId ||
            current.NextToggle != tail.Toggle)
        {
            _states.Remove(descriptor);
            return null;
        }

        current.Bytes.AddRange(payloadPart.ToArray());
        current.NextToggle = !current.NextToggle;
        if (!tail.EndOfTransfer)
        {
            return null;
        }

        _states.Remove(descriptor);
        if (current.Bytes.Count < 2 || dataTypeSignature is not { } signature)
        {
            return null;
        }

        var expectedCrc = BinaryPrimitives.ReadUInt16LittleEndian(
            CollectionsMarshalHelper.AsSpan(current.Bytes)[..2]);
        var payload = current.Bytes.Skip(2).ToArray();
        if (DroneCanTransferCrc.Compute(signature, payload) != expectedCrc)
        {
            return null;
        }

        var completedTransfer = new DroneCanTransfer(
            descriptor,
            priority,
            tail.TransferId,
            payload,
            current.StartedAt,
            signature);
        _completed[descriptor] = (tail.TransferId, frame.Timestamp);
        return completedTransfer;
    }

    private static class CollectionsMarshalHelper
    {
        public static ReadOnlySpan<byte> AsSpan(List<byte> values) =>
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(values);
    }
}

