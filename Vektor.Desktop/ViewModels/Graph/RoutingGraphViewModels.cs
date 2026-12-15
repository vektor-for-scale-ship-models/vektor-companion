using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels.Graph;

public enum RoutingConnectorFlow
{
    Input,
    Output
}

public sealed class RoutingGraphConnectorViewModel : ViewModelBase
{
    private Point _anchor;
    private bool _isConnected;
    private string _alias = string.Empty;
    private bool _showLiveTelemetry;
    private bool _hasLiveValue;
    private ushort _liveValue;
    private int? _physicalCount;
    private readonly int _pwmNumber;

    public RoutingGraphConnectorViewModel(string endpoint, RoutingConnectorFlow flow)
    {
        Endpoint = endpoint;
        Flow = flow;
        _pwmNumber = endpoint.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)
                     && int.TryParse(endpoint.AsSpan(3), out var number) && number is >= 1 and <= 32
            ? number : 0;
    }

    private string _functionLabel = "";
    private bool _canReceiveInput = true;
    public bool CanReceiveInput
    {
        get => _canReceiveInput;
        set => SetField(ref _canReceiveInput, value);
    }
    public string FunctionLabel
    {
        get => _functionLabel;
        set { if (SetField(ref _functionLabel, value)) RaiseDisplayProperties(); }
    }
    public string Endpoint { get; }
    public string Title => Endpoint;
    public string Label => Endpoint.StartsWith("VSP", StringComparison.Ordinal) || Endpoint.StartsWith("AZI", StringComparison.Ordinal) || Endpoint.StartsWith("OMNI", StringComparison.Ordinal) || Endpoint.StartsWith("THR", StringComparison.Ordinal) ? Endpoint : Endpoint.Contains('.') ? Endpoint[(Endpoint.LastIndexOf('.') + 1)..] : Endpoint;

    public string Alias
    {
        get => _alias;
        set
        {
            if (!SetField(ref _alias, value)) return;
            RaiseDisplayProperties();
        }
    }

    public bool IsPhysical => _pwmNumber > 0 && PhysicalPwmPorts.IsPhysical(_pwmNumber, _physicalCount);
    public bool IsVirtual => _pwmNumber > 0 && _physicalCount.HasValue && !IsPhysical;
    public string PhysicalHint => _pwmNumber == 0 || !_physicalCount.HasValue ? string.Empty
        : IsPhysical ? Vektor.Desktop.Localization.UiLanguage.Text("Physical output")
                     : Vektor.Desktop.Localization.UiLanguage.Text("Logical endpoint");
    public void RefreshPhysicalHint()
    {
        OnPropertyChanged(nameof(PhysicalHint));
        OnPropertyChanged(nameof(ToolTipText));
    }

    public void SetPhysicalPortCount(int? count)
    {
        if (_physicalCount == count || _pwmNumber == 0) return;
        _physicalCount = count;
        OnPropertyChanged(nameof(IsPhysical));
        OnPropertyChanged(nameof(IsVirtual));
        OnPropertyChanged(nameof(PhysicalHint));
        OnPropertyChanged(nameof(ToolTipText));
    }

    public string BaseDisplayLabel => !string.IsNullOrWhiteSpace(FunctionLabel) ? FunctionLabel
        : string.IsNullOrWhiteSpace(Alias) ? Label : $"{Label} ({Alias})";
    public string DisplayLabel => ShowLiveTelemetry
        ? $"{BaseDisplayLabel} · {LiveValueText}"
        : BaseDisplayLabel;

    public string LiveValueText => HasLiveValue ? $"{LiveValue} µs" : "—";
    public string ToolTipText => $"{Endpoint}" +
        (string.IsNullOrEmpty(PhysicalHint) ? string.Empty : $" · {PhysicalHint}") +
        (ShowLiveTelemetry ? $" · {LiveValueText}" : string.Empty);

    public RoutingConnectorFlow Flow { get; }

    public bool ShowLiveTelemetry
    {
        get => _showLiveTelemetry;
        set
        {
            if (!SetField(ref _showLiveTelemetry, value)) return;
            RaiseDisplayProperties();
        }
    }

    public bool HasLiveValue
    {
        get => _hasLiveValue;
        private set
        {
            if (!SetField(ref _hasLiveValue, value)) return;
            RaiseDisplayProperties();
        }
    }

    public ushort LiveValue
    {
        get => _liveValue;
        private set
        {
            if (!SetField(ref _liveValue, value)) return;
            RaiseDisplayProperties();
        }
    }

    public void SetLiveTelemetry(bool hasValue, ushort value)
    {
        var changed = _hasLiveValue != hasValue || _liveValue != value;
        _hasLiveValue = hasValue;
        _liveValue = hasValue ? value : (ushort)0;
        if (!changed) return;
        OnPropertyChanged(nameof(HasLiveValue));
        OnPropertyChanged(nameof(LiveValue));
        RaiseDisplayProperties();
    }

    public Point Anchor
    {
        get => _anchor;
        set => SetField(ref _anchor, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set => SetField(ref _isConnected, value);
    }

    private void RaiseDisplayProperties()
    {
        OnPropertyChanged(nameof(BaseDisplayLabel));
        OnPropertyChanged(nameof(DisplayLabel));
        OnPropertyChanged(nameof(LiveValueText));
        OnPropertyChanged(nameof(ToolTipText));
    }
}

public sealed class RoutingGraphNodeViewModel : ViewModelBase
{
    private Point _location;

    public RoutingGraphNodeViewModel(
        string title,
        Point location,
        double width,
        ComponentNodeContentViewModel? component = null)
    {
        Title = title;
        _location = location;
        Width = width;
        Component = component;
    }

    public string Title { get; }
    public double Width { get; }
    public bool HasParameters => Component is not null;
    public ComponentNodeContentViewModel? Component { get; }

    public Point Location
    {
        get => _location;
        set => SetField(ref _location, value);
    }

    public ObservableCollection<RoutingGraphConnectorViewModel> Inputs { get; } = [];
    public ObservableCollection<RoutingGraphConnectorViewModel> Outputs { get; } = [];
}

public sealed class RoutingGraphConnectionViewModel : ViewModelBase, IDisposable
{
    private readonly RoutingGraphViewModel _graph;
    private bool _isModified;
    private bool _isNewRoute;
    private bool _hasProblem;
    private string _status = "Active";

    public RoutingGraphConnectionViewModel(
        RoutingGraphViewModel graph,
        int slot,
        RoutingGraphConnectorViewModel source,
        RoutingGraphConnectorViewModel target)
    {
        _graph = graph;
        Slot = slot;
        Source = source;
        Target = target;
        DisconnectCommand = new DelegateCommand(_ => _graph.RemoveConnection(this));
        Source.PropertyChanged += ConnectorOnPropertyChanged;
        Target.PropertyChanged += ConnectorOnPropertyChanged;
    }

    public int Slot { get; }
    public bool IsFunctionDraft => false;
    public string RouteName => $"RT{Slot}";
    public RoutingGraphConnectorViewModel Source { get; }
    public RoutingGraphConnectorViewModel Target { get; }
    public ICommand DisconnectCommand { get; }

    public bool IsModified
    {
        get => _isModified;
        private set => SetField(ref _isModified, value);
    }

    public bool IsNewRoute
    {
        get => _isNewRoute;
        private set => SetField(ref _isNewRoute, value);
    }

    public bool HasProblem
    {
        get => _hasProblem;
        private set => SetField(ref _hasProblem, value);
    }

    public string Status
    {
        get => _status;
        private set
        {
            if (!SetField(ref _status, value)) return;
            OnPropertyChanged(nameof(ToolTipText));
        }
    }

    public string ToolTipText
    {
        get
        {
            var route = $"{RouteName} · {Source.BaseDisplayLabel} → {Target.BaseDisplayLabel}";
            var live = _graph.ShowLiveTelemetry
                ? $" · {Source.LiveValueText} → {Target.LiveValueText}"
                : string.Empty;
            return $"{route} · {Status}{live}";
        }
    }

    public void SetState(bool modified, bool isNewRoute, bool hasProblem, string status)
    {
        IsModified = modified && !isNewRoute;
        IsNewRoute = isNewRoute;
        HasProblem = hasProblem;
        Status = status;
        OnPropertyChanged(nameof(ToolTipText));
    }

    public void RefreshLiveSummary() => OnPropertyChanged(nameof(ToolTipText));

    public void Dispose()
    {
        Source.PropertyChanged -= ConnectorOnPropertyChanged;
        Target.PropertyChanged -= ConnectorOnPropertyChanged;
    }

    private void ConnectorOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RoutingGraphConnectorViewModel.LiveValue)
            or nameof(RoutingGraphConnectorViewModel.HasLiveValue)
            or nameof(RoutingGraphConnectorViewModel.Alias)
            or nameof(RoutingGraphConnectorViewModel.ShowLiveTelemetry))
        {
            OnPropertyChanged(nameof(ToolTipText));
        }
    }
}

public sealed class RoutingPendingConnectionViewModel
{
}

public sealed class RoutingGraphViewModel : ViewModelBase
{
    private readonly Dictionary<string, RoutingGraphConnectorViewModel> _connectors =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Point> _defaultLocations =
        new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressChanged;
    private bool _showLiveTelemetry;
    private string _functionGraphMode = "Combined";
    private readonly Dictionary<string, Point> _functionPositions = new(StringComparer.Ordinal);
    private FunctionSlotViewModel[] _functions = [];
    public Action<int, string>? FunctionInputAssigned { get; set; }

    public RoutingGraphViewModel(ComponentNodeContentViewModel vsp1, ComponentNodeContentViewModel vsp2)
        : this() => BuildNodes(vsp1, vsp2);

    internal RoutingGraphViewModel()
    {
        PendingConnection = new RoutingPendingConnectionViewModel();
        CreateConnectionCommand = new DelegateCommand(parameter =>
        {
            if (parameter is ITuple { Length: 2 } endpoints
                && endpoints[0] is RoutingGraphConnectorViewModel source
                && endpoints[1] is RoutingGraphConnectorViewModel target)
            {
                Connect(source, target);
            }
        });
        DisconnectConnectorCommand = new DelegateCommand(parameter =>
        {
            if (parameter is RoutingGraphConnectorViewModel connector)
            {
                foreach (var connection in Connections
                             .Where(c => ReferenceEquals(c.Source, connector) || ReferenceEquals(c.Target, connector))
                             .ToArray())
                {
                    RemoveConnection(connection);
                }
            }
        });

    }

    public ObservableCollection<RoutingGraphNodeViewModel> Nodes { get; } = [];
    public ObservableCollection<RoutingGraphConnectionViewModel> Connections { get; } = [];
    public RoutingPendingConnectionViewModel PendingConnection { get; }
    public ICommand CreateConnectionCommand { get; }
    public ICommand DisconnectConnectorCommand { get; }
    public Func<bool>? CanEditGraph { get; set; }
    public Func<int, bool>? IsSlotAvailable { get; set; }
    public Func<string, bool>? IsDestinationAvailable { get; set; }
    internal Func<string, string, bool>? CanConnectEndpoints { get; set; }
    internal Func<RoutingGraphConnectionViewModel, bool>? CanDisconnectRoute { get; set; }
    internal int SlotCount { get; init; } = 32;

    public bool ShowLiveTelemetry
    {
        get => _showLiveTelemetry;
        set
        {
            if (!SetField(ref _showLiveTelemetry, value)) return;
            foreach (var connector in _connectors.Values)
                connector.ShowLiveTelemetry = value;
            foreach (var connection in Connections)
                connection.RefreshLiveSummary();
        }
    }

    public event EventHandler? ConnectionsChanged;

    public void SetPhysicalPortCount(int? count)
    {
        foreach (var connector in _connectors.Values)
            connector.SetPhysicalPortCount(count);
    }

    public void RefreshPhysicalHints()
    {
        foreach (var connector in _connectors.Values)
            connector.RefreshPhysicalHint();
    }

    public bool ContainsEndpoint(string endpoint) => _connectors.ContainsKey(endpoint);

    public void SetFunctionGraphMode(string mode)
    {
        var normalized = mode == "Separate" ? "Separate" : "Combined";
        if (_functionGraphMode == normalized && Nodes.Any(n => n.Title == "Functions" || n.Title.StartsWith("FNC "))) return;
        _functionGraphMode = normalized;
        RefreshFunctions(_functions);
    }

    public void RefreshFunctions(IEnumerable<FunctionSlotViewModel> slots)
    {
        _functions = slots.ToArray();
        // Keep manually positioned nodes steady when a function is renamed or its
        // configuration changes. Separate/combined layouts retain independent positions.
        foreach (var node in Nodes.Where(n => n.Title == "Functions" || n.Title.StartsWith("FNC ")))
        {
            var key = node.Title == "Functions" ? "Functions" :
                      $"FNC {node.Title.Split(' ')[1]}";
            _functionPositions[key] = node.Location;
        }
        // All function connections are real RT1..RT32 connections. During node
        // reconstruction dispose old connectors, then RoutingViewModel rebuilds
        // connections from its authoritative table rows.
        foreach (var connection in Connections.Where(c => c.Target.Endpoint.StartsWith("FUNC", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            Connections.Remove(connection);
            connection.Dispose();
        }
        foreach (var endpoint in _connectors.Keys.Where(k => k.StartsWith("FUNC", StringComparison.OrdinalIgnoreCase)).ToArray())
            _connectors.Remove(endpoint);
        foreach (var node in Nodes.Where(n => n.Title == "Functions" || n.Title.StartsWith("FNC ")).ToArray())
            Nodes.Remove(node);

        if (_functionGraphMode == "Combined")
        {
            var node = AddNode("Functions", _functionPositions.GetValueOrDefault("Functions", new Point(385, 930)), 238);
            foreach (var slot in _functions)
            {
                AddInput(node, slot.Endpoint);
                _connectors[slot.Endpoint].FunctionLabel = slot.GraphLabel;
                _connectors[slot.Endpoint].CanReceiveInput = true;
            }
        }
        else
        {
            var i = 0;
            foreach (var slot in _functions)
            {
                var position = _functionPositions.GetValueOrDefault($"FNC {slot.Number}",
                    new Point(385 + (i / 5) * 245, 930 + (i % 5) * 96));
                var node = AddNode($"FNC {slot.Number} · {slot.DisplayName}", position, 222);
                AddInput(node, slot.Endpoint);
                _connectors[slot.Endpoint].FunctionLabel = slot.GraphLabel;
                i++;
            }
        }
        RefreshConnectedState();
    }

    private readonly Dictionary<string, Point> _sequencerPositions = new();
    internal void RefreshSequencer(SequencerDocument? document, int laneCount)
    {
        foreach (var connection in Connections.Where(c => c.Source.Endpoint.StartsWith("SEQ", StringComparison.Ordinal) || c.Target.Endpoint.StartsWith("SEQ", StringComparison.Ordinal)).ToArray())
        { Connections.Remove(connection); connection.Dispose(); }
        foreach (var node in Nodes.Where(n => n.Outputs.Any(c => c.Endpoint.StartsWith("SEQ", StringComparison.Ordinal)) || n.Inputs.Any(c => c.Endpoint.StartsWith("SEQ", StringComparison.Ordinal))).ToArray())
        {
            var key = node.Outputs.FirstOrDefault()?.Endpoint ?? "SEQ.TRIGGER";
            _sequencerPositions[key] = node.Location; Nodes.Remove(node);
        }
        foreach (var endpoint in _connectors.Keys.Where(k => k.StartsWith("SEQ", StringComparison.Ordinal)).ToArray()) _connectors.Remove(endpoint);
        if (document != null)
        {
            for (var i = 0; i < Math.Min(laneCount, document.Lanes.Count); i++)
            {
                var lane = document.Lanes[i]; if (!lane.Enabled) continue;
                var endpoint = VektorSequencerProtocol.Output(i + 1);
                var label = string.IsNullOrWhiteSpace(lane.Name) ? $"Lane {i + 1}" : lane.Name;
                var node = AddNode($"SEQ{i + 1} · {label}", _sequencerPositions.GetValueOrDefault(endpoint, new Point(385 + (i / 4) * 230, 1100 + (i % 4) * 110)), 205);
                AddOutput(node, endpoint);
            }
        }
        RefreshConnectedState();
    }

    public void Connect(RoutingGraphConnectorViewModel first, RoutingGraphConnectorViewModel second)
    {
        if (CanEditGraph?.Invoke() == false) return;
        RoutingGraphConnectorViewModel source;
        RoutingGraphConnectorViewModel target;

        if (first.Flow == RoutingConnectorFlow.Output && second.Flow == RoutingConnectorFlow.Input)
        {
            source = first;
            target = second;
        }
        else if (second.Flow == RoutingConnectorFlow.Output && first.Flow == RoutingConnectorFlow.Input)
        {
            source = second;
            target = first;
        }
        else
        {
            return;
        }

        // FUNCn.IN is a normal firmware destination; the generic RT slot allocator
        // below handles RC, VSP and thruster producers without local-only drafts.

        if (ReferenceEquals(source, target)
            || RouteEndpointRules.IsSameComponent(source.Endpoint, target.Endpoint)
            || Connections.Any(c => ReferenceEquals(c.Source, source) && ReferenceEquals(c.Target, target))
            || Connections.Any(c => ReferenceEquals(c.Target, target))
            || CanConnectEndpoints?.Invoke(source.Endpoint, target.Endpoint) == false
            || (IsDestinationAvailable is not null && !IsDestinationAvailable(target.Endpoint)))
        {
            return;
        }

        var slot = Enumerable.Range(1, SlotCount)
            .FirstOrDefault(candidate => Connections.All(c => c.Slot != candidate)
                                         && (IsSlotAvailable?.Invoke(candidate) ?? true));
        if (slot == 0)
        {
            return;
        }

        AddConnectionInternal(slot, source, target);
        RefreshConnectedState();
        RaiseChanged();
    }

    public bool RemoveConnection(RoutingGraphConnectionViewModel connection)
    {
        if (CanEditGraph?.Invoke() == false || CanDisconnectRoute?.Invoke(connection) == false) return false;
        var removed = Connections.Remove(connection);
        if (!removed)
        {
            return false;
        }

        connection.Dispose();
        RefreshConnectedState();
        RaiseChanged();
        return true;
    }

    public void RebuildConnections(IEnumerable<(int Slot, string Source, string Destination)> routes)
    {
        _suppressChanged = true;
        try
        {
            foreach (var existing in Connections) existing.Dispose();
            Connections.Clear();
            foreach (var route in routes.OrderBy(r => r.Slot))
            {
                if (!_connectors.TryGetValue(route.Source, out var source)
                    || !_connectors.TryGetValue(route.Destination, out var target)
                    || source.Flow != RoutingConnectorFlow.Output
                    || target.Flow != RoutingConnectorFlow.Input
                    || RouteEndpointRules.IsSameComponent(source.Endpoint, target.Endpoint))
                {
                    continue;
                }

                AddConnectionInternal(route.Slot, source, target);
            }

            RefreshConnectedState();
        }
        finally
        {
            _suppressChanged = false;
        }
    }

    public void SetEndpointAliases(IReadOnlyDictionary<string, string> aliases)
    {
        foreach (var connector in _connectors.Values)
            connector.Alias = aliases.TryGetValue(connector.Endpoint, out var alias) ? alias : string.Empty;
    }

    public void UpdateLiveTelemetry(Func<string, ushort?> valueProvider)
    {
        foreach (var connector in _connectors.Values)
        {
            var value = valueProvider(connector.Endpoint);
            connector.SetLiveTelemetry(value.HasValue, value.GetValueOrDefault());
        }

        foreach (var connection in Connections)
            connection.RefreshLiveSummary();
    }

    public void SetConnectionState(int slot, bool modified, bool isNewRoute, bool hasProblem, string status)
    {
        var connection = Connections.FirstOrDefault(candidate => candidate.Slot == slot);
        connection?.SetState(modified, isNewRoute, hasProblem, status);
    }

    public void ResetLayout() => AutoArrange();

    public void AutoArrange()
    {
        var rc = Nodes.FirstOrDefault(node => string.Equals(node.Title, "RC Inputs", StringComparison.OrdinalIgnoreCase));
        var componentNodes = Nodes.Where(IsLogicComponentNode).ToArray();
        var pwm1 = Nodes.FirstOrDefault(node => string.Equals(node.Title, "PWM Outputs 1-16", StringComparison.OrdinalIgnoreCase));
        var pwm2 = Nodes.FirstOrDefault(node => string.Equals(node.Title, "PWM Outputs 17-32", StringComparison.OrdinalIgnoreCase));

        if (rc is not null)
            rc.Location = new Point(55, 55);

        var orderedComponents = componentNodes
            .Select(node => (Node: node, Score: CalculateComponentVerticalScore(node)))
            .OrderBy(item => item.Score)
            .ThenBy(item => ComponentDefaultOrder(item.Node.Title))
            .ToArray();

        const double componentX = 385d;
        const double firstY = 70d;
        const double minimumGap = 210d;
        var nextY = firstY;
        for (var i = 0; i < orderedComponents.Length; i++)
        {
            // Connection score influences the order, while the fixed spacing keeps the
            // four firmware logic components readable even when several are chained.
            orderedComponents[i].Node.Location = new Point(componentX, nextY);
            nextY += Math.Max(minimumGap, 75 + 32 * Math.Max(orderedComponents[i].Node.Inputs.Count, orderedComponents[i].Node.Outputs.Count));
        }

        if (pwm1 is not null)
            pwm1.Location = new Point(735, 50);
        if (pwm2 is not null)
            pwm2.Location = new Point(970, 50);

        foreach (var node in Nodes)
            _defaultLocations[node.Title] = node.Location;
    }

    private static bool IsLogicComponentNode(RoutingGraphNodeViewModel node) =>
        node.Title.Equals("Functions", StringComparison.OrdinalIgnoreCase)
        || node.Title.StartsWith("FNC ", StringComparison.OrdinalIgnoreCase)
        || node.Title.Equals("VSP1", StringComparison.OrdinalIgnoreCase)
        || node.Title.Equals("VSP2", StringComparison.OrdinalIgnoreCase)
        || node.Title is "VSP" or "AZI" or "OMNI+"
        || node.Title.Equals("Bow Thruster", StringComparison.OrdinalIgnoreCase)
        || node.Title.Equals("Stern Thruster", StringComparison.OrdinalIgnoreCase);

    private static int ComponentDefaultOrder(string title) => title switch
    {
        "VSP" => 0,
        "VSP2" => 1,
        "AZI" => 2,
        "AZI2" => 3,
        "OMNI+" => 2,
        "OMNI2" => 3,
        "Bow Thruster" => 4,
        "Stern Thruster" => 5,
        _ => 99
    };

    private double CalculateComponentVerticalScore(RoutingGraphNodeViewModel node)
    {
        var related = Connections.Where(connection =>
                node.Inputs.Contains(connection.Target) || node.Outputs.Contains(connection.Source))
            .ToArray();

        if (related.Length == 0)
            return 100d + ComponentDefaultOrder(node.Title);

        var scores = new List<double>();
        foreach (var connection in related)
        {
            if (node.Outputs.Contains(connection.Source))
                scores.Add(EndpointOrder(connection.Target.Endpoint));
            else if (node.Inputs.Contains(connection.Target))
                scores.Add(EndpointOrder(connection.Source.Endpoint));
        }

        return scores.Count == 0 ? 100d + ComponentDefaultOrder(node.Title) : scores.Average();
    }

    private static int EndpointOrder(string endpoint)
    {
        if (endpoint.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(endpoint.AsSpan(3), out var pwm))
            return ((Math.Max(1, pwm) - 1) % 16) + 1;
        if (endpoint.StartsWith("RC", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(endpoint.AsSpan(2), out var rc))
            return rc;
        return 16;
    }

    private void BuildNodes(ComponentNodeContentViewModel vsp1, ComponentNodeContentViewModel vsp2)
    {
        var rc = AddNode("RC Inputs", new Point(55, 55), 190);
        for (var i = 1; i <= 18; i++)
            AddOutput(rc, $"RC{i}");

        SetPropulsionNodes(PropulsionFamily.Vsp);

        var pwm1 = AddNode("PWM Outputs 1-16", new Point(735, 50), 210);
        for (var i = 1; i <= 16; i++)
            AddInput(pwm1, $"PWM{i}");

        var pwm2 = AddNode("PWM Outputs 17-32", new Point(970, 50), 220);
        for (var i = 17; i <= 32; i++)
            AddInput(pwm2, $"PWM{i}");
    }

    internal void ClearNodes()
    {
        RebuildConnections([]);
        Nodes.Clear();
        _visiblePropulsion = null;
        _connectors.Clear();
        _defaultLocations.Clear();
    }

    private PropulsionFamily? _visiblePropulsion;
    internal bool SetPropulsionNodes(PropulsionFamily? family)
    {
        if (_visiblePropulsion == family) return false;
        _visiblePropulsion = family;
        var existing = Nodes.Where(n => n.Title is "VSP" or "AZI" or "OMNI+" or "Bow Thruster" or "Stern Thruster").ToArray();
        foreach (var node in existing)
        {
            foreach (var connector in node.Inputs.Concat(node.Outputs)) _connectors.Remove(connector.Endpoint);
            Nodes.Remove(node); _defaultLocations.Remove(node.Title);
        }
        if (family is null) return true;
        var main = AddNode(family == PropulsionFamily.Vsp ? "VSP" : family == PropulsionFamily.Azi ? "AZI" : "OMNI+", new Point(385,115), 285);
        if (family == PropulsionFamily.Vsp)
        {
            for (var i=1;i<=2;i++)
            {
                foreach (var port in new[]{"IN1","IN2","RPM_IN"}) AddInput(main,$"VSP{i}.{port}");
                foreach (var port in new[]{"OUT1","OUT2","RPM_OUT"}) AddOutput(main,$"VSP{i}.{port}");
            }
        }
        else if (family == PropulsionFamily.Azi)
        {
            foreach (var code in new[]{141,142,151,152})
            {
                AddInput(main,AzipodRouteEndpoints.Decode(code,false)!);
                AddOutput(main,AzipodRouteEndpoints.Decode(code,true)!);
            }
        }
        else
        {
            foreach (var code in new[]{161,162,163}) AddInput(main,OmniRouteEndpoints.Decode(code,false)!);
            foreach (var code in new[]{161,171}) AddOutput(main,OmniRouteEndpoints.Decode(code,true)!);
            AddOutput(main,"THRBOW.OUT"); AddOutput(main,"THRSTN.OUT");
        }
        if (family != PropulsionFamily.Omni)
        {
            var bow=AddNode("Bow Thruster",new Point(385,600),165);
            AddInput(bow,"THRBOW.IN"); AddOutput(bow,"THRBOW.OUT");
            var stern=AddNode("Stern Thruster",new Point(385,735),165);
            AddInput(stern,"THRSTN.IN"); AddOutput(stern,"THRSTN.OUT");
        }
        return true;
    }

    internal RoutingGraphNodeViewModel AddNode(
        string title,
        Point location,
        double width,
        ComponentNodeContentViewModel? component = null)
    {
        var node = new RoutingGraphNodeViewModel(title, location, width, component);
        Nodes.Add(node);
        _defaultLocations[title] = location;
        return node;
    }

    internal void AddInput(RoutingGraphNodeViewModel node, string endpoint)
    {
        var connector = new RoutingGraphConnectorViewModel(endpoint, RoutingConnectorFlow.Input)
        {
            ShowLiveTelemetry = ShowLiveTelemetry
        };
        node.Inputs.Add(connector);
        _connectors[endpoint] = connector;
    }

    internal void AddOutput(RoutingGraphNodeViewModel node, string endpoint)
    {
        var connector = new RoutingGraphConnectorViewModel(endpoint, RoutingConnectorFlow.Output)
        {
            ShowLiveTelemetry = ShowLiveTelemetry
        };
        node.Outputs.Add(connector);
        _connectors[endpoint] = connector;
    }

    private void AddConnectionInternal(
        int slot,
        RoutingGraphConnectorViewModel source,
        RoutingGraphConnectorViewModel target)
    {
        Connections.Add(new RoutingGraphConnectionViewModel(this, slot, source, target));
    }

    private void RefreshConnectedState()
    {
        foreach (var connector in _connectors.Values)
            connector.IsConnected = false;

        foreach (var connection in Connections)
        {
            connection.Source.IsConnected = true;
            connection.Target.IsConnected = true;
        }
    }

    private void RaiseChanged()
    {
        if (!_suppressChanged)
            ConnectionsChanged?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class DelegateCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public DelegateCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
