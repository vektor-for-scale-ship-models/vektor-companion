using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Services;

/// <summary>Optional, presentation-only parameter hover text. Does not perform writes.</summary>
public sealed class ParameterHint : AvaloniaObject
{
    private ParameterHint() { }

    public static readonly AttachedProperty<string?> ParameterProperty =
        AvaloniaProperty.RegisterAttached<ParameterHint, Control, string?>("Parameter");

    private sealed class Entry(Control control)
    {
        public readonly WeakReference<Control> Control = new(control);
        public object? PriorTip;
        public bool PriorShowOnDisabled;
        public bool Captured;
        public bool Hooked;
    }
    private static readonly List<Entry> Entries = [];
    private static bool _enabled = true;

    static ParameterHint()
    {
        ParameterProperty.Changed.AddClassHandler<Control>((control, _) => Refresh(control));
        UiLanguage.Changed += (_, _) => SetEnabled(_enabled);
    }

    public static string? GetParameter(Control control) => control.GetValue(ParameterProperty);
    public static void SetParameter(Control control, string? value) => control.SetValue(ParameterProperty, value);

    public static void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        for (int i = Entries.Count - 1; i >= 0; i--)
        {
            if (!Entries[i].Control.TryGetTarget(out var control)) { Entries.RemoveAt(i); continue; }
            Update(control, Entries[i]);
        }
    }

    private static void Refresh(Control control)
    {
        var entry = Entries.FirstOrDefault(candidate =>
            candidate.Control.TryGetTarget(out var target) && ReferenceEquals(target, control));
        if (entry is null) { entry = new Entry(control); Entries.Add(entry); }
        // Defer initial capture until all XAML tooltip bindings are constructed.
        if (!entry.Hooked)
        {
            entry.Hooked = true;
            var current = entry;
            control.AttachedToVisualTree += (_, _) => Update(control, current);
        }
        Update(control, entry);
    }

    private static void Update(Control control, Entry entry)
    {
        // ToolTip.Tip from XAML may be assigned after our attached property.
        if (control.GetVisualRoot() is null) return;
        if (!entry.Captured)
        {
            entry.PriorTip = ToolTip.GetTip(control);
            entry.PriorShowOnDisabled = ToolTip.GetShowOnDisabled(control);
            entry.Captured = true;
        }
        var parameter = GetParameter(control);
        if (!_enabled || string.IsNullOrWhiteSpace(parameter))
        {
            ToolTip.SetTip(control, entry.PriorTip);
            ToolTip.SetShowOnDisabled(control, entry.PriorShowOnDisabled);
            return;
        }
        // Read-only widgets can still display a hint when the platform supports disabled hover.
        var prefix = UiLanguage.ResourceText("ParameterHoverPrefix");
        var existing = entry.PriorTip is string s && !string.IsNullOrWhiteSpace(s) ? s + "\n" : "";
        ToolTip.SetTip(control, existing + prefix + ": " + parameter.Trim());
        ToolTip.SetShowOnDisabled(control, true);
    }
}
