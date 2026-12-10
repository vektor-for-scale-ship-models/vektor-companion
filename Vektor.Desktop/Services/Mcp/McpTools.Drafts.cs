#if VEKTOR_DESKTOP_HOST
using System.Text.Json;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Services.Mcp;

internal sealed partial class McpTools
{
    private void RequireIdleConfiguration()
    {
        if (!model.CanEditVehicleConfiguration || model.Parameters.IsWriting || model.Parameters.IsBulkImporting ||
            model.Parameters.IsDownloading || model.Routing.IsBusy)
            throw new InvalidOperationException("Wait for a ready vehicle and unlock configuration in the UI. Parameter and routing operations must be idle.");
    }

    private static JsonElement[] Changes(JsonElement args, int maximum)
    {
        if (!args.TryGetProperty("changes", out var changes) || changes.ValueKind != JsonValueKind.Array ||
            changes.GetArrayLength() < 1 || changes.GetArrayLength() > maximum)
            throw new ArgumentException($"changes must be an array of 1–{maximum} objects.");
        return changes.EnumerateArray().ToArray();
    }

    private static void CheckFields(JsonElement item, params string[] fields)
    {
        if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException("Each change must be an object.");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in item.EnumerateObject())
            if (!fields.Contains(property.Name) || !seen.Add(property.Name))
                throw new ArgumentException($"Unknown or duplicate field: {property.Name}");
        if (fields.Any(field => !seen.Contains(field))) throw new ArgumentException("Missing required change field.");
    }

    private DeviceParameter[] StageParameterDrafts(JsonElement[] changes)
    {
        RequireIdleConfiguration();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var validated = new List<(DeviceParameter Parameter, string Value)>();
        foreach (var change in changes)
        {
            CheckFields(change, "name", "value", "expected_value");
            var name = Text(change, "name");
            if (!names.Add(name)) throw new ArgumentException($"Duplicate parameter: {name}");
            var value = Text(change, "value");
            var expected = Text(change, "expected_value");
            var parameter = model.Parameters.Parameters.SingleOrDefault(parameter => parameter.Name == name)
                ?? throw new ArgumentException($"{name}: parameter is not advertised by this vehicle.");
            if (!parameter.IsEditable) throw new InvalidOperationException($"{name}: parameter is read only.");
            if (parameter.Value != expected) throw new InvalidOperationException($"{name}: draft changed. Read the parameter again before staging.");
            var preview = model.Parameters.PrepareImport([new ParameterImportEntry(name, value)]);
            if (preview.Skipped.Count > 0) throw new ArgumentException(string.Join(" ", preview.Skipped));
            if (ParameterMetadataCatalog.TryGetAdvisoryViolation(name, value, out var warning)) throw new ArgumentException(warning);
            validated.Add((parameter, preview.Changes.Count > 0 ? preview.Changes[0].Value : parameter.ConfirmedValue));
        }
        // No await or event pumping: every requested value has been checked before any draft changes.
        foreach (var (parameter, value) in validated)
        {
            parameter.Value = value;
            parameter.MarkModified();
        }
        return validated.Select(item => item.Parameter).ToArray();
    }

    private void ShowParameterDraft(DeviceParameter parameter, string search)
    {
        model.Parameters.SelectedGroup = model.Parameters.Groups.FirstOrDefault();
        model.Parameters.FavoritesOnly = false;
        model.Parameters.SearchText = search;
        model.Parameters.SelectedParameter = parameter;
    }

    private object StageParameters(JsonElement args)
    {
        var staged = StageParameterDrafts(Changes(args, 100));
        ShowParameterDraft(staged[0], "");
        model.ReportStatus($"MCP staged {staged.Length} parameter drafts. Review in Parameters and write there to apply.");
        return new { staged = true, writtenToDevice = false, parameters = staged.Select(Snapshot).ToArray(), reviewIn = "Parameters" };
    }

    private object StageRoutes(JsonElement args)
    {
        RequireIdleConfiguration();
        var changes = Changes(args, 32).Select(change =>
        {
            CheckFields(change, "slot", "source", "destination", "expected_source", "expected_destination");
            return new RouteDraftChange(Integer(change, "slot", 0, 1, 32), Text(change, "source"), Text(change, "destination"),
                Text(change, "expected_source"), Text(change, "expected_destination"));
        }).ToArray();
        model.Routing.StageMcpRoutes(changes);
        model.ReportStatus($"MCP staged {changes.Length} route drafts. Review in Router and Apply there to write.");
        return new { staged = true, writtenToDevice = false, routes = model.Routing.CaptureMcpRoutes(), reviewIn = "Router" };
    }

    private object RouteEndpoints(JsonElement args)
    {
        var slot = Integer(args, "slot", 1, 1, 32);
        var row = model.Routing.Routes[slot - 1];
        return new
        {
            slot, model.Routing.HasVehicleSnapshot, canStage = model.CanEditVehicleConfiguration && model.Routing.CanEdit,
            sources = row.AllSourceOptions.Select(option => new { option.Name, option.Alias, option.IsAvailable }).ToArray(),
            destinations = row.AllDestinationOptions.Select(option => new { option.Name, option.Alias, option.IsAvailable }).ToArray(),
            note = "Use exact names. -- clears an endpoint; clear both to remove a route. Availability describes the current row; a combined batch may free occupied destinations. Discovery alone does not establish firmware support."
        };
    }

    private object PendingChanges(JsonElement args)
    {
        var offset = Integer(args, "offset", 0, 0, int.MaxValue);
        var limit = Integer(args, "limit", 50, 1, 100);
        var parameters = model.Parameters.Parameters.Where(parameter => parameter.Modified).ToArray();
        return new
        {
            capturedAt = DateTimeOffset.UtcNow, connectionState = model.ConnectionState.ToString(), model.IsConfigurationLocked,
            parameterTotal = parameters.Length, offset, parameters = parameters.Skip(offset).Take(limit).Select(Snapshot).ToArray(),
            model.Routing.HasVehicleSnapshot, routes = model.Routing.CaptureMcpRoutes(true),
            receiverTelemetryMappings = model.Hardware.Telemetry.Rows.Where(row => row.HasChanges && !model.Hardware.Telemetry.IsPreview)
                .Select(row => MappingSnapshot(row, false)).ToArray(),
            otherEditors = new
            {
                functions = model.Functions.PendingCount, pwm = model.PwmParameters.PendingWriteCount,
                propulsion = model.VspParameters.PendingWriteCount, serial = model.Hardware.SerialManager.PendingWriteCount,
                receiverTelemetry = model.Hardware.Telemetry.PendingWriteCount,
                timedAction = new { model.Sequencer.TimedAction.IsDirty, model.Sequencer.TimedAction.IsBusy }
            },
            model.PendingChangesSummary,
            note = "Parameter, route and receiver telemetry drafts are detailed here. Other editors are counts only and may include automatic or in-flight writes. Review each editor in the UI."
        };
    }
}
#endif
