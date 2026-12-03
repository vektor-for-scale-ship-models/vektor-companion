using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vektor.DroneCan;

public enum DroneCanTransferKind
{
    Message,
    ServiceRequest,
    ServiceResponse
}

public sealed record DroneCanTransferDescriptor(
    DroneCanTransferKind Kind,
    ushort DataTypeId,
    byte SourceNodeId,
    byte? DestinationNodeId);

public sealed record DroneCanFrame(uint Id, byte Bus, ReadOnlyMemory<byte> Data, DateTimeOffset Timestamp);

public sealed record DroneCanTransfer(
    DroneCanTransferDescriptor Descriptor,
    byte Priority,
    byte TransferId,
    ReadOnlyMemory<byte> Payload,
    DateTimeOffset Timestamp,
    ulong? DataTypeSignature = null);

public sealed class DroneCanNode : INotifyPropertyChanged
{
    private string _name = "Unknown";
    private string _health = "Unknown";
    private string _mode = "Unknown";
    private uint _uptimeSeconds;
    private string _softwareVersion = "-";
    private string _hardwareVersion = "-";
    private string _uniqueId = "-";
    private string _vendorProduct = "NOT REPORTED";
    private string _connectionState = "OFFLINE";
    private DateTimeOffset _lastSeen;

    public required byte NodeId { get; init; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Health { get => _health; set => Set(ref _health, value); }
    public string Mode { get => _mode; set => Set(ref _mode, value); }
    public uint UptimeSeconds
    {
        get => _uptimeSeconds;
        set
        {
            if (_uptimeSeconds == value)
            {
                return;
            }

            _uptimeSeconds = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UptimeSeconds)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Uptime)));
        }
    }
    public string Uptime =>
        $"{UptimeSeconds / 60}m {UptimeSeconds % 60:00}s";
    public string SoftwareVersion { get => _softwareVersion; set => Set(ref _softwareVersion, value); }
    public string HardwareVersion { get => _hardwareVersion; set => Set(ref _hardwareVersion, value); }
    public string UniqueId { get => _uniqueId; set => Set(ref _uniqueId, value); }
    public string VendorProduct { get => _vendorProduct; set => Set(ref _vendorProduct, value); }
    public string ConnectionState
    {
        get => _connectionState;
        set
        {
            if (_connectionState == value)
            {
                return;
            }

            _connectionState = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConnectionState)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConnectionColor)));
        }
    }
    public string ConnectionColor => ConnectionState switch
    {
        "ONLINE" => "#43D5A1",
        "STALE" => "#F0B45A",
        _ => "#78909C"
    };
    public DateTimeOffset LastSeen { get => _lastSeen; set => Set(ref _lastSeen, value); }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public enum DroneCanParameterValueKind
{
    Empty,
    Integer,
    Real,
    Boolean,
    String
}

public sealed record DroneCanParameter(
    string Name,
    DroneCanParameterValueKind Kind,
    object? Value,
    object? Minimum = null,
    object? Maximum = null,
    object? Default = null);

public sealed record DroneCanDecodedTransfer(
    DateTimeOffset Timestamp,
    byte SourceNodeId,
    byte? DestinationNodeId,
    string TypeName,
    DroneCanTransferKind Kind,
    byte TransferId,
    IReadOnlyDictionary<string, object?> Fields);
