using System.Buffers.Binary;
using System.Text;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.Services;

// Vektor2(7) / VSEQ.md interface 2, schema 3. Parameters are the saved configuration.
internal static class VektorSequencerProtocol
{
    public const ushort ControlCommand = 31010;
    public static string Output(int lane) => $"SEQ{lane}.OUT";
    public static string Trigger(int lane) => lane == 0 ? "SEQ.TRIGGER" : $"SEQ{lane}.TRIGGER";
    public static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = uint.MaxValue;
        for (var i = 0; i < data.Length; i++)
        {
            crc ^= i is >= 16 and < 20 ? (byte)0 : data[i];
            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0);
        }
        return ~crc;
    }

    public static byte[] Encode(SequencerDocument document, SequencerCapabilities caps, uint revision)
    {
        Validate(document, caps);
        var blocks = document.Lanes.Take(caps.LaneCount).SelectMany((lane, n) =>
            lane.Blocks.Select((block, position) => (Block: block, Lane: n + 1, Position: position + 1))).ToArray();
        var used = new HashSet<int>();
        var slots = new int[blocks.Length];
        // Reserve surviving IDs before assigning new blocks to free slots.
        for (var i = 0; i < blocks.Length; i++)
            if (blocks[i].Block.Slot is > 0 && blocks[i].Block.Slot <= caps.TotalBlocks && used.Add(blocks[i].Block.Slot))
                slots[i] = blocks[i].Block.Slot;
        for (var i = 0; i < blocks.Length; i++)
            if (slots[i] == 0)
            {
                slots[i] = Enumerable.Range(1, caps.TotalBlocks).First(n => !used.Contains(n));
                used.Add(slots[i]);
            }
        var bytes = new byte[26 + caps.LaneCount * 25 + blocks.Length * 11];
        using var stream = new MemoryStream(bytes);
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        writer.Write(Encoding.ASCII.GetBytes("VSEQ")); writer.Write((byte)3); writer.Write((byte)caps.LaneCount);
        writer.Write((ushort)blocks.Length); writer.Write((uint)bytes.Length); writer.Write(revision); writer.Write(0u);
        writer.Write((byte)document.TelemetryHz); WriteTrigger(writer, document.SharedTrigger, document.SharedTriggerLow, document.SharedTriggerHigh);
        for (var n = 0; n < caps.LaneCount; n++)
        {
            var lane = document.Lanes[n];
            writer.Write((byte)(n + 1)); writer.Write((byte)(lane.Enabled ? 1 : 0)); writer.Write((byte)lane.Output);
            writer.Write((byte)(lane.Independent ? 1 : 0)); writer.Write((ushort)lane.IdleValue);
            WriteTrigger(writer, lane.Independent ? lane.Trigger : null, lane.TriggerLow, lane.TriggerHigh);
            var name = new byte[12]; Encoding.ASCII.GetBytes(lane.Name).CopyTo(name, 0); writer.Write(name);
            writer.Write((byte)(lane.Autostart ? 1 : 0)); writer.Write((byte)(lane.Repeat ? 1 : 0));
        }
        foreach (var i in Enumerable.Range(0, blocks.Length).OrderBy(i => slots[i]))
        {
            var (block, lane, position) = blocks[i];
            writer.Write((ushort)slots[i]); writer.Write((byte)lane); writer.Write((byte)position); writer.Write((byte)block.Kind);
            writer.Write((ushort)block.DurationMs);
            writer.Write((ushort)(block.Kind == SequenceBlockKind.Ramp ? block.From : 0));
            writer.Write((ushort)(block.Kind != SequenceBlockKind.Wait ? block.To : 0));
        }
        writer.Flush(); BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), Crc(bytes));
        return bytes;
    }

    public static (SequencerDocument Document, uint Revision) Decode(byte[] bytes, SequencerCapabilities caps)
    {
        if (bytes.Length < 26 || !bytes.AsSpan(0, 4).SequenceEqual("VSEQ"u8) || bytes[4] != 3 ||
            bytes[5] > caps.LaneCount || BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)) != bytes.Length ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16)) != Crc(bytes)) throw new InvalidDataException("Invalid sequencer file header or checksum.");
        var count = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(6));
        if (count > caps.TotalBlocks || bytes.Length != 26 + bytes[5] * 25 + count * 11)
            throw new InvalidDataException("Invalid sequencer file size.");
        using var reader = new BinaryReader(new MemoryStream(bytes));
        reader.BaseStream.Position = 12; var revision = reader.ReadUInt32(); reader.ReadUInt32();
        var document = Empty(); document.Expanded = caps.LaneCount > 4;
        document.TelemetryHz = reader.ReadByte(); document.SharedTrigger = ReadTrigger(reader, out var sharedLow, out var sharedHigh);
        document.SharedTriggerLow = sharedLow; document.SharedTriggerHigh = sharedHigh;
        var lanes = new HashSet<int>(); var slots = new HashSet<int>();
        for (var i = 0; i < bytes[5]; i++)
        {
            var n = reader.ReadByte();
            if (n < 1 || n > caps.LaneCount || !lanes.Add(n)) throw new InvalidDataException("Invalid lane identity.");
            var lane = document.Lanes[n - 1]; var enabled = reader.ReadByte(); var type = reader.ReadByte(); var clock = reader.ReadByte();
            if (enabled > 1 || type > 1 || clock > 1) throw new InvalidDataException("Invalid lane configuration.");
            lane.Enabled = enabled == 1; lane.Output = (SequenceOutputKind)type; lane.Independent = clock == 1;
            lane.IdleValue = reader.ReadUInt16(); lane.Trigger = ReadTrigger(reader, out var low, out var high);
            lane.TriggerLow = low; lane.TriggerHigh = high;
            var name = reader.ReadBytes(12); var end = Array.IndexOf(name, (byte)0); if (end < 0) end = 12;
            if (name.Take(end).Any(b => b < 32 || b > 126) || name.Skip(end).Any(b => b != 0)) throw new InvalidDataException("Invalid lane name.");
            lane.Name = Encoding.ASCII.GetString(name, 0, end);
            {
                var autostart = reader.ReadByte();
                var repeat = reader.ReadByte();
                if (autostart > 1 || repeat > 1) throw new InvalidDataException("Invalid lane playback flag.");
                lane.Autostart = autostart == 1;
                lane.Repeat = repeat == 1;
            }
        }
        var ordered = new Dictionary<(int Lane, int Position), SequenceBlock>();
        for (var i = 0; i < count; i++)
        {
            var slot = reader.ReadUInt16(); var lane = reader.ReadByte(); var pos = reader.ReadByte(); var type = reader.ReadByte();
            var duration = reader.ReadUInt16(); var from = reader.ReadUInt16(); var to = reader.ReadUInt16();
            if (slot < 1 || slot > caps.TotalBlocks || !slots.Add(slot) || lane < 1 || lane > caps.LaneCount || pos < 1 || pos > caps.BlocksPerLane || type > 2 ||
                type != 1 && from != 0 || type == 2 && to != 0 ||
                !ordered.TryAdd((lane, pos), new SequenceBlock((SequenceBlockKind)type, duration, from, to) { Slot = slot }))
                throw new InvalidDataException("Invalid block identity or position.");
        }
        foreach (var group in ordered.GroupBy(p => p.Key.Lane))
        {
            var position = 1;
            foreach (var block in group.OrderBy(p => p.Key.Position))
            {
                if (block.Key.Position != position++) throw new InvalidDataException("Missing block position.");
                document.Lanes[group.Key - 1].Blocks.Add(block.Value);
            }
        }
        Validate(document, caps); return (document, revision);
    }

    public static SequencerDocument Empty() => new()
    {
        Lanes = Enumerable.Range(0, 16).Select(_ => new SequenceLane { IdleValue = 1500 }).ToList()
    };

    // Recreate the firmware's effective document, including disabled trigger bounds.
    // The revision is its schema-3 CRC with the revision field set to zero.
    public static (SequencerDocument Document, uint Revision) FromParameters(IReadOnlyDictionary<string, int> values, SequencerCapabilities caps)
    {
        int Read(string key) => values.TryGetValue(key, out var value) ? value : throw new InvalidDataException($"Missing sequencer parameter {key}.");
        var live = Enumerable.Range(1, caps.TotalBlocks).Where(n => Read($"SEQB_{n}_LANE") != 0).ToArray();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        void Byte(string key) => writer.Write(checked((byte)Read(key)));
        void Word(string key) => writer.Write(checked((ushort)Read(key)));
        void Trigger(string prefix) { Byte(prefix + "EDGE"); Word(prefix + "LOW"); Word(prefix + "HIGH"); }
        writer.Write("VSEQ"u8); writer.Write((byte)3); writer.Write((byte)caps.LaneCount);
        writer.Write((ushort)live.Length); writer.Write((uint)(26 + caps.LaneCount * 25 + live.Length * 11));
        writer.Write(0u); writer.Write(0u); Byte("SEQ_HZ_TEL"); Trigger("SEQ_");
        for (var lane = 1; lane <= caps.LaneCount; lane++)
        {
            var prefix = $"SEQ{lane}_";
            writer.Write((byte)lane); Byte(prefix + "ENABLE"); Byte(prefix + "TYPE"); Byte(prefix + "CLOCK");
            Word(prefix + "IDLE"); Trigger(prefix);
            for (var part = 1; part <= 4; part++)
            {
                var name = Read(prefix + $"NAME{part}");
                if (name is < 0 or > 0xffffff) throw new InvalidDataException("Invalid packed lane name.");
                writer.Write((byte)name); writer.Write((byte)(name >> 8)); writer.Write((byte)(name >> 16));
            }
            Byte(prefix + "AUTOSTART"); Byte(prefix + "REPEAT");
        }
        foreach (var slot in live)
        {
            var prefix = $"SEQB_{slot}_";
            writer.Write((ushort)slot); Byte(prefix + "LANE"); Byte(prefix + "POS"); Byte(prefix + "TYPE");
            Word(prefix + "DUR"); Word(prefix + "FROM"); Word(prefix + "TO");
        }
        writer.Flush(); var bytes = stream.ToArray(); var crc = Crc(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), crc);
        return (Decode(bytes, caps).Document, crc == 0 ? 1 : crc);
    }

    // Use the canonical pool allocation so feedback names the same parameters as firmware.
    public static Dictionary<string, string> ParameterValues(SequencerDocument document, SequencerCapabilities caps)
    {
        var canonical = Decode(Encode(document, caps, 0), caps).Document;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        void Put(string key, int value) => values[key] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        void TriggerValues(string prefix, SequenceTrigger? trigger, int low, int high)
        {
            Put(prefix + "EDGE", trigger == null ? 0 : trigger.Rising ? 1 : 2);
            Put(prefix + "LOW", trigger?.Low ?? low); Put(prefix + "HIGH", trigger?.High ?? high);
        }
        Put("SEQ_HZ_TEL", canonical.TelemetryHz); TriggerValues("SEQ_", canonical.SharedTrigger, canonical.SharedTriggerLow, canonical.SharedTriggerHigh);
        for (var n = 0; n < caps.LaneCount; n++)
        {
            var lane = canonical.Lanes[n]; var prefix = $"SEQ{n + 1}_";
            Put(prefix + "ENABLE", lane.Enabled ? 1 : 0); Put(prefix + "TYPE", (int)lane.Output);
            Put(prefix + "CLOCK", lane.Independent ? 1 : 0); Put(prefix + "IDLE", lane.IdleValue);
            Put(prefix + "AUTOSTART", lane.Autostart ? 1 : 0); Put(prefix + "REPEAT", lane.Repeat ? 1 : 0);
            TriggerValues(prefix, lane.Trigger, lane.TriggerLow, lane.TriggerHigh);
            var name = new byte[12]; Encoding.ASCII.GetBytes(lane.Name).CopyTo(name, 0);
            for (var part = 0; part < 4; part++)
                Put(prefix + $"NAME{part + 1}", name[part * 3] | name[part * 3 + 1] << 8 | name[part * 3 + 2] << 16);
        }
        var blocks = canonical.Lanes.Take(caps.LaneCount).SelectMany((lane, index) =>
            lane.Blocks.Select((block, position) => (Block: block, Lane: index + 1, Position: position + 1)))
            .ToDictionary(b => b.Block.Slot);
        for (var slot = 1; slot <= caps.TotalBlocks; slot++)
        {
            var exists = blocks.TryGetValue(slot, out var entry); var prefix = $"SEQB_{slot}_";
            Put(prefix + "LANE", exists ? entry.Lane : 0); Put(prefix + "POS", exists ? entry.Position : 0);
            Put(prefix + "TYPE", exists ? (int)entry.Block.Kind : 0); Put(prefix + "DUR", exists ? entry.Block.DurationMs : 0);
            Put(prefix + "FROM", exists ? entry.Block.From : 0); Put(prefix + "TO", exists ? entry.Block.To : 0);
        }
        return values;
    }

    public static void Validate(SequencerDocument document, SequencerCapabilities caps)
    {
        if (document.Lanes.Count < caps.LaneCount || document.TelemetryHz is < 0 or > 10 ||
            document.Lanes.Skip(caps.LaneCount).Any(l => l.Enabled || l.Autostart || l.Repeat || l.Blocks.Count > 0) ||
            document.Lanes.Sum(l => l.Blocks.Count) > caps.TotalBlocks) throw new InvalidDataException("The draft exceeds the device capacity.");
        ValidateTrigger(document.SharedTrigger);
        ValidateWindow(document.SharedTriggerLow, document.SharedTriggerHigh);
        foreach (var lane in document.Lanes.Take(caps.LaneCount))
        {
            bool Value(int n) => lane.Output == SequenceOutputKind.Binary ? n is 0 or 1 : n is >= 1000 and <= 2000;
            if (!Enum.IsDefined(lane.Output) || !Value(lane.IdleValue) || lane.Name.Length > 12 || lane.Name.Any(c => c < 32 || c > 126) || lane.Blocks.Count > caps.BlocksPerLane)
                throw new InvalidDataException("Lane names allow at most 12 printable ASCII characters; check lane values and block count.");
            ValidateTrigger(lane.Trigger);
            ValidateWindow(lane.TriggerLow, lane.TriggerHigh);
            if (!lane.Independent && lane.Trigger != null) throw new InvalidDataException("Shared lanes use the shared trigger.");
            foreach (var block in lane.Blocks)
                if (!Enum.IsDefined(block.Kind) || block.DurationMs is < 100 or > 60000 ||
                    (block.Kind != SequenceBlockKind.Wait && !Value(block.To)) ||
                    (block.Kind == SequenceBlockKind.Ramp && (lane.Output == SequenceOutputKind.Binary || !Value(block.From))))
                    throw new InvalidDataException("Invalid block type, duration or output value.");
        }
    }
    private static void ValidateTrigger(SequenceTrigger? t)
    {
        if (t != null) ValidateWindow(t.Low, t.High);
    }
    private static void ValidateWindow(int low, int high)
    {
        if (low < 800 || high > 2200 || low > high) throw new InvalidDataException("Trigger window must be within 800–2200 µs.");
    }
    private static void WriteTrigger(BinaryWriter writer, SequenceTrigger? trigger, int low, int high)
    {
        writer.Write((byte)(trigger == null ? 0 : trigger.Rising ? 1 : 2));
        writer.Write((ushort)(trigger?.Low ?? low)); writer.Write((ushort)(trigger?.High ?? high));
    }
    private static SequenceTrigger? ReadTrigger(BinaryReader reader, out int low, out int high)
    {
        var edge = reader.ReadByte(); low = reader.ReadUInt16(); high = reader.ReadUInt16();
        if (edge > 2 || low < 800 || high > 2200 || low > high) throw new InvalidDataException("Invalid trigger.");
        return edge == 0 ? null : new(SequenceEventKind.Input, 0, edge == 1, null, low, high);
    }
}

internal sealed record SequencerLaneFrame(uint Output, uint Block, uint Time, uint Elapsed, uint Run)
{
    public int Logical => (int)(Output & 65535);
    public int Pulse => (int)(Output >> 16);
    public int BlockSlot => (int)(Block & 511);
    public int Position => (int)((Block >> 9) & 63);
    public bool Holding => (Block & (1 << 15)) != 0;
    public int State => (int)((Block >> 16) & 7);
    public bool Valid => (Block & (1 << 19)) != 0;
    public int Reason => (int)((Block >> 21) & 15);
}
internal sealed record SequencerFrame(uint Serial, uint Time, uint Revision, uint State, uint SharedRun, SequencerLaneFrame[] Lanes);

internal sealed class SequencerFrameDecoder
{
    private readonly Dictionary<string, uint> _fields = new(StringComparer.Ordinal);
    private uint _time, _serial;
    private bool _open;
    public void Reset() { _open = false; _fields.Clear(); }
    public SequencerFrame? Accept(ReceivedNamedValueInt value, int lanes)
    {
        var bits = unchecked((uint)value.Value);
        if (value.Name == "VS_BEGIN") { Reset(); _open = true; _time = value.TimeBootMs; _serial = bits; return null; }
        if (!_open || value.TimeBootMs != _time) return null;
        if (value.Name != "VS_END") { _fields[value.Name] = bits; return null; }
        _open = false;
        if (bits != _serial || !_fields.TryGetValue("VS_REV", out var revision) || !_fields.TryGetValue("VS_STATE", out var state) || !_fields.TryGetValue("VS_SHARED", out var shared)) return null;
        var rows = new SequencerLaneFrame[lanes];
        for (var i = 0; i < lanes; i++)
        {
            var prefix = $"VSL{i + 1:00}_";
            if (!_fields.TryGetValue(prefix + "OUT", out var output) || !_fields.TryGetValue(prefix + "BLK", out var block) ||
                !_fields.TryGetValue(prefix + "TIME", out var time) || !_fields.TryGetValue(prefix + "EL", out var elapsed) || !_fields.TryGetValue(prefix + "RUN", out var run)) return null;
            rows[i] = new(output, block, time, elapsed, run);
        }
        return new(_serial, _time, revision, state, shared, rows);
    }
}
