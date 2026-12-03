using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Views;

/// <summary>Application-level Virtual RC preferences, not a transmitter-owned settings dialog.</summary>
public sealed partial class VirtualRcSettingsPanel : UserControl
{
    private readonly Grid[] _editorRows;
    public VirtualRcSettingsPanel()
    {
        AvaloniaXamlLoader.Load(this);
        if (UiPlatform.IsAndroid)
        {
            this.FindControl<CheckBox>("VirtualRcFocusEditor")!.IsVisible = false;
            this.FindControl<TextBlock>("AndroidVirtualRcLifecycleNotice")!.IsVisible = true;
        }
        var root = this.FindControl<Border>("VirtualRcPreferencesRoot")!;
        var stack = (StackPanel)root.Child!;
        _editorRows = stack.Children.OfType<Grid>().ToArray();
        SizeChanged += (_, _) => UpdateEditorWidths();
    }

    private void UpdateEditorWidths()
    {
        // Preserve familiar grid labels on desktop while keeping fields usable in
        // narrow Settings panes and MFD layouts.
        var compact = Bounds.Width > 0 && Bounds.Width < 455;
        foreach (var row in _editorRows)
        {
            row.ColumnDefinitions[0].Width = new GridLength(compact ? 116 : 190);
            row.ColumnDefinitions[1].Width = compact ? new GridLength(1, GridUnitType.Star)
                : new GridLength(row.ColumnDefinitions[2].Width.GridUnitType == GridUnitType.Auto ? 110 : 170);
        }
    }
}
