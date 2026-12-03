using BruTile;
using BruTile.Predefined;
using BruTile.Web;
using SkiaSharp;

namespace Vektor.Desktop.Services;

public sealed class CachedTileSource : HttpTileSource
{
    private readonly MapTileService _tiles;
    private readonly TileProviderConfiguration _provider;
    private readonly Func<bool> _cacheEnabled;
    private readonly bool _dark;

    public CachedTileSource(MapTileService tiles, TileProviderConfiguration provider, Func<bool> cacheEnabled, bool dark = true)
        : base(new GlobalSphericalMercator(), provider.IsImported
                ? "https://invalid.local/{z}/{x}/{y}.png" : provider.UrlTemplate, name: provider.Id,
            attribution: new Attribution(provider.Attribution))
    {
        _dark = dark;
        _tiles = tiles;
        _provider = provider;
        _cacheEnabled = cacheEnabled;
    }

    public override async Task<byte[]?> GetTileAsync(HttpClient httpClient, TileInfo tileInfo,
        CancellationToken? cancellationToken = null)
    {
        var bytes = _provider.IsImported
            ? _tiles.GetLocalTile(_provider.Id, tileInfo.Index.Level,
                tileInfo.Index.Col, tileInfo.Index.Row)
            : await _tiles.GetTileAsync(_provider, tileInfo.Index.Level, tileInfo.Index.Col,
                tileInfo.Index.Row, _cacheEnabled(), cancellationToken ?? CancellationToken.None);
        if (bytes is null || !_dark) return bytes;

        // Transform only the displayed tile; keep original imagery in the offline cache.
        // Inverted luminance makes land dark and preserves road and label contrast.
        using var image = SKImage.FromEncodedData(bytes);
        if (image is null) return null;
        using var surface = SKSurface.Create(new SKImageInfo(image.Width, image.Height));
        using var filter = SKColorFilter.CreateColorMatrix(new float[]
        {
            -.15945f, -.5364f, -.05415f, 0, .81f,
            -.15945f, -.5364f, -.05415f, 0, .84f,
            -.15945f, -.5364f, -.05415f, 0, .87f,
            0, 0, 0, 1, 0
        });
        using var paint = new SKPaint { ColorFilter = filter };
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.DrawImage(image, 0, 0, paint);
        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }
}
