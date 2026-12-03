using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed record ParameterColumnDefinition(
    string Key,
    string LabelResourceKey,
    double DefaultWidth,
    bool CanHide = true);

public static class ParameterTableLayoutDefaults
{
    public const string GridKey = "Parameters.Main";

    public static IReadOnlyList<ParameterColumnDefinition> Columns { get; } =
    [
        new("Favorite", "ParameterColumnFavorite", 35),
        new("Name", "Ui126", 220, false),
        new("Value", "Ui226", 135, false),
        new("Type", "Ui212", 95),
        new("Default", "Ui044", 105),
        new("Units", "Ui214", 80),
        new("Limits", "ParameterColumnLimits", 185),
        new("Meaning", "ParameterColumnMeaning", 145),
        new("Level", "ParameterColumnLevel", 85),
        new("MetadataState", "ParameterColumnFirmware", 80),
        new("Status", "ParameterColumnStatus", 105),
        new("Description", "Ui047", 320)
    ];

    public static ParameterColumnDefinition Definition(string key) =>
        Columns.First(column => string.Equals(column.Key, key, StringComparison.Ordinal));
}

public sealed class ParameterColumnSettingsItem : ViewModelBase
{
    private bool _isVisible;

    public ParameterColumnSettingsItem(ParameterColumnDefinition definition, bool isVisible)
    {
        Definition = definition;
        _isVisible = !definition.CanHide || isVisible;
    }

    public ParameterColumnDefinition Definition { get; }
    public string Key => Definition.Key;
    public string Label => UiLanguage.ResourceText(Definition.LabelResourceKey);
    public bool CanHide => Definition.CanHide;

    public bool IsVisible
    {
        get => !CanHide || _isVisible;
        set
        {
            var normalized = !CanHide || value;
            SetField(ref _isVisible, normalized);
        }
    }
}
