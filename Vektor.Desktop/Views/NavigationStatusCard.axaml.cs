using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class NavigationStatusCard : UserControl
{
    private MainWindowViewModel? _visibleModel;

    public NavigationStatusCard()
    {
        AvaloniaXamlLoader.Load(this);
        DataContextChanged += (_, _) => UpdateVisibility();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateVisibility();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        SetVisibleModel(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateVisibility() => SetVisibleModel(this.IsAttachedToVisualTree() && IsEffectivelyVisible
        ? DataContext as MainWindowViewModel : null);

    private void SetVisibleModel(MainWindowViewModel? model)
    {
        if (ReferenceEquals(model, _visibleModel)) return;
        _visibleModel?.SetNavigationCardVisible(false);
        _visibleModel = model;
        _visibleModel?.SetNavigationCardVisible(true);
    }

    private async void ApplyRate_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel model)
            await model.ApplyNavigationRateAsync();
    }
}
