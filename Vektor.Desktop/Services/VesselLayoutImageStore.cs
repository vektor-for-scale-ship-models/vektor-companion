using Avalonia.Media.Imaging;

namespace Vektor.Desktop.Services;

/// <summary>Native desktop/Android-only managed image assets. Never accesses arbitrary persisted paths.</summary>
public static class VesselLayoutImageStore
{
    private static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "Vektor2", "VesselImages");

    public static bool ValidAssetName(string? name) => name is { Length: > 0 and < 90 } &&
        (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
         name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    public static Bitmap? Load(string? name)
    {
        if (OperatingSystem.IsBrowser() || !ValidAssetName(name)) return null;
        try
        {
            var path = Path.Combine(DirectoryPath, name!);
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            return Bitmap.DecodeToWidth(stream, 2048);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    public static async Task<string> ImportAsync(Stream source, string originalName)
    {
        if (OperatingSystem.IsBrowser()) throw new NotSupportedException("Custom vessel images are native-only.");
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        if (extension == ".jpeg") extension = ".jpg";
        if (extension is not (".png" or ".jpg")) throw new InvalidDataException("Select a PNG or JPEG image.");
        Directory.CreateDirectory(DirectoryPath);
        var name = "vessel-" + Guid.NewGuid().ToString("N") + extension;
        var target = Path.Combine(DirectoryPath, name);
        try
        {
            await using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long count = 0;
                int read;
                while ((read = await source.ReadAsync(buffer)) != 0)
                {
                    count += read;
                    if (count > 8 * 1024 * 1024) throw new InvalidDataException("Image exceeds 8 MB.");
                    await output.WriteAsync(buffer.AsMemory(0, read));
                }
                if (count == 0) throw new InvalidDataException("Image file is empty.");
            }
            // Verify file is a readable image before accepting it.
            using var bitmap = Load(name) ?? throw new InvalidDataException("Unable to decode the selected image.");
            return name;
        }
        catch
        {
            Delete(name);
            throw;
        }
    }

    public static string? ExportBase64(string? name)
    {
        if (OperatingSystem.IsBrowser() || !ValidAssetName(name)) return null;
        try
        {
            var path = Path.Combine(DirectoryPath, name!);
            if (!File.Exists(path) || new FileInfo(path).Length > 8 * 1024 * 1024) return null;
            return Convert.ToBase64String(File.ReadAllBytes(path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    public static string RestoreBase64(string oldName, string encoded)
    {
        if (!ValidAssetName(oldName) || encoded.Length > 12 * 1024 * 1024)
            throw new InvalidDataException("Invalid vessel image in settings backup.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(encoded); }
        catch (FormatException error) { throw new InvalidDataException("Invalid image encoding.", error); }
        if (bytes.Length is 0 or > 8 * 1024 * 1024)
            throw new InvalidDataException("Invalid vessel image size.");
        Directory.CreateDirectory(DirectoryPath);
        var name = "vessel-" + Guid.NewGuid().ToString("N") + Path.GetExtension(oldName).ToLowerInvariant();
        var path = Path.Combine(DirectoryPath, name);
        try
        {
            File.WriteAllBytes(path, bytes);
            using var verified = Load(name) ?? throw new InvalidDataException("Invalid image in backup.");
            return name;
        }
        catch
        {
            Delete(name);
            throw;
        }
    }

    public static void Delete(string? name)
    {
        if (!ValidAssetName(name) || OperatingSystem.IsBrowser()) return;
        try { File.Delete(Path.Combine(DirectoryPath, name!)); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
