namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private async Task RefreshSequencerParameterDiscoveryAsync()
    {
        if (!CanRefreshParameterSnapshot() || Parameters.PendingWriteCount != 0 || PwmParameters.HasPendingWrites ||
            Hardware.SerialManager.HasPendingChanges || Hardware.Telemetry.HasPendingChanges)
            throw new InvalidOperationException("Sequencer activation changed. Finish other pending edits, then refresh parameters to update sequencer discovery.");
        // SEQ_ENABLE changes enumeration. Preserve unsent Router edits while refreshing
        // the authoritative parameter set; activation is not a request to discard routes.
        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        var drafts = Routing.Routes.Where(r => r.Modified)
            .Select(r => (r.Slot, r.Source, r.Destination)).ToArray();
        await RefreshParametersAsync();
        if (!IsCurrentVehicleSession(generation)) return;
        foreach (var draft in drafts)
        {
            var row = Routing.Routes[draft.Slot - 1];
            row.Source = draft.Source; row.Destination = draft.Destination;
        }
    }
}
