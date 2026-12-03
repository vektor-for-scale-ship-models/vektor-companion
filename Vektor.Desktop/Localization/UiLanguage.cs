using System.Reflection;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Vektor.Desktop.Localization;

/// <summary>Loads the two embedded UI catalogs and updates Avalonia dynamic resources.</summary>
public static class UiLanguage
{
    private static readonly IReadOnlyDictionary<string, string> English = Load("en");
    private static readonly IReadOnlyDictionary<string, string> German = Load("de");
    // Multiple resource keys intentionally share the same English display text
    // (for example page titles and settings labels). Building a reverse lookup
    // with ToDictionary throws on those duplicate values during application startup.
    // Keep the first key for literal Text(...) lookups instead; context-specific XAML
    // continues to address its resource key directly.
    private static readonly IReadOnlyDictionary<string, string> KeysByEnglish = BuildEnglishLookup();

    public static string Current { get; private set; } = "en";
    public static event EventHandler? Changed;
    private static ResourceDictionary? _resources;

    public static string Text(string english)
    {
        if (Current != "de" || !KeysByEnglish.TryGetValue(english, out var key)) return english;
        return German.GetValueOrDefault(key, english);
    }

    /// <summary>Resolve a localized resource key for controls created entirely in C#.</summary>
    public static string ResourceText(string key) =>
        (Current == "de" ? German : English).GetValueOrDefault(key, key);

    public static string ResourceText(string key, string language) =>
        (language == "de" ? German : English).GetValueOrDefault(key, key);

    public static void Apply(string language)
    {
        Dispatcher.UIThread.VerifyAccess();
        var normalized = language == "de" ? "de" : "en";
        if (Current == normalized && _resources is not null &&
            Application.Current?.Resources.MergedDictionaries.Contains(_resources) == true) return;
        Current = normalized;
        if (Application.Current is { } app)
        {
            // Populate off-tree: every mutation of an owned dictionary invalidates
            // dynamic resources throughout the application. Publish only once.
            var resources = new ResourceDictionary();
            var catalog = Current == "de" ? German : English;
            foreach (var (key, value) in catalog)
                resources[key] = value;
            var index = _resources is null ? -1 : app.Resources.MergedDictionaries.IndexOf(_resources);
            _resources = resources;
            if (index >= 0) app.Resources.MergedDictionaries[index] = resources;
            else app.Resources.MergedDictionaries.Add(resources);
        }
        Changed?.Invoke(null, EventArgs.Empty);
    }


    private static IReadOnlyDictionary<string, string> BuildEnglishLookup()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in English)
            result.TryAdd(pair.Value, pair.Key);
        return result;
    }

    private static IReadOnlyDictionary<string, string> Load(string language)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream($"Vektor.Desktop.Localization.{language}.json")
            ?? throw new InvalidOperationException($"Missing {language} UI catalog.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException($"Invalid {language} UI catalog.");
    }
}
