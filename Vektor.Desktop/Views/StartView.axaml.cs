using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class StartView : UserControl
{
    private (int Generation, bool Offline) _layoutSession;

    public StartView() => InitializeComponent();

    internal void OpenLayoutSelection()
    {
        if (LayoutChooser.IsVisible) return;
        if (DataContext is not MainWindowViewModel viewModel) return;
        _layoutSession = viewModel.VesselLayoutSession;
        LayoutPanel.IsVisible = true;
        LayoutChooser.IsVisible = true;
        LayoutActions.IsVisible = false;
        LayoutError.IsVisible = false;
        AftBowThruster.IsChecked = viewModel.Settings.AftBowThrusterInstalled;
        var selected = viewModel.Routing.Commissioning.SelectedVessel;
        var family = viewModel.ConfiguredPropulsion;
        FamilyLayouts.IsVisible = false;
        ApplyLayoutButton.IsEnabled = false;
        VspTypeButton.Classes.Remove("primary");
        AziTypeButton.Classes.Remove("primary");
        if (family is PropulsionFamily.Vsp && viewModel.Settings.ShowVspPage ||
            family is PropulsionFamily.Azi && viewModel.CanSelectAzi)
            ShowFamilyLayouts(family.Value, selected);
        else if (viewModel.Settings.ShowVspPage) VspTypeButton.Focus();
        else if (viewModel.CanSelectAzi) AziTypeButton.Focus();
    }

    private void ChangeLayout_Click(object? sender, RoutedEventArgs e) => OpenLayoutSelection();

    private void FromScratch_Click(object? sender, RoutedEventArgs e)
    {
        OpenLayoutSelection();
        if (!LayoutChooser.IsVisible) return;
        LayoutChoice.SelectedItem = null;
        FamilyLayouts.IsVisible = false;
        ApplyLayoutButton.IsEnabled = false;
        VspTypeButton.Classes.Remove("primary");
        AziTypeButton.Classes.Remove("primary");
        (VspTypeButton.IsVisible ? VspTypeButton : AziTypeButton).Focus();
    }

    private async void UseShipPreset_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: string presetId } &&
            this.FindAncestorOfType<MainView>() is { } shell)
            await shell.ReviewShipPresetAsync(presetId);
    }

    private void VspType_Click(object? sender, RoutedEventArgs e) => ShowFamilyLayouts(PropulsionFamily.Vsp);
    private void AziType_Click(object? sender, RoutedEventArgs e) => ShowFamilyLayouts(PropulsionFamily.Azi);

    private void ShowFamilyLayouts(PropulsionFamily family, CommissioningVesselChoice? selected = null)
    {
        if (DataContext is not MainWindowViewModel model) return;
        if (FamilyLayouts.IsVisible && LayoutChoice.SelectedItem is CommissioningVesselChoice current &&
            current.Family == family) return;
        var choices = model.Routing.Commissioning.VesselChoices.Where(choice => choice.Family == family).ToArray();
        LayoutChoice.ItemsSource = choices;
        LayoutChoice.SelectedItem = choices.FirstOrDefault(choice => choice.Id == selected?.Id)
            ?? (choices.Length == 1 ? choices[0] : null);
        VspTypeButton.Classes.Set("primary", family == PropulsionFamily.Vsp);
        AziTypeButton.Classes.Set("primary", family == PropulsionFamily.Azi);
        FamilyLayouts.IsVisible = true;
        ApplyLayoutButton.IsEnabled = LayoutChoice.SelectedItem is not null;
        LayoutChoice.Focus();
    }

    private void LayoutChoice_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;
        var choice = LayoutChoice.SelectedItem as CommissioningVesselChoice;
        LayoutPreview.VesselModel = choice?.Id switch
        {
            "aft" => viewModel.CommissioningAftPreview,
            "vwt" => viewModel.CommissioningVwtPreview,
            "ferry" => viewModel.CommissioningFerryPreview,
            _ => null
        };
        LayoutPreview.IsVisible = LayoutPreview.VesselModel is not null;
        AziLayoutPreview.IsVisible = choice?.Family == PropulsionFamily.Azi;
        AftBowThruster.IsVisible = choice?.Id == "aft";
        ApplyLayoutButton.IsEnabled = choice is not null;
        LayoutError.IsVisible = false;
    }

    private async void ApplyLayout_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel ||
            LayoutChoice.SelectedItem is not CommissioningVesselChoice choice ||
            (choice.Family == PropulsionFamily.Vsp ? !viewModel.Settings.ShowVspPage : !viewModel.CanSelectAzi)) return;

        LayoutChooser.IsEnabled = false;
        LayoutError.IsVisible = false;
        try
        {
            await viewModel.ApplyVesselSelectionAsync(choice, _layoutSession);
            if (choice.Id == "aft") viewModel.Settings.AftBowThrusterInstalled = AftBowThruster.IsChecked == true;
            CloseLayoutSelection();
            ContinueCommissioning();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            InvalidOperationException or TimeoutException or OperationCanceledException)
        {
            LayoutError.Text = error is OperationCanceledException
                ? UiLanguage.ResourceText("VesselLayoutVehicleUnavailable")
                : error.Message;
            LayoutError.IsVisible = true;
        }
        finally
        {
            LayoutChooser.IsEnabled = true;
        }
    }

    private void CancelLayout_Click(object? sender, RoutedEventArgs e) => CloseLayoutSelection();

    private void CloseLayoutSelection()
    {
        LayoutChooser.IsVisible = false;
        LayoutPanel.IsVisible = false;
        LayoutActions.IsVisible = true;
        FromScratchTile.Focus();
    }

    private void ShowCommissioning_Click(object? sender, RoutedEventArgs e)
        => ContinueCommissioning();

    internal void ContinueCommissioning()
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.Settings.ShowCommissioningTool = true;
            CommissioningDetails.IsExpanded = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => CommissioningDetails.BringIntoView(),
                Avalonia.Threading.DispatcherPriority.Loaded);
        }
    }

    private void LoadCommissioningPreset_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.Routing.LoadCommissioningPresetIntoRouter(replaceExisting: true);
    }

    private async void ApplyCommissioningRoutes_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && viewModel.Routing.CanApply)
            await viewModel.Routing.ApplyChangesAsync();
    }

    private void FinishCommissioning_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;
        viewModel.Settings.ShowCommissioningTool = false;
    }
}
