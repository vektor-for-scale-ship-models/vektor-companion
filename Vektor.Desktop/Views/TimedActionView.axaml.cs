using Avalonia.Controls;
using Avalonia.Interactivity;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public partial class TimedActionView : UserControl
{
    public TimedActionView() => InitializeComponent();
    internal void Open() => TimedActionExpander.IsExpanded = true;
    internal event Action? FunctionsRequested;
    internal event Action? RouterRequested;
    private async void ReadClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TimedActionViewModel model) await model.ReadAsync();
    }
    private async void SaveClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TimedActionViewModel model) await model.SaveAsync();
    }
    private void FunctionsClicked(object? sender, RoutedEventArgs e) => FunctionsRequested?.Invoke();
    private void RouterClicked(object? sender, RoutedEventArgs e) => RouterRequested?.Invoke();
}
