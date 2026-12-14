namespace Vektor.Desktop.Models;

internal enum SequenceBlockKind { Set, Ramp, Wait }
internal enum SequenceOutputKind { Servo, Binary }
internal enum SequenceEventKind { Input }

internal sealed record SequenceTrigger(SequenceEventKind Kind, int Input, bool Rising,
    string? Source = null, int Low = 1500, int High = 2000);
internal sealed record SequenceBlock(SequenceBlockKind Kind, int DurationMs, int From = 0, int To = 0)
{
    public int Slot { get; init; }
}

internal sealed class SequenceLane
{
    public string Name { get; set; } = "";
    public bool Enabled { get; set; }
    public bool Independent { get; set; }
    public bool Autostart { get; set; }
    public bool Repeat { get; set; }
    public SequenceTrigger? Trigger { get; set; }
    public int TriggerLow { get; set; } = 1500;
    public int TriggerHigh { get; set; } = 2000;
    public SequenceOutputKind Output { get; set; }
    public int IdleValue { get; set; }
    public List<SequenceBlock> Blocks { get; set; } = [];
}

internal sealed class SequencerDocument
{
    public bool Expanded { get; set; }
    public int TelemetryHz { get; set; } = 5;
    public bool HasUnappliedChanges { get; set; }
    // Local draft capacity; cleared when read from or saved to the controller.
    public int RequestedTracks { get; set; }
    public int RequestedBlocks { get; set; }
    public SequenceTrigger? SharedTrigger { get; set; }
    public int SharedTriggerLow { get; set; } = 1500;
    public int SharedTriggerHigh { get; set; } = 2000;
    public List<SequenceLane> Lanes { get; set; } = [];
}

internal sealed record SequencerCapabilities(int LaneCount, int BlocksPerLane, int TotalBlocks, int InputCount)
{
    public static SequencerCapabilities Light { get; } = new(4, 16, 48, 16);
    public static SequencerCapabilities Expanded { get; } = new(16, 32, 256, 16);
}
