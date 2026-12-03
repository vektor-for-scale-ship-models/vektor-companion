using Microsoft.Data.Sqlite;

namespace Vektor.Desktop.Services;

public sealed record ImportedMap(string Id, string Name, string Attribution, GeoBounds Bounds,
    int MinZoom, int MaxZoom, long TileCount);

public sealed class ImportedMapService
{
    private readonly MapTileService _tiles;
    public ImportedMapService(MapTileService tiles)
    {
        _tiles = tiles;
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS imported_maps (
              id TEXT PRIMARY KEY, name TEXT NOT NULL, attribution TEXT NOT NULL,
              min_lat REAL NOT NULL, min_lon REAL NOT NULL, max_lat REAL NOT NULL, max_lon REAL NOT NULL,
              min_z INTEGER NOT NULL, max_z INTEGER NOT NULL, tile_count INTEGER NOT NULL);
            """;
        command.ExecuteNonQuery();
    }
    private SqliteConnection Open()
    {
        var db = new SqliteConnection($"Data Source={_tiles.DatabasePath};Pooling=True;Default Timeout=30");
        db.Open();
        return db;
    }

    public IReadOnlyList<ImportedMap> List()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT id,name,attribution,min_lat,min_lon,max_lat,max_lon,min_z,max_z,tile_count FROM imported_maps";
        using var reader = command.ExecuteReader();
        var result = new List<ImportedMap>();
        while (reader.Read()) result.Add(new ImportedMap(reader.GetString(0), reader.GetString(1), reader.GetString(2),
            new GeoBounds(reader.GetDouble(3), reader.GetDouble(4), reader.GetDouble(5), reader.GetDouble(6)),
            reader.GetInt32(7), reader.GetInt32(8), reader.GetInt64(9)));
        return result;
    }

    public ImportedMap Import(string filePath)
    {
        using var source = new SqliteConnection($"Data Source={filePath};Mode=ReadOnly");
        source.Open();
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var command = source.CreateCommand())
        {
            command.CommandText = "SELECT name,value FROM metadata";
            using var reader = command.ExecuteReader();
            while (reader.Read()) metadata[reader.GetString(0)] = reader.GetString(1);
        }
        if (!metadata.TryGetValue("format", out var format) || format is not ("png" or "jpg" or "jpeg"))
            throw new InvalidDataException("Only raster PNG or JPEG MBTiles packages are supported.");
        if (!metadata.TryGetValue("bounds", out var rawBounds))
            throw new InvalidDataException("MBTiles package is missing geographical bounds.");
        var parts = rawBounds.Split(',');
        if (parts.Length != 4 || !double.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out var minLon)
            || !double.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var minLat)
            || !double.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, out var maxLon)
            || !double.TryParse(parts[3], System.Globalization.CultureInfo.InvariantCulture, out var maxLat)
            || minLat >= maxLat || minLon >= maxLon)
            throw new InvalidDataException("MBTiles bounds are invalid.");
        using var packageStream = File.OpenRead(filePath);
        var id = "import-" + Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(packageStream)).ToLowerInvariant()[..16];
        using var target = Open();
        using var transaction = target.BeginTransaction();
        long count = 0;
        var minZ = 19;
        var maxZ = 0;
        using (var read = source.CreateCommand())
        {
            read.CommandText = "SELECT zoom_level,tile_column,tile_row,tile_data FROM tiles";
            using var reader = read.ExecuteReader();
            using var write = target.CreateCommand();
            write.Transaction = transaction;
            write.CommandText = """
                INSERT OR IGNORE INTO tiles(provider,z,x,y,image,expires,last_access,saved)
                VALUES($p,$z,$x,$y,$image,$expires,$time,1)
                """;
            write.Parameters.AddWithValue("$p", id);
            var zParam = write.Parameters.Add("$z", SqliteType.Integer);
            var xParam = write.Parameters.Add("$x", SqliteType.Integer);
            var yParam = write.Parameters.Add("$y", SqliteType.Integer);
            var imageParam = write.Parameters.Add("$image", SqliteType.Blob);
            write.Parameters.AddWithValue("$expires", long.MaxValue);
            write.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            while (reader.Read())
            {
                var z = reader.GetInt32(0);
                var x = reader.GetInt32(1);
                var tmsY = reader.GetInt32(2);
                if (z is < 0 or > 19 || x < 0 || tmsY < 0 || x >= 1 << z || tmsY >= 1 << z)
                    throw new InvalidDataException("MBTiles contains an invalid tile coordinate.");
                var image = (byte[])reader[3];
                if (image.Length == 0) throw new InvalidDataException("MBTiles contains an empty tile.");
                zParam.Value = z;
                xParam.Value = x;
                yParam.Value = (1 << z) - 1 - tmsY;
                imageParam.Value = image;
                write.ExecuteNonQuery();
                count++;
                minZ = Math.Min(minZ, z);
                maxZ = Math.Max(maxZ, z);
            }
        }
        if (count == 0) throw new InvalidDataException("MBTiles package contains no tiles.");
        var imported = new ImportedMap(id, metadata.GetValueOrDefault("name", Path.GetFileNameWithoutExtension(filePath)),
            metadata.GetValueOrDefault("attribution", "Imported MBTiles"),
            new GeoBounds(minLat, minLon, maxLat, maxLon), minZ, maxZ, count);
        using (var command = target.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT OR REPLACE INTO imported_maps(id,name,attribution,min_lat,min_lon,max_lat,max_lon,min_z,max_z,tile_count)
                VALUES($id,$name,$attr,$minlat,$minlon,$maxlat,$maxlon,$minz,$maxz,$count)
                """;
            command.Parameters.AddWithValue("$id", imported.Id);
            command.Parameters.AddWithValue("$name", imported.Name);
            command.Parameters.AddWithValue("$attr", imported.Attribution);
            command.Parameters.AddWithValue("$minlat", minLat);
            command.Parameters.AddWithValue("$minlon", minLon);
            command.Parameters.AddWithValue("$maxlat", maxLat);
            command.Parameters.AddWithValue("$maxlon", maxLon);
            command.Parameters.AddWithValue("$minz", minZ);
            command.Parameters.AddWithValue("$maxz", maxZ);
            command.Parameters.AddWithValue("$count", count);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        return imported;
    }

    public void Delete(string id)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM imported_maps WHERE id=$id; DELETE FROM tiles WHERE provider=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
