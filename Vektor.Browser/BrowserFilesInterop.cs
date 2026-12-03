using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using Vektor.Desktop.Services;

namespace Vektor.Browser;

[SupportedOSPlatform("browser")]
internal static partial class BrowserFilesInterop
{
    [JSImport("pickTextFile", "VektorFiles")]
    private static partial Task<string?> PickTextFileAsync(string accept);

    [JSImport("downloadText", "VektorFiles")]
    private static partial void DownloadText(string filename, string content, string mime);

    public static async Task<BrowserFileBridge.SelectedTextFile?> PickAsync(string accept)
    {
        var result = await PickTextFileAsync(accept);
        if (result is null) return null;
        return JsonSerializer.Deserialize<BrowserFileBridge.SelectedTextFile>(result,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    public static Task SaveAsync(string filename, string content, string mime)
    {
        DownloadText(filename, content, mime);
        return Task.CompletedTask;
    }
}
