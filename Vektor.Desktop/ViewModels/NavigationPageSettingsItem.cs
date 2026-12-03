using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

public sealed class NavigationPageSettingsItem
{
    public NavigationPageSettingsItem(string key, string labelKey)
    {
        Key = key;
        LabelKey = labelKey;
    }

    public string Key { get; }
    public string LabelKey { get; }
    public string Label => UiLanguage.ResourceText(LabelKey);
}
