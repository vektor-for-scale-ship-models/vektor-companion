using System.Collections.ObjectModel;

namespace Vektor.DroneCan;

public sealed class DroneCanNodeDiscoveryService : IDroneCanNodeDiscoveryService
{
    private readonly IDroneCanTransportService _transport;
    private readonly DroneCanDataTypeRegistry _definitions;
    private readonly byte? _localNodeId;
    private readonly ObservableCollection<DroneCanNode> _nodes = [];
    private readonly Dictionary<(ushort ServiceId, byte Destination), byte> _transferIds = [];
    private readonly Dictionary<byte, (byte TransferId, DateTimeOffset SentAt, int Retry)> _informationRequests = [];
    private CancellationTokenSource? _cancellation;
    private Task? _task;

    public DroneCanNodeDiscoveryService(
        IDroneCanTransportService transport,
        DroneCanDataTypeRegistry definitions,
        byte? localNodeId = null)
    {
        if (localNodeId is 0 or > 127)
        {
            throw new ArgumentOutOfRangeException(nameof(localNodeId));
        }

        _transport = transport;
        _definitions = definitions;
        _localNodeId = localNodeId;
        Nodes = new ReadOnlyObservableCollection<DroneCanNode>(_nodes);
    }

    public ReadOnlyObservableCollection<DroneCanNode> Nodes { get; }
    public TimeSpan OnlineTimeout { get; init; } = TimeSpan.FromSeconds(3);
    public TimeSpan StaleTimeout { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan InformationRetryTimeout { get; init; } = TimeSpan.FromSeconds(1);
    public int MaximumInformationRetries { get; init; } = 3;

    public ValueTask StartAsync(CancellationToken cancellationToken)
    {
        if (_task is not null)
        {
            return ValueTask.CompletedTask;
        }

        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _task = Task.Run(() => RunAsync(_cancellation.Token), CancellationToken.None);
        return ValueTask.CompletedTask;
    }

    public async ValueTask StopAsync(CancellationToken cancellationToken)
    {
        var cancellation = Interlocked.Exchange(ref _cancellation, null);
        cancellation?.Cancel();
        if (_task is not null)
        {
            try
            {
                await _task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellation?.IsCancellationRequested == true)
            {
            }
        }

        _task = null;
        cancellation?.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var statusType = _definitions.Find("uavcan.protocol.NodeStatus");
        var getInfoType = _definitions.Find("uavcan.protocol.GetNodeInfo");
        if (statusType is null)
        {
            throw new InvalidOperationException("The DSDL registry does not contain uavcan.protocol.NodeStatus.");
        }

        await using var enumerator = _transport.Transfers(cancellationToken)
            .GetAsyncEnumerator(cancellationToken);
        var pendingTransfer = enumerator.MoveNextAsync().AsTask();
        using var statusTimer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var pendingStatus = statusTimer.WaitForNextTickAsync(cancellationToken).AsTask();
        while (!cancellationToken.IsCancellationRequested)
        {
            var completed = await Task.WhenAny(pendingTransfer, pendingStatus).ConfigureAwait(false);
            if (completed == pendingStatus)
            {
                if (!await pendingStatus.ConfigureAwait(false))
                {
                    break;
                }

                UpdateConnectionStates(DateTimeOffset.UtcNow);
                pendingStatus = statusTimer.WaitForNextTickAsync(cancellationToken).AsTask();
                continue;
            }

            if (!await pendingTransfer.ConfigureAwait(false))
            {
                break;
            }

            var transfer = enumerator.Current;
            pendingTransfer = enumerator.MoveNextAsync().AsTask();
            UpdateConnectionStates(transfer.Timestamp);
            if (transfer.Descriptor.Kind == DroneCanTransferKind.Message &&
                transfer.Descriptor.DataTypeId == statusType.DefaultDataTypeId)
            {
                ApplyNodeStatus(statusType, transfer);
                if (getInfoType?.DefaultDataTypeId is not null &&
                    _localNodeId is { } localNodeId &&
                    transfer.Descriptor.SourceNodeId != localNodeId &&
                    ShouldRequestInformation(transfer.Descriptor.SourceNodeId, transfer.Timestamp))
                {
                    await RequestNodeInformationAsync(
                        getInfoType,
                        localNodeId,
                        transfer.Descriptor.SourceNodeId,
                        cancellationToken).ConfigureAwait(false);
                }

                continue;
            }

            if (getInfoType?.DefaultDataTypeId is { } getInfoId &&
                transfer.Descriptor.Kind == DroneCanTransferKind.ServiceResponse &&
                transfer.Descriptor.DataTypeId == getInfoId &&
                transfer.Descriptor.DestinationNodeId == _localNodeId &&
                _informationRequests.TryGetValue(
                    transfer.Descriptor.SourceNodeId,
                    out var request) &&
                request.TransferId == transfer.TransferId)
            {
                ApplyNodeInformation(getInfoType, transfer);
                _informationRequests.Remove(transfer.Descriptor.SourceNodeId);
            }
        }
    }

    private void ApplyNodeStatus(
        DroneCanDataTypeDefinition statusType,
        DroneCanTransfer transfer)
    {
        var fields = DroneCanDsdlCodec.Decode(
            _definitions,
            statusType,
            false,
            transfer.Payload.Span);
        var node = FindOrCreate(transfer.Descriptor.SourceNodeId, transfer.Timestamp);
        node.UptimeSeconds = Convert.ToUInt32(fields.GetValueOrDefault("uptime_sec", 0u));
        node.Health = ResolveConstantName(
            statusType,
            "HEALTH_",
            Convert.ToByte(fields.GetValueOrDefault("health", (byte)0)));
        node.Mode = ResolveConstantName(
            statusType,
            "MODE_",
            Convert.ToByte(fields.GetValueOrDefault("mode", (byte)0)));
        node.ConnectionState = "ONLINE";
        node.LastSeen = transfer.Timestamp;
    }

    private void ApplyNodeInformation(
        DroneCanDataTypeDefinition getInfoType,
        DroneCanTransfer transfer)
    {
        var fields = DroneCanDsdlCodec.Decode(
            _definitions,
            getInfoType,
            true,
            transfer.Payload.Span);
        var node = FindOrCreate(transfer.Descriptor.SourceNodeId, transfer.Timestamp);
        node.Name = DecodeText(fields.GetValueOrDefault("name")) ?? node.Name;
        if (fields.GetValueOrDefault("software_version") is IReadOnlyDictionary<string, object?> software)
        {
            node.SoftwareVersion =
                $"{Convert.ToByte(software.GetValueOrDefault("major", (byte)0))}." +
                $"{Convert.ToByte(software.GetValueOrDefault("minor", (byte)0))}";
        }

        if (fields.GetValueOrDefault("hardware_version") is IReadOnlyDictionary<string, object?> hardware)
        {
            node.HardwareVersion =
                $"{Convert.ToByte(hardware.GetValueOrDefault("major", (byte)0))}." +
                $"{Convert.ToByte(hardware.GetValueOrDefault("minor", (byte)0))}";
            if (hardware.GetValueOrDefault("unique_id") is byte[] uniqueId)
            {
                node.UniqueId = Convert.ToHexString(uniqueId);
            }
        }

        if (fields.GetValueOrDefault("status") is IReadOnlyDictionary<string, object?> status)
        {
            node.UptimeSeconds = Convert.ToUInt32(status.GetValueOrDefault("uptime_sec", node.UptimeSeconds));
            var nodeStatus = _definitions.Find("uavcan.protocol.NodeStatus");
            node.Health = ResolveConstantName(
                nodeStatus,
                "HEALTH_",
                Convert.ToByte(status.GetValueOrDefault("health", (byte)0)));
            node.Mode = ResolveConstantName(
                nodeStatus,
                "MODE_",
                Convert.ToByte(status.GetValueOrDefault("mode", (byte)0)));
        }

        node.ConnectionState = "ONLINE";
        node.LastSeen = transfer.Timestamp;
    }

    private async ValueTask RequestNodeInformationAsync(
        DroneCanDataTypeDefinition getInfoType,
        byte localNodeId,
        byte destinationNodeId,
        CancellationToken cancellationToken)
    {
        var serviceId = getInfoType.DefaultDataTypeId!.Value;
        var key = (serviceId, destinationNodeId);
        var transferId = _transferIds.GetValueOrDefault(key);
        _transferIds[key] = (byte)((transferId + 1) & 31);
        var retry = _informationRequests.TryGetValue(destinationNodeId, out var previous)
            ? previous.Retry + 1
            : 0;
        _informationRequests[destinationNodeId] = (transferId, DateTimeOffset.UtcNow, retry);
        var payload = DroneCanDsdlCodec.Encode(
            _definitions,
            getInfoType,
            false,
            new Dictionary<string, object?>());
        await _transport.SendAsync(
            new DroneCanTransfer(
                new DroneCanTransferDescriptor(
                    DroneCanTransferKind.ServiceRequest,
                    serviceId,
                    localNodeId,
                    destinationNodeId),
                16,
                transferId,
                payload,
                DateTimeOffset.UtcNow,
                getInfoType.Signature),
            cancellationToken).ConfigureAwait(false);
    }

    private DroneCanNode FindOrCreate(byte nodeId, DateTimeOffset timestamp)
    {
        var node = _nodes.FirstOrDefault(x => x.NodeId == nodeId);
        if (node is not null)
        {
            return node;
        }

        node = new DroneCanNode
        {
            NodeId = nodeId,
            LastSeen = timestamp
        };
        _nodes.Add(node);
        return node;
    }

    private bool ShouldRequestInformation(byte nodeId, DateTimeOffset now)
    {
        var node = _nodes.FirstOrDefault(x => x.NodeId == nodeId);
        if (node is not null && node.Name != "Unknown")
        {
            return false;
        }

        if (!_informationRequests.TryGetValue(nodeId, out var request))
        {
            return true;
        }

        return request.Retry < MaximumInformationRetries &&
               now - request.SentAt >= InformationRetryTimeout;
    }

    private void UpdateConnectionStates(DateTimeOffset now)
    {
        foreach (var node in _nodes)
        {
            var age = now - node.LastSeen;
            node.ConnectionState = age <= OnlineTimeout
                ? "ONLINE"
                : age <= StaleTimeout
                    ? "STALE"
                    : "OFFLINE";
        }
    }

    private static string ResolveConstantName(
        DroneCanDataTypeDefinition? definition,
        string prefix,
        long value)
    {
        var constant = definition?.Constants.Values.FirstOrDefault(x =>
            x.Name.StartsWith(prefix, StringComparison.Ordinal) &&
            Convert.ToInt64(x.Value) == value);
        return constant is null
            ? $"{prefix.TrimEnd('_')} {value}"
            : constant.Name[prefix.Length..].Replace('_', ' ');
    }

    private static string? DecodeText(object? value) => value switch
    {
        byte[] bytes => System.Text.Encoding.UTF8.GetString(bytes).TrimEnd('\0'),
        _ => value?.ToString()
    };
}

public sealed class DroneCanParameterService : IDroneCanParameterService
{
    private readonly IDroneCanTransportService _transport;
    private readonly DroneCanDataTypeRegistry _definitions;
    private readonly byte _localNodeId;
    private readonly Dictionary<byte, byte> _transferIds = [];

    public DroneCanParameterService(
        IDroneCanTransportService transport,
        DroneCanDataTypeRegistry definitions,
        byte localNodeId)
    {
        if (localNodeId is 0 or > 127)
        {
            throw new ArgumentOutOfRangeException(nameof(localNodeId));
        }

        _transport = transport;
        _definitions = definitions;
        _localNodeId = localNodeId;
    }

    public TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromMilliseconds(800);
    public int MaximumRetries { get; init; } = 3;
    public int MaximumParameterCount { get; init; } = 4096;

    public async ValueTask<IReadOnlyList<DroneCanParameter>> GetAllAsync(
        byte nodeId,
        CancellationToken cancellationToken)
    {
        var result = new List<DroneCanParameter>();
        for (var index = 0; index < MaximumParameterCount; index++)
        {
            var response = await InvokeGetSetAsync(
                nodeId,
                index,
                string.Empty,
                EmptyUnion(),
                cancellationToken).ConfigureAwait(false);
            var name = DecodeText(response.GetValueOrDefault("name"));
            if (string.IsNullOrEmpty(name))
            {
                break;
            }

            result.Add(DecodeParameter(response, name));
        }

        return result;
    }

    /// <summary>Explicit read by name, also used to verify every write.</summary>
    public async ValueTask<DroneCanParameter> ReadAsync(byte nodeId, string name, CancellationToken cancellationToken)
    {
        var response = await InvokeGetSetAsync(nodeId, 0, name, EmptyUnion(), cancellationToken).ConfigureAwait(false);
        var responseName = DecodeText(response.GetValueOrDefault("name"));
        if (!string.Equals(name, responseName, StringComparison.Ordinal))
            throw new IOException($"DroneCAN parameter readback for '{name}' returned '{responseName}'.");
        return DecodeParameter(response, responseName);
    }

    public async ValueTask<DroneCanParameter> SetAsync(
        byte nodeId,
        DroneCanParameter parameter,
        CancellationToken cancellationToken)
    {
        var response = await InvokeGetSetAsync(
            nodeId,
            0,
            parameter.Name,
            EncodeParameterUnion(parameter),
            cancellationToken).ConfigureAwait(false);
        var name = DecodeText(response.GetValueOrDefault("name"));
        if (string.IsNullOrEmpty(name))
        {
            throw new InvalidOperationException($"DroneCAN node {nodeId} rejected parameter '{parameter.Name}'.");
        }

        return DecodeParameter(response, name);
    }

    private async ValueTask<IReadOnlyDictionary<string, object?>> InvokeGetSetAsync(
        byte nodeId,
        int index,
        string name,
        IReadOnlyDictionary<string, object?> value,
        CancellationToken cancellationToken)
    {
        var getSet = _definitions.Find("uavcan.protocol.param.GetSet")
            ?? throw new InvalidOperationException(
                "The DSDL registry does not contain uavcan.protocol.param.GetSet.");
        var serviceId = getSet.DefaultDataTypeId
            ?? throw new InvalidOperationException("GetSet does not define a default service ID.");
        var transferId = _transferIds.GetValueOrDefault(nodeId);
        _transferIds[nodeId] = (byte)((transferId + 1) & 31);
        var payload = DroneCanDsdlCodec.Encode(
            _definitions,
            getSet,
            false,
            new Dictionary<string, object?>
            {
                ["index"] = (ushort)index,
                ["value"] = value,
                ["name"] = System.Text.Encoding.UTF8.GetBytes(name)
            });

        for (var retry = 0; retry < MaximumRetries; retry++)
        {
            // Cancellation is passed to the channel reader itself. Merely applying
            // WaitAsync(timeout) leaves a pending MoveNextAsync behind at disposal.
            using var responseCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            responseCts.CancelAfter(ResponseTimeout);
            await using var enumerator = _transport.Transfers(responseCts.Token)
                .GetAsyncEnumerator(responseCts.Token);
            // Register the response reader before transmitting the request.
            var pending = enumerator.MoveNextAsync().AsTask();
            await _transport.SendAsync(
                new DroneCanTransfer(
                    new DroneCanTransferDescriptor(
                        DroneCanTransferKind.ServiceRequest, serviceId, _localNodeId, nodeId),
                    16, transferId, payload, DateTimeOffset.UtcNow, getSet.Signature),
                cancellationToken).ConfigureAwait(false);
            try
            {
                while (await pending.ConfigureAwait(false))
                {
                    var transfer = enumerator.Current;
                    if (transfer.Descriptor.Kind == DroneCanTransferKind.ServiceResponse &&
                        transfer.Descriptor.DataTypeId == serviceId &&
                        transfer.Descriptor.SourceNodeId == nodeId &&
                        transfer.Descriptor.DestinationNodeId == _localNodeId &&
                        transfer.TransferId == transferId)
                    {
                        return DroneCanDsdlCodec.Decode(
                            _definitions, getSet, true, transfer.Payload.Span);
                    }
                    pending = enumerator.MoveNextAsync().AsTask();
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested &&
                responseCts.IsCancellationRequested)
            {
                // Retry a missing response with the same transfer ID.
            }
        }

        throw new TimeoutException(
            $"DroneCAN node {nodeId} did not respond to parameter GetSet after {MaximumRetries} attempts.");
    }

    private static DroneCanParameter DecodeParameter(
        IReadOnlyDictionary<string, object?> response,
        string name)
    {
        var (kind, value) = DecodeUnion(response.GetValueOrDefault("value"));
        var (_, defaultValue) = DecodeUnion(response.GetValueOrDefault("default_value"));
        var (_, maximum) = DecodeUnion(response.GetValueOrDefault("max_value"));
        var (_, minimum) = DecodeUnion(response.GetValueOrDefault("min_value"));
        return new DroneCanParameter(name, kind, value, minimum, maximum, defaultValue);
    }

    private static (DroneCanParameterValueKind Kind, object? Value) DecodeUnion(object? value)
    {
        if (value is not IReadOnlyDictionary<string, object?> fields || fields.Count == 0)
        {
            return (DroneCanParameterValueKind.Empty, null);
        }

        var (name, encoded) = fields.First();
        var union = encoded as DsdlUnionValue;
        var unionValue = union?.Value;
        return name switch
        {
            "integer_value" => (DroneCanParameterValueKind.Integer, Convert.ToInt64(unionValue)),
            "real_value" => (DroneCanParameterValueKind.Real, Convert.ToSingle(unionValue)),
            "boolean_value" => (DroneCanParameterValueKind.Boolean, Convert.ToBoolean(unionValue)),
            "string_value" => (DroneCanParameterValueKind.String, DecodeText(unionValue)),
            _ => (DroneCanParameterValueKind.Empty, null)
        };
    }

    private static IReadOnlyDictionary<string, object?> EncodeParameterUnion(DroneCanParameter parameter)
    {
        var (field, value) = parameter.Kind switch
        {
            DroneCanParameterValueKind.Integer => ("integer_value", parameter.Value),
            DroneCanParameterValueKind.Real => ("real_value", parameter.Value),
            DroneCanParameterValueKind.Boolean => ("boolean_value", parameter.Value),
            DroneCanParameterValueKind.String =>
                ("string_value", (object?)System.Text.Encoding.UTF8.GetBytes(
                    Convert.ToString(parameter.Value) ?? string.Empty)),
            _ => ("empty", (object?)new Dictionary<string, object?>())
        };
        return new Dictionary<string, object?> { [field] = value };
    }

    private static IReadOnlyDictionary<string, object?> EmptyUnion() =>
        new Dictionary<string, object?> { ["empty"] = new Dictionary<string, object?>() };

    private static string DecodeText(object? value) => value switch
    {
        byte[] bytes => System.Text.Encoding.UTF8.GetString(bytes).TrimEnd('\0'),
        DsdlUnionValue { Value: byte[] bytes } =>
            System.Text.Encoding.UTF8.GetString(bytes).TrimEnd('\0'),
        _ => Convert.ToString(value) ?? string.Empty
    };
}
