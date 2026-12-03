#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Models;

namespace Vektor.Desktop.ViewModels;

internal readonly record struct RouteDraftChange(int Slot, string Source, string Destination, string ExpectedSource, string ExpectedDestination);

public sealed partial class RoutingViewModel
{
    internal object[] CaptureMcpRoutes(bool pendingOnly = false) => Routes
        .Where(row => !pendingOnly || row.Modified)
        .Select(row =>
        {
            var confirmed = HasVehicleSnapshot ? VehicleRouteCodes(row.Slot) : ((int Source, int Destination)?)null;
            return (object)new
            {
                row.Slot, row.Source, row.Destination, row.Modified, row.IsDraft, row.Status, row.StatusDetail,
                confirmedSource = confirmed is { } codes ? DecodeSource(codes.Source) : null,
                confirmedDestination = confirmed is { } values ? DecodeDestination(values.Destination) : null
            };
        }).ToArray();

    internal void StageMcpRoutes(IReadOnlyList<RouteDraftChange> changes)
    {
        if (!CanEdit || _syncing || _functions?.HasPendingChanges == true)
            throw new InvalidOperationException("Wait for idle, editable Router and Functions with a complete vehicle route snapshot.");
        if (changes.Count is < 1 or > 32 || changes.Select(change => change.Slot).Distinct().Count() != changes.Count)
            throw new ArgumentException("Supply 1–32 unique route slots.");

        // These copies have no UI subscriptions. Validation must finish before any real row changes.
        var proposed = Routes.Select(row => new RouteRow
        {
            Slot = row.Slot, Source = row.Source, Destination = row.Destination, Modified = row.Modified, IsDraft = row.IsDraft
        }).ToArray();
        foreach (var change in changes)
        {
            if (change.Slot is < 1 or > 32) throw new ArgumentException("Route slot must be in 1..32.");
            var current = Routes[change.Slot - 1];
            if (current.Source != change.ExpectedSource || current.Destination != change.ExpectedDestination)
                throw new InvalidOperationException($"Route {change.Slot} changed. Read routes again before staging.");
            // Exact names from discovery avoid encodable aliases that are absent from the UI graph.
            if (!current.AllSourceOptions.Any(option => option.Name == change.Source) ||
                !current.AllDestinationOptions.Any(option => option.Name == change.Destination) ||
                !TryEncodeSource(change.Source, out _) || !TryEncodeDestination(change.Destination, out _))
                throw new ArgumentException($"Route {change.Slot}: unknown endpoint. Use list_route_endpoints.");
            var row = proposed[change.Slot - 1];
            row.Source = change.Source;
            row.Destination = change.Destination;
            row.IsDraft = false;
            UpdateModified(row);
        }
        var validation = ValidateRouteRows(proposed);
        if (validation.Invalid + validation.Conflicts + validation.Cycles + validation.IncompletePending > 0)
            throw new ArgumentException("Proposed routing is invalid: " + string.Join("; ", proposed
                .Where(row => row.HasProblem || row.IsIncompleteStatus)
                .Select(row => $"RT{row.Slot}: {row.StatusDetail}")));

        _syncing = true;
        try
        {
            foreach (var change in changes)
            {
                var row = Routes[change.Slot - 1];
                row.Source = change.Source;
                row.Destination = change.Destination;
                row.IsDraft = false;
                UpdateModified(row);
                _functionAutoCommitSlots.Remove(row.Slot);
            }
            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
            RefreshLiveValues();
        }
        finally { _syncing = false; }
        SyncStatus = "MCP staged route drafts. Review in Router and Apply there to write.";
        RefreshActionState();
    }
}
#endif
