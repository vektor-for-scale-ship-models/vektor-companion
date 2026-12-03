using Microsoft.Data.Sqlite;

namespace Vektor.Desktop.Services;

public sealed record GeoBounds(double MinLat, double MinLon, double MaxLat, double MaxLon)
{
    public double ApproximateSquareKm => Math.Max(0, (MaxLat - MinLat) * 111.32 *
        (MaxLon - MinLon) * 111.32 * Math.Cos((MinLat + MaxLat) / 2 * Math.PI / 180));
}

public sealed record SavedMapArea(string Id, string Name, string Provider, GeoBounds Bounds,
    int MinZoom, int MaxZoom, long TileCount, bool Complete, DateTimeOffset Created);

public sealed record AreaEstimate(GeoBounds Bounds, int MinZoom, int MaxZoom, long Tiles,
    long Reusable, long Remaining, long EstimatedBytes);

public sealed class SavedMapAreaService(MapTileService tiles, Func<int>? tileDownloadDelayMs = null)
{
    private const int MaxAreaTiles = 50_000;
    private SqliteConnection Open()
    {
        var db = new SqliteConnection($"Data Source={tiles.DatabasePath};Pooling=True;Default Timeout=30");
        db.Open();
        return db;
    }

    public AreaEstimate Estimate(TileProviderConfiguration provider, GeoBounds bounds, int minZoom, int maxZoom)
    {
        long count = 0, reusable = 0;
        foreach (var (z, x, y) in Enumerate(bounds, minZoom, maxZoom))
        {
            if (++count > MaxAreaTiles) throw new InvalidOperationException("Area is too large; reduce its size or detail.");
            if (tiles.HasReusableTile(provider.Id, z, x, y)) reusable++;
        }
        return new AreaEstimate(bounds, minZoom, maxZoom, count, reusable, count - reusable,
            (count - reusable) * 25_000);
    }

    public async Task<SavedMapArea> SaveAsync(string name, TileProviderConfiguration provider,
        AreaEstimate estimate, IProgress<(long Done, long Total)>? progress, CancellationToken cancellationToken)
    {
        if (!provider.AllowsOfflineDownloads) throw new InvalidOperationException(
            "This provider does not permit offline area downloads.");
        var id = Guid.NewGuid().ToString("N");
        var area = new SavedMapArea(id, name, provider.Id, estimate.Bounds,
            estimate.MinZoom, estimate.MaxZoom, estimate.Tiles, false, DateTimeOffset.UtcNow);
        Insert(area);
        await DownloadAsync(area, provider, progress, cancellationToken);
        return area with { Complete = true };
    }

    public async Task ResumeAsync(SavedMapArea area, TileProviderConfiguration provider,
        IProgress<(long Done, long Total)>? progress, CancellationToken cancellationToken)
    {
        if (area.Complete || area.Provider != provider.Id || !provider.AllowsOfflineDownloads)
            throw new InvalidOperationException("This area cannot be resumed with the current provider.");
        await DownloadAsync(area, provider, progress, cancellationToken);
    }

    private async Task DownloadAsync(SavedMapArea area, TileProviderConfiguration provider,
        IProgress<(long Done, long Total)>? progress, CancellationToken cancellationToken)
    {
        long done = 0;
        var fetchedAny = false;
        try
        {
            foreach (var (z, x, y) in Enumerate(area.Bounds, area.MinZoom, area.MaxZoom))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!tiles.HasReusableTile(provider.Id, z, x, y))
                {
                    if (fetchedAny)
                    {
                        var delay = Math.Clamp(tileDownloadDelayMs?.Invoke() ?? 0, 0, 10_000);
                        if (delay > 0) await Task.Delay(delay, cancellationToken);
                    }
                    var image = await tiles.GetTileAsync(provider, z, x, y, true, cancellationToken);
                    if (image is null || !tiles.HasReusableTile(provider.Id, z, x, y))
                        throw new IOException($"Could not save tile {z}/{x}/{y}; the provider may forbid storage.");
                    fetchedAny = true;
                }
                tiles.MarkSaved(provider.Id, z, x, y);
                LinkTile(area.Id, provider.Id, z, x, y);
                progress?.Report((++done, area.TileCount));
            }
            UpdateComplete(area.Id, true);
        }
        catch
        {
            // The area stays incomplete. Successfully fetched tiles remain available for reuse.
            throw;
        }
    }

    public IReadOnlyList<SavedMapArea> List()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT id,name,provider,min_lat,min_lon,max_lat,max_lon,min_z,max_z,tile_count,complete,created FROM areas ORDER BY created DESC";
        using var reader = command.ExecuteReader();
        var result = new List<SavedMapArea>();
        while (reader.Read()) result.Add(new SavedMapArea(reader.GetString(0), reader.GetString(1),
            reader.GetString(2), new GeoBounds(reader.GetDouble(3), reader.GetDouble(4), reader.GetDouble(5),
                reader.GetDouble(6)), reader.GetInt32(7), reader.GetInt32(8), reader.GetInt64(9),
            reader.GetInt64(10) != 0, DateTimeOffset.Parse(reader.GetString(11))));
        return result;
    }

    public long SizeBytes(string id)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            SELECT COALESCE(SUM(length(t.image)),0) FROM area_tiles a
            JOIN tiles t ON t.provider=a.provider AND t.z=a.z AND t.x=a.x AND t.y=a.y
            WHERE a.area_id=$id
            """;
        command.Parameters.AddWithValue("$id", id);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private void Insert(SavedMapArea area)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO areas(id,name,provider,min_lat,min_lon,max_lat,max_lon,min_z,max_z,tile_count,complete,created)
            VALUES($id,$name,$provider,$minlat,$minlon,$maxlat,$maxlon,$minz,$maxz,$count,0,$created)
            """;
        command.Parameters.AddWithValue("$id", area.Id);
        command.Parameters.AddWithValue("$name", area.Name);
        command.Parameters.AddWithValue("$provider", area.Provider);
        command.Parameters.AddWithValue("$minlat", area.Bounds.MinLat);
        command.Parameters.AddWithValue("$minlon", area.Bounds.MinLon);
        command.Parameters.AddWithValue("$maxlat", area.Bounds.MaxLat);
        command.Parameters.AddWithValue("$maxlon", area.Bounds.MaxLon);
        command.Parameters.AddWithValue("$minz", area.MinZoom);
        command.Parameters.AddWithValue("$maxz", area.MaxZoom);
        command.Parameters.AddWithValue("$count", area.TileCount);
        command.Parameters.AddWithValue("$created", area.Created.ToString("O"));
        command.ExecuteNonQuery();
    }

    private void UpdateComplete(string id, bool complete)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE areas SET complete=$complete WHERE id=$id";
        command.Parameters.AddWithValue("$complete", complete ? 1 : 0);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private void LinkTile(string id, string provider, int z, int x, int y)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO area_tiles(area_id,provider,z,x,y) VALUES($id,$p,$z,$x,$y)";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$p", provider);
        command.Parameters.AddWithValue("$z", z);
        command.Parameters.AddWithValue("$x", x);
        command.Parameters.AddWithValue("$y", y);
        command.ExecuteNonQuery();
    }

    public void Rename(string id, string name)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE areas SET name=$name WHERE id=$id";
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void Delete(string id)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM areas WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
        command.CommandText = "DELETE FROM area_tiles WHERE area_id=$id";
        command.ExecuteNonQuery();
        command.CommandText = """
            UPDATE tiles SET saved=0 WHERE saved=1 AND NOT EXISTS
            (SELECT 1 FROM area_tiles a WHERE a.provider=tiles.provider AND a.z=tiles.z AND a.x=tiles.x AND a.y=tiles.y)
            AND provider NOT LIKE 'import-%'
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public static IEnumerable<(int Z, int X, int Y)> Enumerate(GeoBounds bounds, int minZoom, int maxZoom)
    {
        for (var z = Math.Clamp(minZoom, 0, 19); z <= Math.Clamp(maxZoom, 0, 19); z++)
        {
            var n = 1 << z;
            var minX = Math.Clamp((int)Math.Floor((bounds.MinLon + 180) / 360 * n), 0, n - 1);
            var maxX = Math.Clamp((int)Math.Floor((bounds.MaxLon + 180) / 360 * n), 0, n - 1);
            var minY = LatitudeToY(bounds.MaxLat, n);
            var maxY = LatitudeToY(bounds.MinLat, n);
            for (var x = minX; x <= maxX; x++)
            for (var y = minY; y <= maxY; y++) yield return (z, x, y);
        }
    }

    private static int LatitudeToY(double latitude, int n)
    {
        var radians = Math.Clamp(latitude, -85.05112878, 85.05112878) * Math.PI / 180;
        return Math.Clamp((int)Math.Floor((1 - Math.Asinh(Math.Tan(radians)) / Math.PI) / 2 * n), 0, n - 1);
    }
}
