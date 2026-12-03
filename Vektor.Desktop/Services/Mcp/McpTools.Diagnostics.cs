#if VEKTOR_DESKTOP_HOST
using System.Text.Json;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Services.Mcp;

internal sealed partial class McpTools
{
    private object Telemetry(JsonElement args)
    {
        var now = DateTimeOffset.UtcNow;
        var readings = model.Hardware.Rpm.Sensors.SelectMany(sensor => sensor.CaptureReadings(now, model.IsVehicleReady))
            .Concat(model.Hardware.Energy.Voltages.Select(voltage => voltage.CaptureReading(now, model.IsVehicleReady))).ToArray();
        if (args.TryGetProperty("source", out _))
        {
            var source = Text(args, "source");
            readings = readings.Where(reading => reading.Source == source).ToArray();
            if (readings.Length == 0) throw new ArgumentException("Unknown source. Omit source to list available telemetry signals.");
        }
        return new
        {
            capturedAt = now, connectionState = model.ConnectionState.ToString(), sessionReady = model.IsVehicleReady, readings,
            note = "IRQ readings are instantaneous sampled magnet levels, not pulse counts or sensor health. Voltages already include firmware divider correction."
        };
    }

    private object SignalHistory(JsonElement args)
    {
        var source = Text(args, "source");
        var seconds = Integer(args, "seconds", 30, 1, 30);
        var limit = Integer(args, "limit", 200, 1, 500);
        var sensor = model.Hardware.Rpm.Sensors.FirstOrDefault(sensor => sensor.Key == source || sensor.DetectionKey == source)
            ?? throw new ArgumentException("History is available for VRPM1_RPM, VRPM2_RPM, VRPM1_IRQ and VRPM2_IRQ only.");
        var history = source == sensor.Key ? sensor.SpeedHistory : sensor.DetectionHistory;
        var now = DateTimeOffset.UtcNow;
        var samples = history.Samples.Where(sample => sample.ReceivedAt >= now.AddSeconds(-seconds) && sample.ReceivedAt <= now).ToArray();
        return new
        {
            capturedAt = now, connectionState = model.ConnectionState.ToString(), sessionReady = model.IsVehicleReady,
            source, unit = source == sensor.Key ? "rpm" : "boolean", seconds,
            total = samples.Length, truncated = samples.Length > limit, samples = samples.TakeLast(limit).ToArray(),
            note = "Historical samples only. Null values are invalid observations, not zero. History is bounded to 30 seconds and resets with the session."
        };
    }

    private object ValidateConfiguration()
    {
        var issues = new List<object>();
        void Issue(string severity, string code, string subject, string detail) => issues.Add(new { severity, code, subject, detail });
        if (!model.IsVehicleReady)
            Issue("warning", "session_not_ready", "connection", "Cached configuration cannot establish current device readiness.");
        if (!model.Parameters.IsComplete)
            Issue("warning", "parameters_incomplete", "parameters", "The advertised parameter snapshot is incomplete.");
        if (!model.Routing.HasVehicleSnapshot)
            Issue("warning", "routes_unconfirmed", "routing", "Routes are local UI state without a confirmed vehicle snapshot.");
        if (model.Parameters.IsWriting || model.Parameters.IsDownloading || model.Parameters.IsBulkImporting)
            Issue("warning", "parameters_busy", "parameters", "Parameter operations are in progress; audit again after completion.");
        foreach (var row in model.Routing.Routes.Where(row => row.HasProblem || row.IsIncompleteStatus || row.Status == "Dormant"))
            Issue(row.HasProblem ? "error" : "warning", "route_" + row.Status.ToLowerInvariant(), "route:" + row.SlotDisplay, row.StatusDetail);

        var drafts = model.Parameters.Parameters.Where(parameter => parameter.Modified).ToArray();
        foreach (var parameter in drafts)
        {
            var preview = model.Parameters.PrepareImport([new ParameterImportEntry(parameter.Name, parameter.Value)]);
            foreach (var error in preview.Skipped) Issue("error", "invalid_parameter_draft", parameter.Name, error);
            // Check directly as well: import previews omit advisories for values equal to confirmed state.
            if (ParameterMetadataCatalog.TryGetAdvisoryViolation(parameter.Name, parameter.Value, out var warning))
                Issue("warning", "parameter_metadata", parameter.Name, warning);
        }
        return new
        {
            capturedAt = DateTimeOffset.UtcNow, connectionState = model.ConnectionState.ToString(),
            model.IsVehicleReady, model.Parameters.IsComplete, model.Routing.HasVehicleSnapshot,
            coverage = new[] { "Current UI route validation (including local edits)", "Pending parameter draft types and bundled metadata" },
            limitations = new[] { "Does not validate physical wiring, sensor health, all confirmed parameter values, or commissioning completeness.",
                "Does not infer required routes for every vessel layout. Bundled metadata does not establish firmware support." },
            checkedRouteCount = model.Routing.Routes.Count, checkedParameterDraftCount = drafts.Length,
            issueCount = issues.Count, issues, model.PendingChangesSummary,
            writtenToDevice = false
        };
    }
}
#endif
