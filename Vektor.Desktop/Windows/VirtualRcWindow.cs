using Avalonia.Controls;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Views;

namespace Vektor.Desktop.Windows;

/// <summary>Desktop floating window hosting the shared RC controller.</summary>
public sealed class VirtualRcWindow : Window
{
    public VirtualRcWindow(MainWindowViewModel vehicle)
    {
        Title = UiLanguage.ResourceText("VirtualRcTitle");
        Width = 780;
        Height = vehicle.Settings.VirtualRcJoystickSize == "Precise" ? 750 : 665;
        MinWidth = 550;
        MinHeight = 430;
        CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FloatingWindowLayout.Attach(this, "VirtualRC", new ApplicationSettingsStore());
        if (vehicle.Settings.IsMfd) Classes.Add("mfd");
        var controller = new VirtualRcController(vehicle);
        Content = controller;
        Activated += (_, _) => controller.ActivateController();
        Deactivated += (_, _) => controller.DeactivateController();
        Closing += (_, _) => controller.ShutDown();
        Closed += (_, _) => controller.ShutDown();
    }
}
