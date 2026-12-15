using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class FunctionsView : UserControl
{
    internal event Action<int>? SequenceRequested;
    private void Sequence_Click(object? sender, RoutedEventArgs e) => SequenceRequested?.Invoke((DataContext as FunctionsViewModel)?.Selected.Configuration.Type ?? 8);
    private const double DividerWidth = 7;
    private readonly ApplicationSettingsStore _store = new();
    private double _listRatio;
    private bool _dragging;

    public FunctionsView()
    {
        AvaloniaXamlLoader.Load(this);
        _listRatio = _store.LoadFunctionsListRatio();
        Loaded += (_, _) => UpdateLayoutForWidth();
        SizeChanged += (_, _) =>
        {
            if (!_dragging) UpdateLayoutForWidth();
        };

        var divider = this.FindControl<GridSplitter>("FunctionsDivider");
        if (divider is not null)
        {
            divider.AddHandler(PointerPressedEvent, (_, _) => _dragging = true,
                RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
            divider.AddHandler(PointerReleasedEvent, Divider_PointerReleased,
                RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        }
    }

    private void UseSuggestedSequence_Click(object? sender, RoutedEventArgs e) => (DataContext as FunctionsViewModel)?.UseSuggestedSequence();

    private void Assign_Click(object? sender, RoutedEventArgs e)
    {
        (DataContext as FunctionsViewModel)?.RequestAssignInput();
    }

    private void Divider_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        CapturePanelRatio();
        try
        {
            if (!_store.IsLayoutResetPending())
                _store.SaveFunctionsListRatio(_listRatio);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Resizing the UI must remain usable even if application settings cannot be persisted.
        }
    }

    private void CapturePanelRatio()
    {
        if (Bounds.Width < 720) return;
        var list = this.FindControl<Border>("FunctionListCard");
        var editor = this.FindControl<Border>("FunctionEditorCard");
        if (list is null || editor is null) return;
        var usable = list.Bounds.Width + editor.Bounds.Width;
        if (usable <= 0) return;
        _listRatio = Math.Clamp(list.Bounds.Width / usable, 0.18, 0.55);
    }

    private void UpdateLayoutForWidth()
    {
        var grid = this.FindControl<Grid>("FunctionsMainGrid");
        var list = this.FindControl<Border>("FunctionListCard");
        var editor = this.FindControl<Border>("FunctionEditorCard");
        var divider = this.FindControl<GridSplitter>("FunctionsDivider");
        if (grid is null || list is null || editor is null || divider is null) return;

        var narrow = Bounds.Width < 720;
        if (narrow)
        {
            grid.ColumnDefinitions = new ColumnDefinitions("*");
            grid.RowDefinitions = new RowDefinitions("Auto,Auto");
            Grid.SetColumn(list, 0);
            Grid.SetRow(list, 0);
            Grid.SetColumn(editor, 0);
            Grid.SetRow(editor, 1);
            Grid.SetColumn(divider, 0);
            Grid.SetRow(divider, 0);
            divider.IsVisible = false;
        }
        else
        {
            var listShare = Math.Clamp(_listRatio, 0.18, 0.55);
            grid.ColumnDefinitions = new ColumnDefinitions
            {
                new ColumnDefinition { Width = new GridLength(listShare, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(DividerWidth) },
                new ColumnDefinition { Width = new GridLength(1 - listShare, GridUnitType.Star) }
            };
            grid.RowDefinitions = new RowDefinitions("Auto");
            Grid.SetColumn(list, 0);
            Grid.SetRow(list, 0);
            Grid.SetColumn(divider, 1);
            Grid.SetRow(divider, 0);
            Grid.SetColumn(editor, 2);
            Grid.SetRow(editor, 0);
            divider.IsVisible = true;
        }

        var fields = this.FindControl<Grid>("FunctionFieldsGrid");
        if (fields is null) return;
        var stackedFields = Bounds.Width < 930 && !narrow;
        var singleColumn = narrow || stackedFields;
        fields.ColumnDefinitions = new ColumnDefinitions(singleColumn ? "*" : "*,*");
        fields.RowDefinitions = new RowDefinitions(singleColumn ? "Auto,Auto,Auto,Auto" : "Auto,Auto");
        var names = new[] { "FunctionActionField", "FunctionNameField", "FunctionModeField", "FunctionInputField" };
        for (var i = 0; i < names.Length; i++)
        {
            var item = this.FindControl<StackPanel>(names[i]);
            if (item is null) continue;
            Grid.SetColumn(item, singleColumn ? 0 : i % 2);
            Grid.SetRow(item, singleColumn ? i : i / 2);
        }
    }
}
