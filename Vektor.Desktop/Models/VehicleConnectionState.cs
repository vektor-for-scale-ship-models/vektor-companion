namespace Vektor.Desktop.Models;

/// <summary>
/// Explicit lifecycle of the currently selected MAVLink vehicle.
/// Transport-open and vehicle-ready are intentionally separate concepts.
/// </summary>
public enum VehicleConnectionState
{
    Disconnected,
    Connecting,
    AwaitingHeartbeat,
    HeartbeatAcquired,
    SyncingParameters,
    Ready,
    Degraded,
    Lost
}
