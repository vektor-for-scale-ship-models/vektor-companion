#if VEKTOR_DESKTOP_HOST
namespace Vektor.Desktop.ViewModels;

internal readonly record struct TelemetryMappingDraft(int Slot, short SourceId, short ExpectedSourceId);

public sealed partial class HardwareTelemetryViewModel
{
    internal void StageMcpMappings(IReadOnlyList<TelemetryMappingDraft> changes)
    {
        if (!HasSnapshot || !CanEditMappings || IsBusy)
            throw new InvalidOperationException("Wait for an editable, idle receiver telemetry page with a complete vehicle mapping snapshot.");
        if (changes.Count is < 1 or > 65 || changes.Select(change => change.Slot).Distinct().Count() != changes.Count)
            throw new ArgumentException("Supply 1–65 unique mapping slots.");
        var validated = new List<(VtelSlotViewModel Row, short SourceId)>();
        foreach (var change in changes)
        {
            var row = Rows.SingleOrDefault(row => row.Slot.Number == change.Slot)
                ?? throw new ArgumentException($"Unknown telemetry slot: {change.Slot}");
            if (row.NeedsReadback || row.HasConflict)
                throw new InvalidOperationException($"{row.Parameter}: refresh or resolve the mapping conflict in the UI before staging.");
            if (row.Draft != change.ExpectedSourceId)
                throw new InvalidOperationException($"{row.Parameter}: draft changed. Read mappings again before staging.");
            if (!row.IsValid(change.SourceId))
                throw new ArgumentException($"{row.Parameter}: source is unknown or incompatible with the slot shape.");
            validated.Add((row, change.SourceId));
        }
        foreach (var (row, sourceId) in validated) row.SetDraft(sourceId);
        RefreshChoices();
        ClearFeedback();
        Notify();
    }
}
#endif
