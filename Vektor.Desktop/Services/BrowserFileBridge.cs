namespace Vektor.Desktop.Services;

/// <summary>Optional host-provided browser file picker and download hooks.
/// The desktop/Android storage-provider workflow remains unchanged.</summary>
public static class BrowserFileBridge
{
    public sealed class SelectedTextFile
    {
        public string Name { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public static Func<string, Task<SelectedTextFile?>>? PickTextAsync { get; set; }
    public static Func<string, string, string, Task>? SaveTextAsync { get; set; }
}
