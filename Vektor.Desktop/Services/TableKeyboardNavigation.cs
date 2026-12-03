using Avalonia.Controls;
using Avalonia.Input;

namespace Vektor.Desktop.Services;

/// <summary>Consistent operator keyboard shortcuts on existing data tables.
/// Normal arrow navigation, Enter, F2, Escape, and inline editors remain native.</summary>
public static class TableKeyboardNavigation
{
    public static void Attach(DataGrid table, TextBox? search = null)
    {
        table.KeyDown += (_, e) =>
        {
            if ((e.KeyModifiers & KeyModifiers.Control) == 0) return;
            if (e.Key == Key.F && search is not null)
            {
                search.Focus();
                search.SelectAll();
                e.Handled = true;
                return;
            }
            if (e.Source is TextBox or ComboBox or NumericUpDown) return;
            var index = e.Key switch
            {
                Key.Home => 0,
                Key.End => table.ItemsSource?.Cast<object>().Count() - 1 ?? -1,
                _ => -1
            };
            if (index < 0) return;
            table.SelectedIndex = index;
            table.Focus();
            e.Handled = true;
        };
    }
}
