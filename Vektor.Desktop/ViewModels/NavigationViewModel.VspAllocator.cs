using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed partial class NavigationViewModel
{
    private (ReceivedNamedValueFloat Packet, DateTimeOffset At)? _allocatorSample;
    private double? _allocatorRate;
    private bool _allocatorAdvertised;
    private int? _allocatorMask;
    public bool HasAllocator => _allocatorAdvertised || _allocatorSample.HasValue;
    public IReadOnlyList<VspAllocatorFlagViewModel> AllocatorFlags { get; } =
        Enumerable.Range(0, 14).Select(bit => new VspAllocatorFlagViewModel(bit)).ToArray();
    public string AllocatorStatus => _allocatorRate == 0 ? Text("VspAllocatorOff") :
        _allocatorMask is int mask ? $"0x{mask:X4}" +
            ((mask & 0xC000) != 0 ? $" · {Text("NavUnknownReasons")} 0x{mask & 0xC000:X4}" : "") :
        Text(_allocatorSample.HasValue ? "NavStatusStale" : "NavWaitingStatus");

    private void ObserveAllocatorParameter(ReceivedParameter parameter)
    {
        if (parameter.Name == "VNAV_VSP_EN") _allocatorAdvertised = true;
        if (parameter.Name != "VSP_TEL_HZ") return;
        _allocatorRate = double.IsFinite(parameter.Value) && parameter.Value >= 0 ? parameter.Value : null;
        if (_allocatorRate == 0) _allocatorSample = null;
    }

    private void ReceiveAllocator(ReceivedNamedValueFloat packet, DateTimeOffset receivedAt)
    {
        if (_allocatorRate == 0 || (_allocatorSample is { } old && IsOlder(packet.TimeBootMs, old.Packet.TimeBootMs))) return;
        _allocatorSample = (packet, receivedAt);
    }

    private void PublishAllocator(DateTimeOffset now)
    {
        var lifetime = TimeSpan.FromSeconds(Math.Max(3, 3 / Math.Max(1, _allocatorRate ?? 1)));
        _allocatorMask = _allocatorRate != 0 && _allocatorSample is { } sample && now - sample.At <= lifetime
            ? ReadInteger(sample.Packet.Value, ushort.MaxValue) : null;
        OnPropertyChanged(nameof(HasAllocator));
        OnPropertyChanged(nameof(AllocatorStatus));
        foreach (var flag in AllocatorFlags) flag.Refresh(_allocatorMask);
    }

    private void ResetAllocator()
    {
        _allocatorSample = null;
        _allocatorRate = null;
        _allocatorMask = null;
        _allocatorAdvertised = false;
    }
}

public sealed class VspAllocatorFlagViewModel(int bit) : ViewModelBase
{
    private int? _mask;
    public string Label => $"{bit} · {UiLanguage.ResourceText("VspAllocatorBit" + bit)}";
    public bool IsActive => _mask is int mask && (mask & (1 << bit)) != 0;
    public bool IsPositive => IsActive && bit is 0 or 1 or 2 or 6 or 7;
    // Missing readiness/geometry is a blocker only while coordinated navigation is selected.
    // Inactive ownership is neutral: the requested navigation mode may not need it.
    public bool IsFault => (IsActive && bit is 8 or 9 or 10 or 11 or 12 or 13) ||
        (_mask is int mask && (mask & 1) != 0 && !IsActive && bit is 1 or 2);
    public string Status => UiLanguage.ResourceText(_mask is null ? "ThrUnknown" : IsActive ? "ThrSet" : "ThrClear");
    public string AccessibleStatus => $"{Label}: {Status}";
    public void Refresh(int? mask)
    {
        _mask = mask;
        OnPropertyChanged(string.Empty);
    }
}
