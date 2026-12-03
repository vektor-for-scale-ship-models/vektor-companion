using System.Buffers.Binary;
using System.Text;

namespace Vektor.Desktop.Services;

// Wire layouts and CRC extras for these messages come from the generated MAVLink C headers.
internal readonly record struct MavlinkFrame(
    byte SystemId,
    byte ComponentId,
    byte Sequence,
    int MessageId,
    int Version,
    int PacketLength,
    bool IsSupported,
    byte[] Payload,
    byte[] RawPacket);

internal sealed class MavlinkCodec
{
    private readonly List<byte> _buffer = [];
    private int _sequence;
    private long _crcErrors;

    public long CrcErrors => Interlocked.Read(ref _crcErrors);

    public IEnumerable<MavlinkFrame> Feed(ReadOnlySpan<byte> bytes)
    {
        _buffer.AddRange(bytes.ToArray());
        var frames = new List<MavlinkFrame>();
        while (_buffer.Count > 0)
        {
            if (_buffer[0] is not (0xFD or 0xFE))
            {
                _buffer.RemoveAt(0);
                continue;
            }

            var v2 = _buffer[0] == 0xFD;
            var headerLength = v2 ? 10 : 6;
            if (_buffer.Count < headerLength) break;
            if (v2 && (_buffer[2] & ~1) != 0)
            {
                _buffer.RemoveAt(0);
                continue;
            }

            var payloadLength = _buffer[1];
            var length = headerLength + payloadLength + 2 + (v2 && (_buffer[2] & 1) != 0 ? 13 : 0);
            if (_buffer.Count < length) break;

            var id = v2 ? _buffer[7] | _buffer[8] << 8 | _buffer[9] << 16 : _buffer[5];
            var crcExtra = CrcExtra(id);
            var packet = _buffer.Take(length).ToArray();
            var sequence = packet[v2 ? 4 : 2];
            var systemId = packet[v2 ? 5 : 3];
            var componentId = packet[v2 ? 6 : 4];

            if (crcExtra >= 0)
            {
                var checksum = Checksum(packet.AsSpan(1, headerLength + payloadLength - 1), (byte)crcExtra);
                var received = BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(headerLength + payloadLength));
                if (checksum != received)
                {
                    Interlocked.Increment(ref _crcErrors);
                    // Drop one byte rather than the whole apparent frame. This lets the parser
                    // recover if a corrupt length byte accidentally swallowed the next STX.
                    _buffer.RemoveAt(0);
                    continue;
                }
            }

            var payload = packet.AsSpan(headerLength, payloadLength).ToArray();
            if (v2 && crcExtra >= 0)
            {
                // MAVLink 2 omits trailing zero bytes, including within base fields.
                var (baseLength, fullLength) = PayloadLengths(id);
                var decodedLength = payloadLength > baseLength ? fullLength : baseLength;
                if (payload.Length < decodedLength) Array.Resize(ref payload, decodedLength);
            }

            frames.Add(new MavlinkFrame(
                systemId,
                componentId,
                sequence,
                id,
                v2 ? 2 : 1,
                length,
                crcExtra >= 0,
                payload,
                packet));
            _buffer.RemoveRange(0, length);
        }

        return frames;
    }

    public byte[] Heartbeat(int version) => Encode(0, [0, 0, 0, 0, 6, 8, 0, 0, 3], 50, version);

    public byte[] RequestParameters(byte systemId, byte componentId, int version) =>
        Encode(21, [systemId, componentId], 159, version);

    public byte[] RequestParameter(byte systemId, byte componentId, string name, int version)
    {
        var payload = new byte[20];
        BinaryPrimitives.WriteInt16LittleEndian(payload.AsSpan(0, 2), -1);
        payload[2] = systemId;
        payload[3] = componentId;
        WriteParameterName(payload.AsSpan(4, 16), name);
        return Encode(20, payload, 214, version);
    }

    public byte[] RequestParameterByIndex(byte systemId, byte componentId, short index, int version)
    {
        var payload = new byte[20];
        BinaryPrimitives.WriteInt16LittleEndian(payload.AsSpan(0, 2), index);
        payload[2] = systemId;
        payload[3] = componentId;
        return Encode(20, payload, 214, version);
    }

    public byte[] SetParameter(byte systemId, byte componentId, string name, float wireValue, byte paramType, int version)
    {
        var payload = new byte[23];
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(0, 4), wireValue);
        payload[4] = systemId;
        payload[5] = componentId;
        WriteParameterName(payload.AsSpan(6, 16), name);
        payload[22] = paramType;
        return Encode(23, payload, 168, version);
    }

    public byte[] RequestDataStream(byte systemId, byte componentId, byte streamId, ushort rateHz, int version)
    {
        var payload = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(0, 2), rateHz);
        payload[2] = systemId;
        payload[3] = componentId;
        payload[4] = streamId;
        payload[5] = 1;
        return Encode(66, payload, 148, version);
    }

    // MAVLink common message 70: RC_CHANNELS_OVERRIDE. The first eight raw channels
    // use 0 to release; extension channels 9-18 use 65534. Unused fields in a
    // normal command should be 65535, rather than an accidental zero override.
    public byte[] RcChannelsOverride(byte targetSystem, byte targetComponent, ReadOnlySpan<ushort> channels, int version)
    {
        if (channels.Length != 18) throw new ArgumentException("An RC override frame needs 18 channel fields.", nameof(channels));
        var payload = new byte[38];
        for (var i = 0; i < 8; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(2 * i, 2), channels[i]);
        payload[16] = targetSystem;
        payload[17] = targetComponent;
        for (var i = 8; i < 18; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(18 + (i - 8) * 2, 2), channels[i]);
        return Encode(70, payload, 124, version);
    }

    public byte[] SetMessageInterval(byte systemId, byte componentId, int messageId, int intervalUs, int version, byte confirmation = 0) =>
        CommandLong(systemId, componentId, 511, messageId, intervalUs, 0, 0, 0, 0, 0, version, confirmation);

    public byte[] RequestMessage(byte systemId, byte componentId, int messageId, int version, byte confirmation = 0) =>
        CommandLong(systemId, componentId, 512, messageId, 0, 0, 0, 0, 0, 0, version, confirmation);

    public byte[] RebootAutopilot(byte systemId, byte componentId, int version, byte confirmation = 0) =>
        CommandLong(systemId, componentId, 246, 1, 0, 0, 0, 0, 0, 0, version, confirmation);

    public byte[] FileTransferProtocol(byte systemId, byte componentId, ReadOnlySpan<byte> ftpPayload, int version)
    {
        if (ftpPayload.Length > 251)
            throw new ArgumentOutOfRangeException(nameof(ftpPayload), "MAVLink FILE_TRANSFER_PROTOCOL payload is limited to 251 bytes.");

        var payload = new byte[254];
        payload[0] = 0; // target_network: local MAVLink network
        payload[1] = systemId;
        payload[2] = componentId;
        ftpPayload.CopyTo(payload.AsSpan(3));
        return Encode(110, payload, 84, version);
    }

    public byte[] CommandLong(byte systemId, byte componentId, ushort command,
        float param1, float param2, float param3, float param4, float param5, float param6, float param7,
        int version, byte confirmation)
    {
        var payload = new byte[33];
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(0), param1);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(4), param2);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(8), param3);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(12), param4);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(16), param5);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(20), param6);
        BinaryPrimitives.WriteSingleLittleEndian(payload.AsSpan(24), param7);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(28), command);
        payload[30] = systemId;
        payload[31] = componentId;
        payload[32] = confirmation;
        return Encode(76, payload, 152, version);
    }

    /// <summary>ArduPilot CAN_FRAME (386): uint32 raw id, target system/component, zero-based bus, length, eight data bytes.</summary>
    public byte[] CanFrame(byte systemId, byte componentId, byte bus, uint rawIdentifier, ReadOnlySpan<byte> bytes, int version)
    {
        if (version < 2) throw new NotSupportedException("DroneCAN commands require MAVLink 2.");
        if (bus > 2 || bytes.Length is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(bytes));
        var payload = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(payload, rawIdentifier);
        payload[4] = systemId;
        payload[5] = componentId;
        payload[6] = bus;
        payload[7] = (byte)bytes.Length;
        bytes.CopyTo(payload.AsSpan(8));
        if (!MavlinkDialect.TryGet(386, out var definition))
            throw new NotSupportedException("CAN_FRAME is absent from the loaded MAVLink dialect.");
        return Encode(386, payload, definition.CrcExtra, version);
    }

    private byte[] Encode(int messageId, byte[] payload, byte crcExtra, int version)
    {
        if (messageId is < 0 or > 0xFFFFFF) throw new ArgumentOutOfRangeException(nameof(messageId));
        if (version == 1)
        {
            if (messageId > byte.MaxValue) throw new NotSupportedException("MAVLink 1 cannot encode 24-bit message IDs.");
            var v1 = new byte[6 + payload.Length + 2];
            v1[0] = 0xFE;
            v1[1] = (byte)payload.Length;
            v1[2] = unchecked((byte)Interlocked.Increment(ref _sequence));
            v1[3] = 255;
            v1[4] = 190;
            v1[5] = (byte)messageId;
            payload.CopyTo(v1, 6);
            BinaryPrimitives.WriteUInt16LittleEndian(v1.AsSpan(6 + payload.Length),
                Checksum(v1.AsSpan(1, 5 + payload.Length), crcExtra));
            return v1;
        }

        var packet = new byte[10 + payload.Length + 2];
        packet[0] = 0xFD;
        packet[1] = (byte)payload.Length;
        packet[4] = unchecked((byte)Interlocked.Increment(ref _sequence));
        packet[5] = 255;
        packet[6] = 190;
        packet[7] = (byte)messageId;
        packet[8] = (byte)(messageId >> 8);
        packet[9] = (byte)(messageId >> 16);
        payload.CopyTo(packet, 10);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(10 + payload.Length),
            Checksum(packet.AsSpan(1, 9 + payload.Length), crcExtra));
        return packet;
    }

    private static void WriteParameterName(Span<byte> destination, string name)
    {
        if (name.Length > 16) throw new ArgumentOutOfRangeException(nameof(name), "MAVLink parameter names are at most 16 ASCII characters.");
        destination.Clear();
        var bytes = Encoding.ASCII.GetBytes(name);
        bytes.CopyTo(destination);
    }

    private static (int Base, int Full) PayloadLengths(int id) => MavlinkDialect.TryGet(id, out var definition)
        ? (definition.BaseLength, definition.FullLength) : (0, 0);

    private static int CrcExtra(int id) => MavlinkDialect.TryGet(id, out var definition) ? definition.CrcExtra : -1;

    private static ushort Checksum(ReadOnlySpan<byte> bytes, byte extra)
    {
        ushort crc = 0xffff;
        foreach (var value in bytes) Accumulate(ref crc, value);
        Accumulate(ref crc, extra);
        return crc;
    }

    private static void Accumulate(ref ushort crc, byte value)
    {
        var tmp = (byte)(value ^ (crc & 0xff));
        tmp ^= (byte)(tmp << 4);
        crc = (ushort)((crc >> 8) ^ (tmp << 8) ^ (tmp << 3) ^ (tmp >> 4));
    }
}
