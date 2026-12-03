using Avalonia.Controls;
using Avalonia.Interactivity;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class AzipodView : UserControl
{
    internal void OpenPod(int pod) => AzipodSections.SelectedIndex = pod;
    internal int SelectedPod => AzipodSections.SelectedIndex is 1 or 2 ? AzipodSections.SelectedIndex : 0;
    internal event Action? PodChanged;

    private void StopMotor_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AzipodTestViewModel pod }) pod.Motor = 0;
    }

    private async void SaveDraft_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AzipodTestViewModel pod }) await pod.ApplyDraftAsync();
    }

    private void DiscardDraft_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AzipodTestViewModel pod }) pod.LoadDraft();
    }

    public AzipodView()
    {
        InitializeComponent();
        Azi1Demo.DataContext = new AzipodDemoUnitViewModel("AZI1", 35, 55);
        Azi2Demo.DataContext = new AzipodDemoUnitViewModel("AZI2", 325, 40);
        AzipodSections.SelectionChanged += (_, e) =>
        {
            if (e.Source == AzipodSections) PodChanged?.Invoke();
        };
        SizeChanged += (_, _) =>
        {
            var narrow = Bounds.Width < 620;
            DemoGrid.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : GridLength.Star;
            Grid.SetColumn(Azi2Demo, narrow ? 0 : 1);
            Grid.SetRow(Azi2Demo, narrow ? 1 : 0);
            OverviewStatusGrid.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : GridLength.Star;
            Grid.SetColumn(OverviewStarboardStatus, narrow ? 0 : 1);
            Grid.SetRow(OverviewStarboardStatus, narrow ? 1 : 0);
        };
    }
}
