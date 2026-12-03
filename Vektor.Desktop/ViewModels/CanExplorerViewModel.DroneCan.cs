using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Vektor.Desktop.Services.Can;
using Vektor.DroneCan;

namespace Vektor.Desktop.ViewModels;

public sealed class CanNodeRow : ViewModelBase
{
    public byte NodeId { get; }
    private string _name = "Unknown device", _health = "–", _mode = "–", _software = "–", _hardware = "–", _uniqueId = "–";
    private uint _uptime;
    private DateTimeOffset _lastSeen;
    private long _messages;
    public CanNodeRow(byte nodeId) => NodeId = nodeId;
    public string Name { get => _name; set { if (SetField(ref _name, value)) OnPropertyChanged(nameof(DeviceSubtitle)); } }
    public string Health { get => _health; set => SetField(ref _health, value); }
    public string Mode { get => _mode; set => SetField(ref _mode, value); }
    public string Software { get => _software; set => SetField(ref _software, value); }
    public string Hardware { get => _hardware; set => SetField(ref _hardware, value); }
    public string UniqueId { get => _uniqueId; set => SetField(ref _uniqueId, value); }
    public uint Uptime { get => _uptime; set { if (SetField(ref _uptime, value)) OnPropertyChanged(nameof(UptimeText)); } }
    public DateTimeOffset LastSeen { get => _lastSeen; set { if (SetField(ref _lastSeen, value)) OnPropertyChanged(nameof(LastSeenText)); } }
    public long Messages { get => _messages; set => SetField(ref _messages, value); }
    public string LastSeenText => LastSeen == default ? "–" : LastSeen.ToLocalTime().ToString("HH:mm:ss");
    public string NodeLabel => $"Node {NodeId}";
    public string DeviceSubtitle => Name == "Unknown device" ? "Awaiting identification" : Name;
    public string UptimeText => Uptime == 0 ? "–" : TimeSpan.FromSeconds(Uptime).ToString(@"d\.hh\:mm\:ss");
    public string State => LastSeen == default ? "UNKNOWN" : (DateTimeOffset.UtcNow - LastSeen) switch
    {
        var age when age <= TimeSpan.FromSeconds(3) => "ONLINE",
        var age when age <= TimeSpan.FromSeconds(10) => "STALE",
        _ => "OFFLINE"
    };
    public void RefreshState() => OnPropertyChanged(nameof(State));
}

public sealed class CanParameterRow : ViewModelBase
{
    public required DroneCanParameter Original { get; set; }
    private string _edited = "";
    public string Name => Original.Name;
    public string Kind => Original.Kind.ToString();
    public string Value => Format(Original.Value);
    public string Minimum => Format(Original.Minimum);
    public string Maximum => Format(Original.Maximum);
    public string Default => Format(Original.Default);
    public bool IsChanged => _edited != Value;
    public string EditedMarker => IsChanged ? "●" : "";
    public string EditValue { get => _edited; set { if (SetField(ref _edited, value)) { OnPropertyChanged(nameof(IsChanged)); OnPropertyChanged(nameof(EditedMarker)); } } }
    public static string Format(object? value) => value switch
    {
        null => "–",
        float f => f.ToString("G9", CultureInfo.InvariantCulture),
        double d => d.ToString("G17", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "–"
    };
    public static CanParameterRow From(DroneCanParameter parameter) => new()
    {
        Original = parameter, _edited = Format(parameter.Value)
    };
    public void Apply(DroneCanParameter newValue)
    {
        Original = newValue;
        EditValue = Format(newValue.Value);
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(Minimum));
        OnPropertyChanged(nameof(Maximum));
        OnPropertyChanged(nameof(Default));
        OnPropertyChanged(nameof(IsChanged));
        OnPropertyChanged(nameof(EditedMarker));
    }
}

public sealed class CanDecodedRow
{
    public required DateTimeOffset Timestamp { get; init; }
    public string Time => Timestamp.ToLocalTime().ToString("HH:mm:ss.fff");
    public required byte Source { get; init; }
    public required string Destination { get; init; }
    public required string Type { get; init; }
    public required string Direction { get; init; }
    public required byte TransferId { get; init; }
    public required int PayloadSize { get; init; }
    public required string Fields { get; init; }
    public string Detail => $"{Time} · {Type} · node {Source} → {Destination}\n{Direction} · transfer {TransferId} · {PayloadSize} bytes\n{Fields}";
}

public sealed class CanMessageGroupRow : ViewModelBase
{
    public required string Key { get; init; }
    public required string Type { get; init; }
    public required byte Source { get; init; }
    private long _count;
    private string _latest = "", _time = "", _details = "";
    public string Details { get => _details; set => SetField(ref _details, value); }
    public long Count { get => _count; set => SetField(ref _count, value); }
    public string Latest { get => _latest; set => SetField(ref _latest, value); }
    public string Time { get => _time; set => SetField(ref _time, value); }
}

public sealed partial class CanExplorerViewModel
{
    private DroneCanDataTypeRegistry? _definitions;
    private MavlinkDroneCanTransport? _droneTransport;
    private DroneCanParameterService? _parameterService;
    private CancellationTokenSource? _droneSession;
    private CancellationTokenSource? _deviceOperation;
    private readonly Dictionary<byte, CanNodeRow> _nodeById = [];
    private readonly Dictionary<string, CanMessageGroupRow> _groupByKey = [];
    private readonly Dictionary<byte, byte> _nodeRequestTransferIds = [];
    private readonly SemaphoreSlim _deviceOperationLock = new(1, 1);
    private CanNodeRow? _selectedNode;
    private CanParameterRow? _selectedParameter;
    private CanDecodedRow? _selectedDecoded;
    private string _nodeStatus = "Start monitoring to discover devices passively.";
    private string _parameterStatus = "Select a node and read its parameters.";
    private string _localNodeText = "125";
    private string _messageFilter = "";
    private string _decodedDetails = "Select a decoded message to inspect its fields.";
    private bool _confirmWrite, _nodeOnly;
    private string _lastNodeFeedback = "";
    private int _totalTransfers;
    private readonly Dictionary<byte, List<CanParameterRow>> _parametersByNode = [];
    private readonly Dictionary<byte, string> _parameterStatusByNode = [];
    private string _nodeSearchText = "", _parameterSearchText = "";
    private int _workspaceIndex, _selectedDeviceTabIndex, _trafficTabIndex;
    private CanMessageGroupRow? _selectedNodeMessage;
    private CanDecodedRow? _selectedNodeTransfer;
    private bool _nodeActivityDirty;

    public ObservableCollection<CanNodeRow> Nodes { get; } = [];
    public ObservableCollection<CanNodeRow> VisibleNodes { get; } = [];
    public ObservableCollection<CanParameterRow> Parameters { get; } = [];
    public ObservableCollection<CanParameterRow> VisibleParameters { get; } = [];
    public ObservableCollection<CanMessageGroupRow> NodeLiveMessages { get; } = [];
    public ObservableCollection<CanDecodedRow> NodeTransfers { get; } = [];
    public string NodeSearchText { get => _nodeSearchText; set { if (SetField(ref _nodeSearchText, value)) RefreshNodeList(); } }
    public string ParameterSearchText { get => _parameterSearchText; set { if (SetField(ref _parameterSearchText, value)) RefreshParameterList(); } }
    public int WorkspaceIndex { get => _workspaceIndex; set => SetField(ref _workspaceIndex, value); }
    public int SelectedDeviceTabIndex { get => _selectedDeviceTabIndex; set => SetField(ref _selectedDeviceTabIndex, value); }
    public int TrafficTabIndex { get => _trafficTabIndex; set => SetField(ref _trafficTabIndex, value); }
    public bool HasSelectedNode => SelectedNode is not null;
    public string NodeCountSummary => $"{Nodes.Count} observed node(s)";
    public string ParameterCountSummary => $"{Parameters.Count} cached · {Parameters.Count(p => p.IsChanged)} edited";
    public bool CanRevertParameter => SelectedParameter is { IsChanged: true };
    public CanMessageGroupRow? SelectedNodeMessage
    {
        get => _selectedNodeMessage;
        set { if (SetField(ref _selectedNodeMessage, value)) OnPropertyChanged(nameof(NodeMessageDetails)); }
    }
    public string NodeMessageDetails => SelectedNodeMessage is { } item
        ? $"{item.Type} · node {item.Source}\nReceived {item.Count:N0} · latest {item.Time}\n{item.Details}"
        : "Select a published message type to inspect its latest decoded fields.";
    public CanDecodedRow? SelectedNodeTransfer
    {
        get => _selectedNodeTransfer;
        set { if (SetField(ref _selectedNodeTransfer, value)) OnPropertyChanged(nameof(NodeTransferDetails)); }
    }
    public string NodeTransferDetails => SelectedNodeTransfer?.Detail ?? "Select a transfer to inspect its decoded fields.";
    public ObservableCollection<CanDecodedRow> DecodedTransfers { get; } = [];
    public ObservableCollection<CanMessageGroupRow> MessageGroups { get; } = [];
    public string NodeStatus { get => _nodeStatus; private set => SetField(ref _nodeStatus, value); }
    public string ParameterStatus { get => _parameterStatus; private set => SetField(ref _parameterStatus, value); }
    public string LocalNodeIdText { get => _localNodeText; set { if (SetField(ref _localNodeText, value)) { _parameterService = null; NotifyDeviceActions(); } } }
    public string MessageFilter { get => _messageFilter; set { if (SetField(ref _messageFilter, value)) RefreshDecodedList(); } }
    public bool ShowSelectedNodeOnly { get => _nodeOnly; set { if (SetField(ref _nodeOnly, value)) RefreshDecodedList(); } }
    public CanNodeRow? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (!SetField(ref _selectedNode, value)) return;
            CancelDeviceOperation();
            SelectedParameter = null;
            ShowNodeParameters(value);
            _nodeActivityDirty = true;
            RefreshNodeActivity();
            RefreshDecodedList();
            OnPropertyChanged(nameof(HasSelectedNode));
            NotifyDeviceActions();
        }
    }
    public CanParameterRow? SelectedParameter
    {
        get => _selectedParameter;
        set { if (SetField(ref _selectedParameter, value)) { _confirmWrite = false; NotifyDeviceActions(); } }
    }
    public CanDecodedRow? SelectedDecoded
    {
        get => _selectedDecoded;
        set { if (SetField(ref _selectedDecoded, value)) DecodedDetails = value?.Detail ?? "Select a decoded message to inspect its fields."; }
    }
    public string DecodedDetails { get => _decodedDetails; private set => SetField(ref _decodedDetails, value); }
    public bool CanQueryDevice => IsMonitoring && !IsBusy && SelectedNode is not null && HasValidLocalId;
    public bool CanReadParameters => CanQueryDevice;
    public bool CanIdentifyAll => IsMonitoring && !IsBusy && Nodes.Count > 0 && HasValidLocalId;
    public bool CanStageWrite => CanQueryDevice && SelectedParameter is { IsChanged: true };
    public bool IsWriteConfirmationVisible => _confirmWrite;
    public string WriteConfirmation => SelectedParameter is { } selected
        ? $"Write {selected.Name} = {selected.EditValue} to node {SelectedNode?.NodeId}? The setting may affect device operation."
        : "Confirm parameter write?";
    private bool HasValidLocalId => byte.TryParse(LocalNodeIdText, out var id) && id is >= 1 and <= 127 && !_nodeById.ContainsKey(id);

    private void NotifyDeviceActions()
    {
        OnPropertyChanged(nameof(CanQueryDevice));
        OnPropertyChanged(nameof(CanReadParameters));
        OnPropertyChanged(nameof(CanIdentifyAll));
        OnPropertyChanged(nameof(CanStageWrite));
        OnPropertyChanged(nameof(CanRevertParameter));
        OnPropertyChanged(nameof(IsWriteConfirmationVisible));
        OnPropertyChanged(nameof(WriteConfirmation));
    }

    private void CancelDeviceOperation()
    {
        try { _deviceOperation?.Cancel(); }
        catch (ObjectDisposedException) { }
        _confirmWrite = false;
        NotifyDeviceActions();
    }

    private CancellationTokenSource BeginDeviceOperation() =>
        _deviceOperation = CancellationTokenSource.CreateLinkedTokenSource(_droneSession!.Token);

    private void EndDeviceOperation(CancellationTokenSource operation)
    {
        if (ReferenceEquals(_deviceOperation, operation)) _deviceOperation = null;
        operation.Dispose();
    }

    private async Task BeginDroneCanAsync()
    {
        _definitions ??= await Task.Run(() => new DroneCanDsdlDefinitionProvider()
            .GetDefinitionsAsync(false, CancellationToken.None).AsTask()).ConfigureAwait(true);
        _droneTransport?.Dispose();
        _droneTransport = new MavlinkDroneCanTransport(_link, _definitions);
        _droneTransport.SetEnabled(true);
        _droneSession?.Cancel();
        _droneSession?.Dispose();
        _droneSession = new CancellationTokenSource();
        _parameterService = null;
        ResetDroneCanDisplay();
        NodeStatus = "Listening for DroneCAN nodes. Select a node to query details or parameters.";
    }

    private void EndDroneCan()
    {
        CancelDeviceOperation();
        _droneSession?.Cancel();
        _droneSession?.Dispose();
        _droneSession = null;
        _parameterService = null;
        _droneTransport?.Dispose();
        _droneTransport = null;
        ResetDroneCanDisplay();
        NodeStatus = "Monitoring stopped. No DroneCAN queries are running.";
    }

    private void ResetDroneCanDisplay()
    {
        SelectedNode = null;
        Nodes.Clear();
        VisibleNodes.Clear();
        foreach (var cached in _parametersByNode.Values)
            foreach (var row in cached) row.PropertyChanged -= OnParameterRowChanged;
        _parametersByNode.Clear();
        _parameterStatusByNode.Clear();
        VisibleParameters.Clear();
        NodeLiveMessages.Clear();
        NodeTransfers.Clear();
        SelectedNodeMessage = null;
        SelectedNodeTransfer = null;
        _nodeActivityDirty = false;
        _nodeById.Clear();
        _nodeRequestTransferIds.Clear();
        Parameters.Clear();
        _groupByKey.Clear();
        MessageGroups.Clear();
        DecodedTransfers.Clear();
        _allTransfers.Clear();
        SelectedDecoded = null;
        _totalTransfers = 0;
        _lastNodeFeedback = "";
        OnPropertyChanged(nameof(NodeCountSummary));
        OnPropertyChanged(nameof(HasSelectedNode));
        NotifyDeviceActions();
    }

    private void RefreshDroneCan()
    {
        if (_droneTransport is null) return;
        var count = 0;
        while (count++ < 512 && _droneTransport.TryTake(out var transfer) && transfer is not null)
            ProcessTransfer(transfer);
        foreach (var node in Nodes) node.RefreshState();
        if (NodeSearchText.Length > 0) RefreshNodeList();
        if (_nodeActivityDirty) RefreshNodeActivity();
        if (_totalTransfers > 0)
            NodeStatus = $"{Nodes.Count} observed node(s) · {_totalTransfers:N0} validated DroneCAN transfers. " +
                         (HasValidLocalId ? $"Local query ID {LocalNodeIdText}." : "Choose an unused local node ID (1–127) to query devices.") +
                         (string.IsNullOrEmpty(_lastNodeFeedback) ? "" : $" · {_lastNodeFeedback}");
        NotifyDeviceActions();
    }

    private void ProcessTransfer(DroneCanTransfer transfer)
    {
        _totalTransfers++;
        var descriptor = transfer.Descriptor;
        var source = descriptor.SourceNodeId;
        if (!_nodeById.TryGetValue(source, out var node))
        {
            node = new CanNodeRow(source);
            _nodeById.Add(source, node);
            Nodes.Add(node);
            RefreshNodeList();
            OnPropertyChanged(nameof(NodeCountSummary));
            // First observed node becomes the selected device in the explorer.
            if (SelectedNode is null) SelectedNode = node;
        }
        node.LastSeen = transfer.Timestamp;
        node.Messages++;
        var definition = _definitions?.Find(descriptor);
        var typeName = definition?.FullName ?? $"Unknown {descriptor.DataTypeId}";
        IReadOnlyDictionary<string, object?>? fields = null;
        string formatted;
        if (definition is not null)
        {
            try
            {
                fields = DroneCanDsdlCodec.Decode(_definitions!, definition,
                    descriptor.Kind == DroneCanTransferKind.ServiceResponse, transfer.Payload.Span);
                formatted = FormatFields(fields);
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or InvalidOperationException or IndexOutOfRangeException)
            {
                formatted = $"DSDL decode failed: {ex.Message} · {Convert.ToHexString(transfer.Payload.Span)}";
            }
        }
        else formatted = Convert.ToHexString(transfer.Payload.Span);
        if (fields is not null && typeName == "uavcan.protocol.NodeStatus")
            ApplyNodeStatus(node, fields);
        if (fields is not null && typeName == "uavcan.protocol.GetNodeInfo" &&
            descriptor.Kind == DroneCanTransferKind.ServiceResponse)
            ApplyNodeInfo(node, fields);
        var destination = descriptor.DestinationNodeId is { } id ? id.ToString(CultureInfo.InvariantCulture) : "broadcast";
        var direction = descriptor.Kind.ToString();
        var item = new CanDecodedRow
        {
            Timestamp = transfer.Timestamp, Source = source, Destination = destination,
            Direction = direction, Type = typeName, TransferId = transfer.TransferId,
            PayloadSize = transfer.Payload.Length, Fields = formatted
        };
        _allTransfers.Enqueue(item);
        while (_allTransfers.Count > 500) _allTransfers.Dequeue();
        var key = $"{source}:{typeName}:{direction}";
        if (!_groupByKey.TryGetValue(key, out var group))
        {
            if (MessageGroups.Count >= 400)
            {
                var oldest = MessageGroups[0];
                MessageGroups.RemoveAt(0);
                _groupByKey.Remove(oldest.Key);
            }
            group = new CanMessageGroupRow { Key = key, Type = typeName, Source = source };
            _groupByKey[key] = group;
            MessageGroups.Add(group);
        }
        group.Count++;
        group.Time = item.Time;
        group.Latest = formatted.Replace('\n', ' ');
        group.Details = formatted;
        _decodedListDirty = true;
        if (SelectedNode is { } selected && (source == selected.NodeId ||
            descriptor.DestinationNodeId == selected.NodeId)) _nodeActivityDirty = true;
    }

    private readonly Queue<CanDecodedRow> _allTransfers = new();
    private bool _decodedListDirty;
    private void RefreshDecodedList()
    {
        _decodedListDirty = false;
        var query = MessageFilter.Trim();
        var nodeId = ShowSelectedNodeOnly ? SelectedNode?.NodeId : null;
        var chosen = _allTransfers.Reverse().Where(x =>
            (nodeId is null || x.Source == nodeId || x.Destination == nodeId.Value.ToString(CultureInfo.InvariantCulture)) &&
            (query.Length == 0 || x.Type.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             x.Fields.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             x.Source.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase)))
            .Take(250).ToArray();
        var original = SelectedDecoded;
        DecodedTransfers.Clear();
        foreach (var row in chosen) DecodedTransfers.Add(row);
        SelectedDecoded = original is not null && chosen.Contains(original) ? original : null;
    }

    private static void ApplyNodeStatus(CanNodeRow node, IReadOnlyDictionary<string, object?> fields)
    {
        node.Uptime = Convert.ToUInt32(fields.GetValueOrDefault("uptime_sec", 0u));
        node.Health = Convert.ToByte(fields.GetValueOrDefault("health", (byte)0)) switch
        {
            0 => "OK", 1 => "WARNING", 2 => "ERROR", 3 => "CRITICAL", _ => "UNKNOWN"
        };
        node.Mode = Convert.ToByte(fields.GetValueOrDefault("mode", (byte)0)) switch
        {
            0 => "OPERATIONAL", 1 => "INITIALIZATION", 2 => "MAINTENANCE", 3 => "SOFTWARE UPDATE", 7 => "OFFLINE", _ => "UNKNOWN"
        };
    }

    private static void ApplyNodeInfo(CanNodeRow node, IReadOnlyDictionary<string, object?> fields)
    {
        if (fields.GetValueOrDefault("name") is byte[] nameBytes)
            node.Name = Encoding.UTF8.GetString(nameBytes).TrimEnd('\0');
        if (fields.GetValueOrDefault("software_version") is IReadOnlyDictionary<string, object?> sw)
            node.Software = $"{sw.GetValueOrDefault("major", (byte)0)}.{sw.GetValueOrDefault("minor", (byte)0)}";
        if (fields.GetValueOrDefault("hardware_version") is IReadOnlyDictionary<string, object?> hw)
        {
            node.Hardware = $"{hw.GetValueOrDefault("major", (byte)0)}.{hw.GetValueOrDefault("minor", (byte)0)}";
            if (hw.GetValueOrDefault("unique_id") is byte[] uniqueId)
                node.UniqueId = Convert.ToHexString(uniqueId);
        }
        if (fields.GetValueOrDefault("status") is IReadOnlyDictionary<string, object?> status)
            ApplyNodeStatus(node, status);
    }

    private static string FormatFields(IReadOnlyDictionary<string, object?> fields, int depth = 0)
    {
        var lines = new List<string>();
        foreach (var field in fields.Take(64))
        {
            var value = field.Value;
            var text = value switch
            {
                byte[] b => b.Length <= 64 ? Convert.ToHexString(b) : Convert.ToHexString(b.AsSpan(0, 64)) + "…",
                DsdlUnionValue union => FormatValue(union.Value),
                IReadOnlyDictionary<string, object?> nested when depth < 3 => FormatFields(nested, depth + 1).Replace("\n", ", "),
                Array array => string.Join(", ", array.Cast<object>().Take(16).Select(FormatValue)),
                _ => FormatValue(value)
            };
            lines.Add($"{field.Key}: {text}");
        }
        return string.Join("\n", lines);
    }
    private static string FormatValue(object? value) => value switch
    {
        null => "null", byte[] b => Convert.ToHexString(b),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture) ?? "",
        _ => value.ToString() ?? ""
    };

    private void VerifyLocalId(byte node)
    {
        if (!byte.TryParse(LocalNodeIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var local) || local is 0 or > 127)
            throw new InvalidOperationException("Local DroneCAN node ID must be between 1 and 127.");
        if (_nodeById.ContainsKey(local))
            throw new InvalidOperationException($"Node ID {local} is already present on the bus. Choose an unused ID.");
        if (node == local) throw new InvalidOperationException("Local ID collides with selected device.");
    }

    public Task IdentifySelectedNodeAsync() => IdentifyNodeAsync(SelectedNode);

    public async Task IdentifyAllNodesAsync()
    {
        if (!CanIdentifyAll || _droneSession is null) return;
        // Deliberately bounded and paced: this is a diagnostic MAVLink link, not a raw CAN adapter.
        var sessionToken = _droneSession.Token;
        foreach (var node in Nodes.Where(n => n.Name == "Unknown device").Take(20).ToArray())
        {
            if (sessionToken.IsCancellationRequested || !IsMonitoring) break;
            await IdentifyNodeAsync(node);
            try { await Task.Delay(120, sessionToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task IdentifyNodeAsync(CanNodeRow? node)
    {
        if (!IsMonitoring || IsBusy || node is null || !HasValidLocalId || _definitions is null ||
            _droneTransport is null || _droneSession is null) return;
        if (!await _deviceOperationLock.WaitAsync(0)) return;
        IsBusy = true;
        var operation = BeginDeviceOperation();
        try
        {
            VerifyLocalId(node.NodeId);
            var type = _definitions.Find("uavcan.protocol.GetNodeInfo")!;
            var source = byte.Parse(LocalNodeIdText, CultureInfo.InvariantCulture);
            var transferId = _nodeRequestTransferIds.GetValueOrDefault(node.NodeId);
            _nodeRequestTransferIds[node.NodeId] = (byte)((transferId + 1) & 31);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(operation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await using var enumerator = _droneTransport.Transfers(timeout.Token).GetAsyncEnumerator(timeout.Token);
            var pending = enumerator.MoveNextAsync().AsTask();
            await _droneTransport.SendAsync(new DroneCanTransfer(new DroneCanTransferDescriptor(
                DroneCanTransferKind.ServiceRequest, type.DefaultDataTypeId!.Value, source, node.NodeId),
                16, transferId, DroneCanDsdlCodec.Encode(_definitions, type, false,
                    new Dictionary<string, object?>()), DateTimeOffset.UtcNow, type.Signature), timeout.Token);
            while (await pending)
            {
                var transfer = enumerator.Current;
                if (transfer.Descriptor.Kind == DroneCanTransferKind.ServiceResponse &&
                    transfer.Descriptor.SourceNodeId == node.NodeId &&
                    transfer.Descriptor.DestinationNodeId == source &&
                    transfer.Descriptor.DataTypeId == type.DefaultDataTypeId &&
                    transfer.TransferId == transferId)
                {
                    ApplyNodeInfo(node, DroneCanDsdlCodec.Decode(_definitions, type, true, transfer.Payload.Span));
                    _lastNodeFeedback = $"Node {node.NodeId}: {node.Name}";
                    NodeStatus = _lastNodeFeedback;
                    return;
                }
                pending = enumerator.MoveNextAsync().AsTask();
            }
            _lastNodeFeedback = $"Node {node.NodeId} did not return device information.";
            NodeStatus = _lastNodeFeedback;
        }
        catch (OperationCanceledException) { _lastNodeFeedback = "Device information request timed out or was cancelled."; NodeStatus = _lastNodeFeedback; }
        catch (Exception ex) { _lastNodeFeedback = ex.Message; NodeStatus = _lastNodeFeedback; }
        finally { EndDeviceOperation(operation); IsBusy = false; _deviceOperationLock.Release(); NotifyDeviceActions(); }
    }

    public async Task ReadSelectedNodeParametersAsync()
    {
        if (!CanReadParameters || SelectedNode is not { } node || _definitions is null ||
            _droneTransport is null || _droneSession is null) return;
        if (!await _deviceOperationLock.WaitAsync(0)) return;
        IsBusy = true;
        var operation = BeginDeviceOperation();
        try
        {
            VerifyLocalId(node.NodeId);
            _parameterService ??= new DroneCanParameterService(_droneTransport, _definitions,
                byte.Parse(LocalNodeIdText, CultureInfo.InvariantCulture))
            { MaximumParameterCount = 512, MaximumRetries = 3 };
            ParameterStatus = $"Reading parameters from node {node.NodeId}…";
            var token = operation.Token;
            var parameters = await _parameterService.GetAllAsync(node.NodeId, token);
            if (token.IsCancellationRequested || SelectedNode != node) return;
            var rows = parameters.Select(CanParameterRow.From).ToList();
            foreach (var row in rows) row.PropertyChanged += OnParameterRowChanged;
            if (_parametersByNode.TryGetValue(node.NodeId, out var previous))
                foreach (var oldRow in previous) oldRow.PropertyChanged -= OnParameterRowChanged;
            _parametersByNode[node.NodeId] = rows;
            var result = $"{rows.Count} parameters read from node {node.NodeId}. Select a value to edit.";
            _parameterStatusByNode[node.NodeId] = result;
            ShowNodeParameters(node);
        }
        catch (OperationCanceledException) { if (SelectedNode == node) ParameterStatus = "Parameter read cancelled."; }
        catch (Exception ex) { if (SelectedNode == node) ParameterStatus = $"Parameter read incomplete: {ex.Message}"; }
        finally { EndDeviceOperation(operation); IsBusy = false; _deviceOperationLock.Release(); NotifyDeviceActions(); }
    }

    public void StageParameterWrite()
    {
        if (!CanStageWrite) return;
        _confirmWrite = true;
        NotifyDeviceActions();
    }
    public void CancelParameterWrite()
    {
        _confirmWrite = false;
        NotifyDeviceActions();
    }
    public async Task ConfirmParameterWriteAsync()
    {
        if (!_confirmWrite || !CanStageWrite || SelectedNode is not { } node ||
            SelectedParameter is not { } row || _parameterService is null || _droneSession is null) return;
        if (!await _deviceOperationLock.WaitAsync(0)) return;
        _confirmWrite = false;
        IsBusy = true;
        var operation = BeginDeviceOperation();
        try
        {
            VerifyLocalId(node.NodeId);
            var before = row.Original;
            object value = before.Kind switch
            {
                DroneCanParameterValueKind.Integer => long.Parse(row.EditValue, CultureInfo.InvariantCulture),
                DroneCanParameterValueKind.Real => float.Parse(row.EditValue, CultureInfo.InvariantCulture),
                DroneCanParameterValueKind.Boolean => bool.Parse(row.EditValue),
                DroneCanParameterValueKind.String => row.EditValue,
                _ => throw new NotSupportedException("This parameter's type cannot be edited.")
            };
            if (value is IConvertible comparable && before.Kind is DroneCanParameterValueKind.Integer or DroneCanParameterValueKind.Real)
            {
                var numeric = comparable.ToDouble(CultureInfo.InvariantCulture);
                if (!double.IsFinite(numeric) ||
                    (before.Minimum is IConvertible min && numeric < min.ToDouble(CultureInfo.InvariantCulture)) ||
                    (before.Maximum is IConvertible max && numeric > max.ToDouble(CultureInfo.InvariantCulture)))
                    throw new ArgumentOutOfRangeException(nameof(row.EditValue), "Value is outside device limits.");
            }
            ParameterStatus = $"Writing {before.Name} to node {node.NodeId} and verifying readback…";
            var requested = before with { Value = value };
            var token = operation.Token;
            var response = await _parameterService.SetAsync(node.NodeId, requested, token);
            var readback = await _parameterService.ReadAsync(node.NodeId, before.Name, token);
            if (response.Kind != requested.Kind || readback.Kind != requested.Kind ||
                !ValuesEquivalent(readback.Value, value, before.Kind))
                throw new IOException($"Readback differs from requested value: {CanParameterRow.Format(readback.Value)}");
            if (token.IsCancellationRequested || SelectedParameter != row || SelectedNode != node) return;
            row.Apply(readback);
            ParameterStatus = $"Verified {before.Name} = {CanParameterRow.Format(readback.Value)} on node {node.NodeId}.";
            _parameterStatusByNode[node.NodeId] = ParameterStatus;
            OnPropertyChanged(nameof(ParameterCountSummary));
        }
        catch (OperationCanceledException) { ParameterStatus = "Write cancelled before verification."; }
        catch (Exception ex) { ParameterStatus = $"Write NOT verified: {ex.Message}"; }
        finally { EndDeviceOperation(operation); IsBusy = false; _deviceOperationLock.Release(); NotifyDeviceActions(); }
    }

    private static bool ValuesEquivalent(object? actual, object expected, DroneCanParameterValueKind type) => type switch
    {
        DroneCanParameterValueKind.Real => Math.Abs(Convert.ToSingle(actual, CultureInfo.InvariantCulture) -
            Convert.ToSingle(expected, CultureInfo.InvariantCulture)) <= Math.Max(1e-5f,
            Math.Abs(Convert.ToSingle(expected, CultureInfo.InvariantCulture)) * 1e-5f),
        DroneCanParameterValueKind.Integer => Convert.ToInt64(actual, CultureInfo.InvariantCulture) ==
            Convert.ToInt64(expected, CultureInfo.InvariantCulture),
        DroneCanParameterValueKind.Boolean => Convert.ToBoolean(actual) == Convert.ToBoolean(expected),
        _ => string.Equals(Convert.ToString(actual), Convert.ToString(expected), StringComparison.Ordinal)
    };

    private void ClearDroneCanTraffic()
    {
        _allTransfers.Clear();
        _groupByKey.Clear();
        MessageGroups.Clear();
        DecodedTransfers.Clear();
        SelectedDecoded = null;
        _totalTransfers = 0;
        foreach (var node in Nodes) node.Messages = 0;
        _nodeActivityDirty = true;
        RefreshNodeActivity();
    }

    public string ExportCsv(bool decoded)
    {
        var builder = new StringBuilder();
        static string Q(string text) => "\"" + text.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        if (decoded)
        {
            builder.AppendLine("Time,Source,Destination,Kind,Type,TransferId,Bytes,Fields");
            foreach (var row in _allTransfers)
                builder.AppendLine(string.Join(",", Q(row.Time), row.Source.ToString(CultureInfo.InvariantCulture), Q(row.Destination), Q(row.Direction),
                    Q(row.Type), row.TransferId.ToString(CultureInfo.InvariantCulture), row.PayloadSize.ToString(CultureInfo.InvariantCulture), Q(row.Fields)));
        }
        else
        {
            builder.AppendLine("Time,Bus,CAN_ID,Kind,DLC,Length,Bytes");
            foreach (var row in _capture.Snapshot(CanCaptureService.Capacity).Frames.Reverse())
                builder.AppendLine(string.Join(",", Q(row.ReceivedAt.ToLocalTime().ToString("O")), Q(row.BusLabel),
                    Q(row.IdHex), Q(row.Kind), row.Dlc.ToString(CultureInfo.InvariantCulture), row.Length.ToString(CultureInfo.InvariantCulture), Q(row.BytesHex)));
        }
        return builder.ToString();
    }
}
