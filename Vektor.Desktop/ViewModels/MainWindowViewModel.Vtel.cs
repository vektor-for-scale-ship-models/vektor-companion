using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private bool CanRefreshParameterSnapshot() =>
        CanUseCurrentVehicleSession() && !_vehicleSessionSyncing && !_parameterDownloadActive &&
        !Routing.IsBusy && !Functions.HasPendingChanges && !Parameters.IsWriting && !Parameters.IsBulkImporting &&
        !VspParameters.HasPendingWrites && !PwmParameters.IsWriting && !Hardware.SerialManager.IsWriting &&
        !Hardware.Telemetry.IsBusy;

    private Task RefreshTelemetryAsync()
    {
        if (CanRefreshParameterSnapshot() && !Routing.HasModifiedRoutes &&
            !Hardware.SerialManager.HasPendingChanges && Parameters.PendingWriteCount == 0)
            return RefreshParametersAsync();
        Hardware.Telemetry.SetFeedback("VtelBusy");
        return Task.CompletedTask;
    }

    private async Task ApplyTelemetryAsync()
    {
        var telemetry = Hardware.Telemetry;
        if (!telemetry.CanApply) return;
        if (!CanConfigureSerialPorts || _heartbeatDegraded || Routing.IsBusy || Routing.HasModifiedRoutes ||
            Functions.HasPendingChanges || Parameters.IsWriting || Parameters.IsBulkImporting ||
            VspParameters.HasPendingWrites || PwmParameters.HasPendingWrites || Hardware.SerialManager.IsWriting ||
            Sequencer.IsBusy)
        {
            telemetry.SetFeedback("VtelBusy");
            return;
        }

        // Fill i-BUS addresses before clearing them, and clear highest addresses first.
        var writes = telemetry.Rows.Where(row => row.HasChanges)
            .OrderBy(row => row.Slot.Protocol == VtelProtocol.IBus && row.Draft == 0)
            .ThenBy(row => row.Slot.Protocol == VtelProtocol.IBus && row.Draft == 0 ? -row.Slot.Number : row.Slot.Number)
            .Select(row => (Row: row, Before: row.Confirmed!.Value, After: row.Draft!.Value)).ToArray();
        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        telemetry.BeginWrite();
        var count = 0;
        var failedParameter = "";
        string? failure = null;
        try
        {
            foreach (var (row, before, after) in writes)
            {
                failedParameter = row.Parameter;
                if (!IsCurrentVehicleSession(generation)) return;
                if (!_parameterService.TryGet(row.Parameter, out var cached) ||
                    !HardwareTelemetryViewModel.TryDecode(cached, out var current))
                    throw new InvalidOperationException(VektorTelemetryCatalog.Text("VtelRefreshRequired"));

                if (current == after)
                {
                    row.CompleteAttempt(current, conflict: false);
                    count++;
                    continue;
                }
                if (current != before)
                {
                    telemetry.Receive(cached);
                    throw new InvalidOperationException(VektorTelemetryCatalog.Text("VtelSlotConflict"));
                }

                row.BeginAttempt();
                ReceivedParameter confirmed;
                try
                {
                    confirmed = await _parameterService.WriteAsync(row.Parameter, after);
                    if (!HardwareTelemetryViewModel.TryDecode(confirmed, out var id) || id != after)
                        throw new IOException(VektorTelemetryCatalog.Text("VtelSetUnconfirmed"));
                }
                catch (Exception error) when (IsCurrentVehicleSession(generation) &&
                    error is IOException or TimeoutException or InvalidOperationException)
                {
                    // A missed acknowledgement is ambiguous. Read back this slot before allowing a retry.
                    confirmed = await _parameterService.ReadAsync(row.Parameter, retries: 0);
                    if (!IsCurrentVehicleSession(generation)) return;
                    if (!HardwareTelemetryViewModel.TryDecode(confirmed, out var actual))
                        throw new IOException(VektorTelemetryCatalog.Text("VtelRefreshRequired"), error);
                    row.CompleteAttempt(actual, conflict: actual != before);
                    Parameters.Receive(confirmed);
                    if (actual != after)
                        throw new IOException(VektorTelemetryCatalog.Text("VtelDifferentReadback", actual, after), error);
                }

                if (!IsCurrentVehicleSession(generation)) return;
                row.CompleteAttempt(after, conflict: false);
                Parameters.Receive(confirmed);
                ChangeHistory.Record("Telemetry", row.Parameter, before, after);
                count++;
            }
        }
        catch (Exception error) when (error is IOException or TimeoutException or InvalidOperationException or OperationCanceledException)
        {
            failure = error.Message;
        }
        finally
        {
            if (IsCurrentVehicleSession(generation))
            {
                if (failure is null)
                    telemetry.EndWrite("VtelVerified", count);
                else
                    telemetry.EndWrite("VtelWriteStopped", count, failedParameter, failure);
            }
        }
    }
}
