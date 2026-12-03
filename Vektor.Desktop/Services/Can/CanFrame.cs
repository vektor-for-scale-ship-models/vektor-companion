using System.Buffers.Binary;

namespace Vektor.Desktop.Services.Can;

/// <summary>Read-only CAN frame forwarded by an ArduPilot vehicle over MAVLink 2.</summary>
public sealed record CanFrame(
    DateTimeOffset ReceivedAt, byte Bus, uint Id, bool Extended, bool Remote,
    bool Error, bool CanFd, byte Dlc, byte[] Data)
{
    public string BusLabel => $"CAN{Bus + 1}";
    public string IdHex => Extended ? $"0x{Id:X8}" : $"0x{Id:X3}";
    public string Kind => $"{(CanFd ? "FD" : "CAN")} {(Extended ? "EXT" : "STD")}{(Remote ? " RTR" : "")}{(Error ? " ERR" : "")}";
    public string BytesHex => Convert.ToHexString(Data);
    public int Length => Data.Length;
}

/// <summary>
/// CAN_FRAME (386) and CANFD_FRAME (387) have the same eight-byte MAVLink prefix:
/// uint32 id, uint8 target_sys, target_comp, zero-based bus, byte length, then data.
/// ArduPilot forwards the *byte count* in len, not the encoded CAN-FD DLC.
/// </summary>
public static class MavlinkCanFrameCodec
{
    private const uint ExtendedFlag = 0x80000000;
    private const uint RemoteFlag = 0x40000000;
    private const uint ErrorFlag = 0x20000000;
    private const uint IdMask = 0x1FFFFFFF;
    private static readonly int[] FdLengths = [0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 16, 20, 24, 32, 48, 64];

    public static bool TryDecode(int messageId, ReadOnlySpan<byte> payload, DateTimeOffset receivedAt,
        byte groundSystemId, byte groundComponentId, out CanFrame? result)
    {
        result = null;
        if (messageId is not (386 or 387) || payload.Length < 8 ||
            payload[4] != groundSystemId || payload[5] != groundComponentId || payload[6] > 2)
            return false;
        var fd = messageId == 387;
        var length = (int)payload[7];
        var dlc = fd ? Array.IndexOf(FdLengths, length) : length;
        if (dlc < 0 || (!fd && length > 8) || payload.Length < 8 + length)
            return false;
        var rawId = BinaryPrimitives.ReadUInt32LittleEndian(payload);
        var extended = (rawId & ExtendedFlag) != 0;
        var id = rawId & IdMask;
        if (!extended && id > 0x7FF) return false;
        var remote = (rawId & RemoteFlag) != 0;
        var error = (rawId & ErrorFlag) != 0;
        // A remote request carries no data, regardless of its announced length.
        var data = remote ? Array.Empty<byte>() : payload.Slice(8, length).ToArray();
        result = new CanFrame(receivedAt, payload[6], id, extended, remote, error, fd, (byte)dlc, data);
        return true;
    }
}
