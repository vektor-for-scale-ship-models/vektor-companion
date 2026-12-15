using System.Text;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.Services;

// Vektor2 firmware v4: ordinary parameters and opaque runtime revisions.
internal static class VektorSequencerProtocol
{
    public static string Output(int lane) => $"SEQ{lane}.OUT";
    public static SequencerDocument Empty() => new()
    {
        Lanes = Enumerable.Range(0, 16).Select(_ => new SequenceLane { IdleValue = 1500 }).ToList()
    };

    // A revision is an opaque telemetry counter, not a document checksum.
    public static (SequencerDocument Document, uint Revision) FromParameters(IReadOnlyDictionary<string, int> values, SequencerCapabilities caps)
    {
        int Read(string key) => values.TryGetValue(key, out var value) ? value : throw new InvalidDataException($"Missing sequencer parameter {key}.");
        bool Flag(string key) => Read(key) switch { 0 => false, 1 => true, _ => throw new InvalidDataException($"Invalid flag {key}.") };
        var document = Empty();
        document.Expanded = caps.LaneCount > 4;
        document.TelemetryHz = Read("SEQ_HZ_TEL");
        for (var n = 0; n < caps.LaneCount; n++)
        {
            var lane = document.Lanes[n]; var prefix = $"SEQ{n + 1}_";
            lane.Enabled = Flag(prefix + "ENABLE");
            lane.Output = (SequenceOutputKind)Read(prefix + "TYPE");
            lane.Independent = Flag(prefix + "CLOCK");
            lane.IdleValue = Read(prefix + "IDLE");
            lane.Autostart = Flag(prefix + "AUTOSTART");
            lane.Repeat = Flag(prefix + "REPEAT");
            var name = new byte[12];
            for (var part = 0; part < 4; part++)
            {
                var packed = Read(prefix + $"NAME{part + 1}");
                if (packed is < 0 or > 0xffffff) throw new InvalidDataException("Invalid packed track name.");
                for (var i = 0; i < 3; i++) name[part * 3 + i] = (byte)(packed >> (i * 8));
            }
            lane.Name = Encoding.ASCII.GetString(name).TrimEnd('\0');
        }
        var ordered = new Dictionary<(int Lane, int Position), SequenceBlock>();
        for (var slot = 1; slot <= caps.TotalBlocks; slot++)
        {
            var prefix = $"SEQB_{slot}_"; var lane = Read(prefix + "LANE");
            // Hidden-track blocks remain saved, but are excluded from playback.
            if (lane == 0 || lane > caps.LaneCount) continue;
            var pos = Read(prefix + "POS");
            var kind = (SequenceBlockKind)Read(prefix + "TYPE");
            if (kind != SequenceBlockKind.Ramp && Read(prefix + "FROM") != 0 || kind == SequenceBlockKind.Wait && Read(prefix + "TO") != 0)
                throw new InvalidDataException("Invalid unused block value.");
            if (lane < 0 || pos < 1 || pos > caps.BlocksPerLane || !ordered.TryAdd((lane, pos),
                new SequenceBlock(kind, Read(prefix + "DUR"), Read(prefix + "FROM"), Read(prefix + "TO")) { Slot = slot }))
                throw new InvalidDataException("Invalid or duplicate block position.");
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
        Validate(document, caps); return (document, 0);
    }

    public static SequencerDocument Canonical(SequencerDocument document, SequencerCapabilities caps, IEnumerable<int>? reservedSlots = null)
    {
        Validate(document, caps);
        var copy = Empty();
        copy.Expanded = document.Expanded;
        copy.TelemetryHz = document.TelemetryHz;
        var used = new HashSet<int>(reservedSlots ?? []);
        var assigned = new Dictionary<(int Lane, int Position), int>();
        // Preserve surviving slot IDs, then allocate unused IDs; never reuse hidden owners.
        for (var n = 0; n < caps.LaneCount; n++)
        for (var pos = 0; pos < document.Lanes[n].Blocks.Count; pos++)
        {
            var slot = document.Lanes[n].Blocks[pos].Slot;
            if (slot > 0 && slot <= caps.TotalBlocks && used.Add(slot)) assigned[(n, pos)] = slot;
        }
        for (var n = 0; n < caps.LaneCount; n++)
        {
            var lane = document.Lanes[n];
            var target = new SequenceLane { Name = lane.Name, Enabled = lane.Enabled, Independent = lane.Independent,
                Autostart = lane.Autostart, Repeat = lane.Repeat, Output = lane.Output, IdleValue = lane.IdleValue };
            copy.Lanes[n] = target;
            for (var pos = 0; pos < lane.Blocks.Count; pos++)
            {
                var b = lane.Blocks[pos];
                if (!assigned.TryGetValue((n, pos), out var slot))
                {
                    slot = Enumerable.Range(1, caps.TotalBlocks).FirstOrDefault(i => !used.Contains(i));
                    if (slot == 0) throw new InvalidDataException("No free exposed block slots. Increase capacity or expose tracks that own hidden blocks.");
                    used.Add(slot);
                }
                target.Blocks.Add(b with { Slot = slot, From = b.Kind == SequenceBlockKind.Ramp ? b.From : 0,
                    To = b.Kind == SequenceBlockKind.Wait ? 0 : b.To });
            }
        }
        return copy;
    }

    // Use the canonical pool allocation so feedback names the same parameters as firmware.
    public static Dictionary<string, string> ParameterValues(SequencerDocument document, SequencerCapabilities caps)
    {
        var canonical = Canonical(document, caps);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        void Put(string key, int value) => values[key] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Put("SEQ_HZ_TEL", canonical.TelemetryHz);
        for (var n = 0; n < caps.LaneCount; n++)
        {
            var lane = canonical.Lanes[n]; var prefix = $"SEQ{n + 1}_";
            Put(prefix + "ENABLE", lane.Enabled ? 1 : 0); Put(prefix + "TYPE", (int)lane.Output);
            Put(prefix + "CLOCK", lane.Independent ? 1 : 0); Put(prefix + "IDLE", lane.IdleValue);
            Put(prefix + "AUTOSTART", lane.Autostart ? 1 : 0); Put(prefix + "REPEAT", lane.Repeat ? 1 : 0);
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
        if (document.Lanes.Count != 16 || document.Lanes.Count < caps.LaneCount || document.TelemetryHz is < 0 or > 10 ||
            document.Lanes.Skip(caps.LaneCount).Any(l => l.Enabled || l.Autostart || l.Repeat || l.Blocks.Count > 0) ||
            document.Lanes.Sum(l => l.Blocks.Count) > caps.TotalBlocks) throw new InvalidDataException("The draft exceeds the device capacity.");
        if (document.Lanes.Take(caps.LaneCount).Where(l => l.Enabled && !l.Independent).Select(l => l.Autostart).Distinct().Count() > 1)
            throw new InvalidDataException("All enabled shared tracks must use the same start mode.");
        foreach (var lane in document.Lanes.Take(caps.LaneCount))
        {
            bool Value(int n) => lane.Output == SequenceOutputKind.Binary ? n is 0 or 1 : n is >= 1000 and <= 2000;
            if (!Enum.IsDefined(lane.Output) || !Value(lane.IdleValue) || lane.Name.Length > 12 || lane.Name.Any(c => c < 32 || c > 126) || lane.Blocks.Count > caps.BlocksPerLane)
                throw new InvalidDataException("Lane names allow at most 12 printable ASCII characters; check lane values and block count.");

            foreach (var block in lane.Blocks)
                if (!Enum.IsDefined(block.Kind) || block.DurationMs is < 100 or > 60000 ||
                    (block.Kind != SequenceBlockKind.Wait && !Value(block.To)) ||
                    (block.Kind == SequenceBlockKind.Ramp && (lane.Output == SequenceOutputKind.Binary || !Value(block.From))))
                    throw new InvalidDataException("Invalid block type, duration or output value.");
        }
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
        if (value.Name != "VS_END")
        {
            var name = value.Name;
            if (name is "VS_REV" or "VS_STATE" or "VS_SHARED" ||
                (name.StartsWith("VSL", StringComparison.Ordinal) && name.Length >= 7 && name[5] == '_' &&
                 int.TryParse(name.AsSpan(3, 2), out var track) && track >= 1 && track <= lanes &&
                 name[6..] is "OUT" or "BLK" or "TIME" or "EL" or "RUN"))
            {
                if (!_fields.TryAdd(name, bits)) Reset();
            }
            return null;
        }
        _open = false;
        if (bits != _serial || !_fields.TryGetValue("VS_REV", out var revision) || !_fields.TryGetValue("VS_STATE", out var state) || !_fields.TryGetValue("VS_SHARED", out var shared)) return null;
        var count = _fields.Keys.Count(k => k.StartsWith("VSL", StringComparison.Ordinal) && k.EndsWith("_OUT", StringComparison.Ordinal));
        if (count != ((state & 1) != 0 ? lanes : 0) || _fields.Count != 3 + count * 5) return null;
        var rows = new SequencerLaneFrame[count];
        for (var i = 0; i < count; i++)
        {
            var prefix = $"VSL{i + 1:00}_";
            if (!_fields.TryGetValue(prefix + "OUT", out var output) || !_fields.TryGetValue(prefix + "BLK", out var block) ||
                !_fields.TryGetValue(prefix + "TIME", out var time) || !_fields.TryGetValue(prefix + "EL", out var elapsed) || !_fields.TryGetValue(prefix + "RUN", out var run)) return null;
            rows[i] = new(output, block, time, elapsed, run);
        }
        return new(_serial, _time, revision, state, shared, rows);
    }
}
