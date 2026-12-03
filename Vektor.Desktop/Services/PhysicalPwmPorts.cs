namespace Vektor.Desktop.Services;

/// <summary>
/// Physical output count must come from an explicit vehicle declaration, never
/// from PWMn_MIN/MAX/INV, route capacity, or SERVO_OUTPUT_RAW activity.
/// The current Vektor firmware does not publish this declaration yet.
/// PWM_PHYS_CNT (or legacy V_PWM_CNT) is an optional future MAVLink PARAM_VALUE.
/// </summary>
public static class PhysicalPwmPorts
{
    private static readonly System.Text.RegularExpressions.Regex PwmRangeRegex = new(@"\d+(?:-\d+)?", System.Text.RegularExpressions.RegexOptions.Compiled);

    public const int LogicalMaximum = 32;

    public static int? FromSnapshot(IEnumerable<ReceivedParameter> parameters)
    {
        foreach (var name in new[] { "PWM_PHYS_CNT", "V_PWM_CNT" })
        {
            foreach (var parameter in parameters)
            {
                if (!string.Equals(parameter.Name, name, StringComparison.Ordinal)) continue;
                if (!double.IsFinite(parameter.Value) || parameter.Value < 0 ||
                    parameter.Value > LogicalMaximum || parameter.Value != Math.Truncate(parameter.Value))
                    return null;
                return (int)parameter.Value;
            }
        }
        return null;
    }


    public static int? FromStatusText(string? statusText)
    {
        if (string.IsNullOrWhiteSpace(statusText)) return null;
        var marker = statusText.IndexOf("PWM:", StringComparison.OrdinalIgnoreCase);
        if (marker < 0) return null;

        var ranges = statusText[(marker + 4)..].TrimStart();
        var stop = ranges.IndexOfAny(new[] { ' ', ';', ')' });
        if (stop >= 0) ranges = ranges[..stop];
        var covered = new bool[LogicalMaximum + 1];
        var sawAny = false;
        foreach (System.Text.RegularExpressions.Match match in PwmRangeRegex.Matches(ranges))
        {
            var token = match.Value;
            var parts = token.Split('-', 2);
            if (!int.TryParse(parts[0], out var start)) continue;
            var end = start;
            if (parts.Length == 2 && !int.TryParse(parts[1], out end)) continue;
            if (start > end) (start, end) = (end, start);
            if (start < 1 || end > LogicalMaximum) continue;
            sawAny = true;
            for (var port = start; port <= end; port++) covered[port] = true;
        }

        if (!sawAny || !covered[1]) return null;
        var max = 0;
        for (var port = 1; port <= LogicalMaximum; port++)
        {
            if (!covered[port])
            {
                // Accept only a contiguous physical range from PWM1 upwards.
                return max > 0 ? max : null;
            }
            max = port;
        }
        return max > 0 ? max : null;
    }

    public static bool IsPhysical(int port, int? count) =>
        count is >= 0 and <= LogicalMaximum && port >= 1 && port <= count.Value;
}
