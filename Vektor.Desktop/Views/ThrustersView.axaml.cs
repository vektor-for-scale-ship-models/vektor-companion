using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class ThrustersView : UserControl
{
    private readonly ApplicationSettingsStore _settingsStore = new();
    private readonly TabControl _tabs;
    private readonly ComboBox _mobileCategory;
    private bool _changingSection;
    private bool _touch = UiPlatform.IsTouchFirst;

    public ThrustersView()
    {
        AvaloniaXamlLoader.Load(this);
        _tabs = this.FindControl<TabControl>("ThrustersTabs")!;
        _mobileCategory = this.FindControl<ComboBox>("ThrustersMobileCategory")!;

        var index = _settingsStore.LoadThrustersSectionIndex();
        _tabs.SelectedIndex = index;
        _mobileCategory.SelectedIndex = index;
        _tabs.SelectionChanged += TabsOnSelectionChanged;
        _mobileCategory.SelectionChanged += MobileCategoryOnSelectionChanged;
        SizeChanged += (_, _) => UpdateResponsiveLayout();
    }


    public void UpdateTouchLayout(bool touch)
    {
        _touch = touch;
        UpdateResponsiveLayout();
    }

    public void OpenSection(int index) => SelectSection(index);

    private void TabsOnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.Source != _tabs || _changingSection) return;
        EnsureVisibleSection();
        var index = Math.Clamp(_tabs.SelectedIndex, 0, 2);
        _changingSection = true;
        try
        {
            if (_mobileCategory.SelectedIndex != index) _mobileCategory.SelectedIndex = index;
            _settingsStore.SaveThrustersSectionIndex(index);
        }
        finally { _changingSection = false; }
    }

    private void MobileCategoryOnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_changingSection || _mobileCategory.SelectedIndex < 0) return;
        SelectSection(_mobileCategory.SelectedIndex);
    }

    private void SelectSection(int index)
    {
        index = Math.Clamp(index, 0, 2);
        _changingSection = true;
        try
        {
            _tabs.SelectedIndex = index;
            EnsureVisibleSection();
            index = Math.Clamp(_tabs.SelectedIndex, 0, 2);
            _mobileCategory.SelectedIndex = index;
            _settingsStore.SaveThrustersSectionIndex(index);
        }
        finally { _changingSection = false; }
    }

    private void EnsureVisibleSection()
    {
        if (_tabs.SelectedItem is TabItem { IsVisible: true }) return;
        _tabs.SelectedIndex = 0;
    }

    private void UpdateResponsiveLayout()
    {
        if (Bounds.Width <= 0) return;
        var narrow = Bounds.Width < 700;
        var touchNarrow = _touch && narrow;
        _mobileCategory.IsVisible = touchNarrow;
        _tabs.Classes.Set("touch-mobile-tabs", touchNarrow);
        PositionPair(this.FindControl<Grid>("ThrustersOverviewGrid")!, this.FindControl<Border>("BowOverviewCard")!, this.FindControl<Border>("SternOverviewCard")!, narrow);
    }

    private static void PositionPair(Grid grid, Border first, Border second, bool stacked)
    {
        if (grid.ColumnDefinitions.Count >= 3)
            grid.ColumnDefinitions[1].Width = new GridLength(stacked ? 0 : 14);
        Grid.SetColumn(first, 0);
        Grid.SetRow(first, 0);
        Grid.SetColumnSpan(first, stacked ? 3 : 1);
        Grid.SetColumn(second, stacked ? 0 : 2);
        Grid.SetRow(second, stacked ? 1 : 0);
        Grid.SetColumnSpan(second, stacked ? 3 : 1);
        second.Margin = stacked ? new Thickness(0, 12, 0, 0) : new Thickness(0);
    }
}
