namespace Vektor.Desktop.Services;

/// <summary>One semantic classification for technical parameter write statuses.
/// The literal status strings remain unchanged for backwards compatibility.</summary>
public static class EditFeedback
{
    public static bool Failed(string? status) => status is not null &&
        (status.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("invalid", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("conflict", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("cannot", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("not sent", StringComparison.OrdinalIgnoreCase));
    public static bool Pending(string? status) => status is not null && !Failed(status) &&
        (status.Contains("writing", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("modified", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("pending", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("queued", StringComparison.OrdinalIgnoreCase));
    public static bool Verified(string? status) => status is not null &&
        (status.Equals("Synced", StringComparison.OrdinalIgnoreCase) ||
         status.Contains("verified", StringComparison.OrdinalIgnoreCase));
}
