using System.Collections.Specialized;
using System.ComponentModel;
using Vektor.Desktop.Services.Can;

namespace Vektor.Desktop.ViewModels;

/// <summary>
/// Presentation state for the device-first CAN workbench. Kept separate from
/// the transport and DroneCAN request implementation so switching UI panels
/// never starts a bus operation implicitly.
/// </summary>
public sealed partial class CanExplorerViewModel
{
    private void RefreshNodeList()
    {
        var query = NodeSearchText.Trim();
        var matching = Nodes.Where(node => query.Length == 0 ||
            node.NodeId.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) ||
            node.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            node.Health.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            node.Mode.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(node => node.NodeId).ToArray();
        foreach (var row in VisibleNodes.ToArray())
            if (!matching.Contains(row)) VisibleNodes.Remove(row);
        for (var index = 0; index < matching.Length; index++)
        {
            var existingIndex = VisibleNodes.IndexOf(matching[index]);
            if (existingIndex == index) continue;
            if (existingIndex >= 0) VisibleNodes.Move(existingIndex, index);
            else VisibleNodes.Insert(index, matching[index]);
        }
    }

    private void ShowNodeParameters(CanNodeRow? node)
    {
        Parameters.Clear();
        if (node is not null && _parametersByNode.TryGetValue(node.NodeId, out var cached))
            foreach (var row in cached) Parameters.Add(row);
        ParameterStatus = node is null ? "Choose a device to inspect its parameters."
            : _parameterStatusByNode.GetValueOrDefault(node.NodeId,
                $"Node {node.NodeId}: select Read parameters to query this device.");
        RefreshParameterList();
    }

    private void RefreshParameterList()
    {
        var query = ParameterSearchText.Trim();
        var matching = Parameters.Where(row => query.Length == 0 ||
            row.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            row.Kind.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            row.Value.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var row in VisibleParameters.ToArray())
            if (!matching.Contains(row)) VisibleParameters.Remove(row);
        for (var index = 0; index < matching.Length; index++)
        {
            var existingIndex = VisibleParameters.IndexOf(matching[index]);
            if (existingIndex == index) continue;
            if (existingIndex >= 0) VisibleParameters.Move(existingIndex, index);
            else VisibleParameters.Insert(index, matching[index]);
        }
        OnPropertyChanged(nameof(ParameterCountSummary));
    }

    private void OnParameterRowChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(CanParameterRow.EditValue)) return;
        // A confirmation is bound to exactly the value the operator reviewed.
        // Editing it again requires the operator to stage the change again.
        _confirmWrite = false;
        OnPropertyChanged(nameof(ParameterCountSummary));
        NotifyDeviceActions();
    }

    public void RevertSelectedParameter()
    {
        if (SelectedParameter is not { } row) return;
        row.EditValue = row.Value;
        CancelParameterWrite();
        NotifyDeviceActions();
    }

    private void RefreshNodeActivity()
    {
        _nodeActivityDirty = false;
        var nodeId = SelectedNode?.NodeId;
        var groups = nodeId is null ? Array.Empty<CanMessageGroupRow>() :
            MessageGroups.Where(group => group.Source == nodeId).OrderBy(group => group.Type).ToArray();
        foreach (var row in NodeLiveMessages.ToArray())
            if (!groups.Contains(row)) NodeLiveMessages.Remove(row);
        for (var index = 0; index < groups.Length; index++)
        {
            var existingIndex = NodeLiveMessages.IndexOf(groups[index]);
            if (existingIndex == index) continue;
            if (existingIndex >= 0) NodeLiveMessages.Move(existingIndex, index);
            else NodeLiveMessages.Insert(index, groups[index]);
        }
        // Include responses and requests *addressed to* the selected node, not
        // only broadcasts originating from it.
        var recent = nodeId is null ? Array.Empty<CanDecodedRow>() :
            _allTransfers.Reverse().Where(row => row.Source == nodeId ||
                row.Destination == nodeId.Value.ToString()).Take(120).ToArray();
        foreach (var row in NodeTransfers.ToArray())
            if (!recent.Contains(row)) NodeTransfers.Remove(row);
        for (var index = 0; index < recent.Length; index++)
        {
            var existingIndex = NodeTransfers.IndexOf(recent[index]);
            if (existingIndex == index) continue;
            if (existingIndex >= 0) NodeTransfers.Move(existingIndex, index);
            else NodeTransfers.Insert(index, recent[index]);
        }
        if (SelectedNodeMessage is not null && !groups.Contains(SelectedNodeMessage)) SelectedNodeMessage = null;
        if (SelectedNodeTransfer is not null && !recent.Contains(SelectedNodeTransfer)) SelectedNodeTransfer = null;
        OnPropertyChanged(nameof(NodeMessageDetails));
    }

    public void InspectSelectedNodeTraffic()
    {
        if (SelectedNode is null) return;
        ShowSelectedNodeOnly = true;
        TrafficTabIndex = 0;
        WorkspaceIndex = 1;
    }

    public void OpenDecodedSourceNode()
    {
        if (SelectedDecoded is not { } transfer) return;
        if (!_nodeById.TryGetValue(transfer.Source, out var node)) return;
        SelectedNode = node;
        SelectedDeviceTabIndex = 0;
        WorkspaceIndex = 0;
    }
}
