using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Views;

public sealed class ExitConfirmationDialog : Window
{
    public ExitConfirmationDialog(string message)
    {
        Title = UiLanguage.ResourceText("ExitVektorTitle");
        Width = 470;
        MinWidth = 400;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            Close(false);
            e.Handled = true;
        };

        var cancel = new Button
        {
            Content = UiLanguage.ResourceText("ExitVektorCancel"),
            MinWidth = 90,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        cancel.Click += (_, _) => Close(false);

        var close = new Button
        {
            Content = UiLanguage.ResourceText("ExitVektorConfirm"),
            MinWidth = 120,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        close.Classes.Add("primary");
        close.Click += (_, _) => Close(true);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children = { cancel, close }
        };

        Content = new Border
        {
            Padding = new Thickness(18),
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    new TextBlock
                    {
                        Text = message,
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 14
                    },
                    buttons
                }
            }
        };
    }
}
