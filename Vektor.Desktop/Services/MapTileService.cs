using System.Collections.Concurrent;
using System.Net;
using Microsoft.Data.Sqlite;

namespace Vektor.Desktop.Services;

public sealed class MapTileService : IDisposable
{
    private readonly string _databasePath;
    public string DatabasePath => _databasePath;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _requestLocks = new();
    private readonly object _dbGate = new();
    private DateTimeOffset _retryAfter;
    private long _cacheLimitBytes = 512L * 1024 * 1024;
    public event EventHandler? StateChanged;
    public string State { get; private set; } = "Loading tiles";

    public MapTileService(string? rootDirectory = null, HttpMessageHandler? httpHandler = null)
    {
        var root = rootDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Vektor2", "Maps");
        Directory.CreateDirectory(root);
        _databasePath = Path.Combine(root, "tiles.db");
        _http = new HttpClient(httpHandler ?? new HttpClientHandler());
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("VektorControl/1.0 (desktop map viewer)");
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS tiles (
              provider TEXT NOT NULL, z INTEGER NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL,
              image BLOB NOT NULL, etag TEXT, modified TEXT, expires INTEGER NOT NULL,
              last_access INTEGER NOT NULL, saved INTEGER NOT NULL DEFAULT 0,
              PRIMARY KEY(provider,z,x,y));
            CREATE INDEX IF NOT EXISTS tiles_lru ON tiles(saved,last_access);
            CREATE TABLE IF NOT EXISTS areas (
              id TEXT PRIMARY KEY, name TEXT NOT NULL, provider TEXT NOT NULL,
              min_lat REAL NOT NULL, min_lon REAL NOT NULL, max_lat REAL NOT NULL, max_lon REAL NOT NULL,
              min_z INTEGER NOT NULL, max_z INTEGER NOT NULL, tile_count INTEGER NOT NULL,
              complete INTEGER NOT NULL DEFAULT 0, created TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS area_tiles (
              area_id TEXT NOT NULL, provider TEXT NOT NULL, z INTEGER NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL,
              PRIMARY KEY(area_id,provider,z,x,y));
            """;
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection($"Data Source={_databasePath};Pooling=True");
        db.Open();
        return db;
    }

    public void SetLimitMb(int megabytes) => _cacheLimitBytes = Math.Clamp(megabytes, 64, 4096) * 1024L * 1024;

    public async Task<byte[]?> GetTileAsync(TileProviderConfiguration provider, int z, int x, int y,
        bool automaticCaching = true, CancellationToken cancellationToken = default)
    {
        var key = $"{provider.Id}/{z}/{x}/{y}";
        var gate = _requestLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return await FetchAsync(provider, z, x, y, automaticCaching, cancellationToken).ConfigureAwait(false); }
        finally { gate.Release(); }
    }

    private async Task<byte[]?> FetchAsync(TileProviderConfiguration provider, int z, int x, int y,
        bool automaticCaching, CancellationToken cancellationToken)
    {
        try
        {
            var existing = Read(provider.Id, z, x, y);
            if (existing is not null && (existing.Value.Saved || existing.Value.Expires > DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
            {
                SetState("Online");
                return existing.Value.Image;
            }
            if (DateTimeOffset.UtcNow < _retryAfter)
            {
                SetState(existing is null ? "Network unavailable" : "Partially cached");
                return existing?.Image;
            }
            SetState("Loading tiles");
            var url = provider.UrlTemplate.Replace("{z}", z.ToString()).Replace("{x}", x.ToString())
                .Replace("{y}", y.ToString());
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (existing?.ETag is { } etag && System.Net.Http.Headers.EntityTagHeaderValue.TryParse(etag, out var tag))
                request.Headers.IfNoneMatch.Add(tag);
            if (existing?.Modified is { } modified && DateTimeOffset.TryParse(modified, out var date))
                request.Headers.IfModifiedSince = date;
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotModified && existing is not null)
            {
                if (automaticCaching) Write(provider.Id, z, x, y, existing.Value.Image,
                    existing.Value.ETag, existing.Value.Modified, Expiry(response), existing.Value.Saved);
                SetState("Online");
                return existing.Value.Image;
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType is not ("image/png" or "image/jpeg" or "image/webp"))
                return existing?.Image;
            var image = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if (automaticCaching && response.Headers.CacheControl?.NoStore != true)
            {
                Write(provider.Id, z, x, y, image, response.Headers.ETag?.ToString(),
                    response.Content.Headers.LastModified?.ToString("R"), Expiry(response), existing?.Saved ?? false);
                TrimCache();
            }
            else if (response.Headers.CacheControl?.NoStore == true)
                DeleteTile(provider.Id, z, x, y);
            SetState("Online");
            return image;
        }
        catch (Exception error) when ((error is HttpRequestException or TaskCanceledException)
                                      && !cancellationToken.IsCancellationRequested)
        {
            _retryAfter = DateTimeOffset.UtcNow.AddSeconds(20);
            SetState("Network unavailable");
            return Read(provider.Id, z, x, y)?.Image;
        }
    }

    private static long Expiry(HttpResponseMessage response)
    {
        var now = DateTimeOffset.UtcNow;
        if (response.Headers.CacheControl?.NoCache == true) return now.ToUnixTimeSeconds();
        if (response.Headers.CacheControl?.MaxAge is { } age) return now.Add(age).ToUnixTimeSeconds();
        if (response.Content.Headers.Expires is { } expires) return expires.ToUnixTimeSeconds();
        if (response.Headers.CacheControl?.MustRevalidate == true) return now.ToUnixTimeSeconds();
        return now.AddDays(7).ToUnixTimeSeconds();
    }

    private void DeleteTile(string provider, int z, int x, int y)
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = "DELETE FROM tiles WHERE provider=$p AND z=$z AND x=$x AND y=$y AND saved=0";
            command.Parameters.AddWithValue("$p", provider);
            command.Parameters.AddWithValue("$z", z);
            command.Parameters.AddWithValue("$x", x);
            command.Parameters.AddWithValue("$y", y);
            command.ExecuteNonQuery();
        }
    }

    private (byte[] Image, string? ETag, string? Modified, long Expires, bool Saved)? Read(string provider,
        int z, int x, int y)
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = "SELECT image,etag,modified,expires,saved FROM tiles WHERE provider=$p AND z=$z AND x=$x AND y=$y";
            command.Parameters.AddWithValue("$p", provider);
            command.Parameters.AddWithValue("$z", z);
            command.Parameters.AddWithValue("$x", x);
            command.Parameters.AddWithValue("$y", y);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            var result = ((byte[])reader[0], reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetInt64(3), reader.GetInt64(4) != 0);
            reader.Close();
            using var touch = db.CreateCommand();
            touch.CommandText = "UPDATE tiles SET last_access=$time WHERE provider=$p AND z=$z AND x=$x AND y=$y";
            touch.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            touch.Parameters.AddWithValue("$p", provider);
            touch.Parameters.AddWithValue("$z", z);
            touch.Parameters.AddWithValue("$x", x);
            touch.Parameters.AddWithValue("$y", y);
            touch.ExecuteNonQuery();
            return result;
        }
    }

    private void Write(string provider, int z, int x, int y, byte[] image, string? etag,
        string? modified, long expires, bool saved)
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                INSERT INTO tiles(provider,z,x,y,image,etag,modified,expires,last_access,saved)
                VALUES($p,$z,$x,$y,$image,$etag,$modified,$expires,$time,$saved)
                ON CONFLICT(provider,z,x,y) DO UPDATE SET image=$image,etag=$etag,modified=$modified,
                expires=$expires,last_access=$time,saved=MAX(saved,$saved)
                """;
            command.Parameters.AddWithValue("$p", provider);
            command.Parameters.AddWithValue("$z", z);
            command.Parameters.AddWithValue("$x", x);
            command.Parameters.AddWithValue("$y", y);
            command.Parameters.AddWithValue("$image", image);
            command.Parameters.AddWithValue("$etag", (object?)etag ?? DBNull.Value);
            command.Parameters.AddWithValue("$modified", (object?)modified ?? DBNull.Value);
            command.Parameters.AddWithValue("$expires", expires);
            command.Parameters.AddWithValue("$time", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            command.Parameters.AddWithValue("$saved", saved ? 1 : 0);
            command.ExecuteNonQuery();
        }
    }

    public bool HasTile(string provider, int z, int x, int y)
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = "SELECT 1 FROM tiles WHERE provider=$p AND z=$z AND x=$x AND y=$y";
            command.Parameters.AddWithValue("$p", provider);
            command.Parameters.AddWithValue("$z", z);
            command.Parameters.AddWithValue("$x", x);
            command.Parameters.AddWithValue("$y", y);
            return command.ExecuteScalar() is not null;
        }
    }
    public bool HasReusableTile(string provider, int z, int x, int y)
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                SELECT 1 FROM tiles WHERE provider=$p AND z=$z AND x=$x AND y=$y
                AND (saved=1 OR expires>$now)
                """;
            command.Parameters.AddWithValue("$p", provider);
            command.Parameters.AddWithValue("$z", z);
            command.Parameters.AddWithValue("$x", x);
            command.Parameters.AddWithValue("$y", y);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return command.ExecuteScalar() is not null;
        }
    }
    public byte[]? GetLocalTile(string provider, int z, int x, int y) => Read(provider, z, x, y)?.Image;

    public void ImportTile(string provider, int z, int x, int y, byte[] image) =>
        Write(provider, z, x, y, image, null, null, long.MaxValue, true);

    public void MarkSaved(string provider, int z, int x, int y)
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = "UPDATE tiles SET saved=1 WHERE provider=$p AND z=$z AND x=$x AND y=$y";
            command.Parameters.AddWithValue("$p", provider);
            command.Parameters.AddWithValue("$z", z);
            command.Parameters.AddWithValue("$x", x);
            command.Parameters.AddWithValue("$y", y);
            command.ExecuteNonQuery();
        }
    }

    public (long Bytes, long Limit) CacheUsage()
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = "SELECT COALESCE(SUM(length(image)),0) FROM tiles WHERE saved=0";
            return (Convert.ToInt64(command.ExecuteScalar()), _cacheLimitBytes);
        }
    }

    public void ClearAutomaticCache()
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            command.CommandText = "DELETE FROM tiles WHERE saved=0";
            command.ExecuteNonQuery();
        }
    }

    private void TrimCache()
    {
        lock (_dbGate)
        {
            using var db = Open();
            using var command = db.CreateCommand();
            while (true)
            {
                command.CommandText = "SELECT COALESCE(SUM(length(image)),0) FROM tiles WHERE saved=0";
                if (Convert.ToInt64(command.ExecuteScalar()) <= _cacheLimitBytes) return;
                command.CommandText = """
                    DELETE FROM tiles WHERE rowid IN
                    (SELECT rowid FROM tiles WHERE saved=0 ORDER BY last_access ASC LIMIT 100)
                    """;
                if (command.ExecuteNonQuery() == 0) return;
            }
        }
    }

    private void SetState(string state)
    {
        if (State == state) return;
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _http.Dispose();
}
