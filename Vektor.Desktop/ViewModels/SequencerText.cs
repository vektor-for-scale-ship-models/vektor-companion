using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

internal static class SequencerText
{
    public static string Get(string key) => UiLanguage.ResourceText("Seq" + key);
}
