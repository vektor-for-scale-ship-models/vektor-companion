using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed record DashboardValueSourceChoice(string Id, string Label, string Group = "App", string Kind = "App")
{
    public string DisplayLabel => string.IsNullOrWhiteSpace(Group) ? Label : $"{Group} · {Label}";
    public override string ToString() => DisplayLabel;
}

public readonly record struct DashboardValueReading(string Value, string Unit, DateTimeOffset UpdatedAt);

/// <summary>
/// Small dashboard-facing registry for scalar values. It contains a stable set of
/// application values and learns generic MAVLink fields from incoming packets.
/// The registry is intentionally read-only from the dashboard UI.
/// </summary>
public sealed class DashboardValueRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, DashboardValueSourceChoice> _choices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DashboardValueReading> _readings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IncomingMavlinkPacket> _latestPackets = new(StringComparer.Ordinal);
    private int _version;

    public DashboardValueRegistry()
    {
        SeedApplicationChoices();
    }

    public int Version
    {
        get { lock (_gate) return _version; }
    }

    public IReadOnlyList<DashboardValueSourceChoice> GetChoices()
    {
        lock (_gate)
        {
            return _choices.Values
                .OrderBy(choice => GroupOrder(choice.Group))
                .ThenBy(choice => choice.Label, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    public bool TryGet(string? id, out DashboardValueReading reading)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            reading = default;
            return false;
        }
        lock (_gate) return _readings.TryGetValue(id, out reading);
    }

    public void Publish(string id, string label, string value, string unit = "")
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label)) return;
        lock (_gate)
        {
            if (!_choices.TryGetValue(id, out var choice) || !string.Equals(choice.Label, label, StringComparison.Ordinal))
            {
                _choices[id] = new DashboardValueSourceChoice(id, label, GroupForId(id), KindForId(id));
                _version++;
            }
            _readings[id] = new DashboardValueReading(string.IsNullOrWhiteSpace(value) ? "—" : value, unit ?? string.Empty, DateTimeOffset.UtcNow);
        }
    }

    public void CaptureMavlink(IncomingMavlinkPacket packet)
    {
        // Reader-thread path stays intentionally cheap. Generic field decoding happens
        // on the existing 4 Hz status/UI cadence instead of on every packet.
        var parameter = MavlinkMessageInspector.ParameterName(packet);
        var key = $"{packet.SystemId}:{packet.ComponentId}:{packet.MessageId}:{parameter}";
        lock (_gate) _latestPackets[key] = packet;
    }

    public void FlushMavlink()
    {
        IncomingMavlinkPacket[] packets;
        lock (_gate)
        {
            packets = _latestPackets.Values.ToArray();
            _latestPackets.Clear();
        }

        foreach (var packet in packets)
        {
            var messageName = MavlinkMessageInspector.Name(packet.MessageId);
            var parameter = MavlinkMessageInspector.ParameterName(packet);
            IReadOnlyList<MavlinkInspectorField> fields;
            try { fields = MavlinkMessageInspector.Decode(packet); }
            catch { continue; }

            foreach (var field in fields)
            {
                if (string.IsNullOrWhiteSpace(field.Name)) continue;
                var parameterKey = string.IsNullOrWhiteSpace(parameter) ? "" : $":{parameter}";
                var id = $"mav:{packet.SystemId}:{packet.ComponentId}:{packet.MessageId}{parameterKey}:{field.Name}";
                var qualifier = string.IsNullOrWhiteSpace(parameter) ? messageName : $"{messageName} {parameter}";
                Publish(id, $"{qualifier} · {field.Name} [{packet.SystemId}/{packet.ComponentId}]", field.Value, field.Units);
            }
        }
    }

    public void ResetMavlinkReadings()
    {
        lock (_gate)
        {
            _latestPackets.Clear();
            foreach (var id in _readings.Keys.Where(id => id.StartsWith("mav:", StringComparison.Ordinal)).ToArray())
                _readings[id] = new DashboardValueReading("—", string.Empty, DateTimeOffset.MinValue);
        }
    }

    private static int GroupOrder(string group) => group switch
    {
        "System" => 0,
        "RC" => 1,
        "PWM" => 2,
        "VSP" => 3,
        "GPS" => 4,
        "MAVLink" => 5,
        _ => 6
    };


    private static string KindForId(string id) =>
        id.StartsWith("mav:", StringComparison.Ordinal) ? "Mavlink" : "App";
    private static string GroupForId(string id)
    {
        if (id.StartsWith("app:rc", StringComparison.Ordinal)) return "RC";
        if (id.StartsWith("app:pwm", StringComparison.Ordinal)) return "PWM";
        if (id.StartsWith("app:vsp", StringComparison.Ordinal)) return "VSP";
        if (id.StartsWith("app:gps", StringComparison.Ordinal)) return "GPS";
        if (id.StartsWith("mav:", StringComparison.Ordinal)) return "MAVLink";
        return "System";
    }

    private void SeedApplicationChoices()
    {
        var choices = new (string Id, string Label)[]
        {
            ("app:connection", "Connection state"),
            ("app:heartbeat", "Heartbeat"),
            ("app:system", "System state"),
            ("app:rc-protocol", "RC protocol"),
            ("app:rc-active", "Active RC channels"),
            ("app:routes", "Active routes"),
            ("app:route-pending", "Pending route changes"),
            ("app:pwm-active", "Active PWM outputs"),
            ("app:pwm-configured", "Configured PWM outputs"),
            ("app:gps-status", "GPS status"),
            ("app:gps-position", "GPS position"),
            ("app:gps-motion", "GPS motion"),
            ("app:serial-ports", "Available serial ports"),
            ("app:rc-input-ports", "RC input ports"),
            ("app:pending-changes", "Pending changes"),
            ("app:reboot-required", "Reboot required"),
            ("app:vsp1-x", "VSP1 X"),
            ("app:vsp1-y", "VSP1 Y"),
            ("app:vsp2-x", "VSP2 X"),
            ("app:vsp2-y", "VSP2 Y")
        };

        lock (_gate)
        {
            foreach (var (id, label) in choices)
            {
                _choices[id] = new DashboardValueSourceChoice(id, label, GroupForId(id), KindForId(id));
                _readings[id] = new DashboardValueReading("—", string.Empty, DateTimeOffset.MinValue);
            }
            for (var channel = 1; channel <= 18; channel++)
            {
                var id = $"app:rc:{channel}";
                _choices[id] = new DashboardValueSourceChoice(id, $"RC{channel}", "RC", "App");
                _readings[id] = new DashboardValueReading("—", "µs", DateTimeOffset.MinValue);
            }
            for (var output = 1; output <= 32; output++)
            {
                var id = $"app:pwm:{output}";
                _choices[id] = new DashboardValueSourceChoice(id, $"PWM{output}", "PWM", "App");
                _readings[id] = new DashboardValueReading("—", "µs", DateTimeOffset.MinValue);
            }
            _version++;
        }
    }
}
