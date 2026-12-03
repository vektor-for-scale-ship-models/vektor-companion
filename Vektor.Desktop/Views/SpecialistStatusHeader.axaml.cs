using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace Vektor.Desktop.Views;

/// <summary>Reads the owning shell's live status, without replacing the page's DataContext.</summary>
public sealed partial class SpecialistStatusHeader : UserControl
{
    private MainView? _shell;
    public SpecialistStatusHeader()
    {
        AvaloniaXamlLoader.Load(this);
        AttachedToVisualTree += (_, _) => AttachShell();
        DetachedFromVisualTree += (_, _) => DetachShell();
    }

    private void AttachShell()
    {
        DetachShell();
        _shell = this.FindAncestorOfType<MainView>();
        if (_shell is null) return;
        DataContext = _shell.DataContext;
        var editingStatus = this.FindAncestorOfType<HardwareView>() is not null ? "HardwareEditingStatus" :
            this.FindAncestorOfType<AzipodView>() is not null ? "AzipodEditingStatus" : "SpecialistEditingStatus";
        this.FindControl<TextBlock>("EditingStatusText")!.Bind(TextBlock.TextProperty, new Binding(editingStatus));
        _shell.DataContextChanged += ShellDataContextChanged;
    }

    private void ShellDataContextChanged(object? sender, System.EventArgs e)
    {
        DataContext = _shell?.DataContext;
    }

    private void DetachShell()
    {
        if (_shell is not null) _shell.DataContextChanged -= ShellDataContextChanged;
        _shell = null;
    }
}
