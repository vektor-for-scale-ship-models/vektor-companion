using System.Collections.Concurrent;

namespace Vektor.Desktop.Services;

/// <summary>
/// Authoritative typed parameter cache for one MAVLink vehicle.
///
/// The connection owns wire framing; this service owns parameter identity, type,
/// encoding, synchronization and verified writes. UI/features should use this
/// service instead of constructing PARAM_SET/PARAM_REQUEST_READ transactions.
/// </summary>
public sealed class MavlinkParameterService : IDisposable
{
    private readonly MavlinkConnection _connection;
    private readonly ConcurrentDictionary<string, ReceivedParameter> _cache = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private volatile bool _bulkSyncActive;
    private bool _disposed;

    public MavlinkParameterService(MavlinkConnection connection)
    {
        _connection = connection;
        _connection.ParameterReceived += OnParameterReceived;
    }

    /// <summary>
    /// Raised for normal live updates/readbacks. Bulk synchronization is deliberately
    /// suppressed and published once through SynchronizeAsync's returned snapshot.
    /// </summary>
    public event Action<ReceivedParameter>? ParameterUpdated;

    public bool IsSynchronizing => _bulkSyncActive;

    public IReadOnlyList<ReceivedParameter> Snapshot => _cache.Values
        .OrderBy(parameter => parameter.Index)
        .ThenBy(parameter => parameter.Name, StringComparer.Ordinal)
        .ToArray();

    public bool TryGet(string name, out ReceivedParameter parameter) => _cache.TryGetValue(name, out parameter);

    public async Task<IReadOnlyList<ReceivedParameter>> SynchronizeAsync(
        TimeSpan? timeout = null,
        int recoveryPasses = 4,
        Action<int, int>? progress = null)
    {
        ThrowIfDisposed();
        var sessionToken = _connection.VehicleSessionToken;
        await _operationLock.WaitAsync(sessionToken);
        try
        {
            sessionToken.ThrowIfCancellationRequested();
            _bulkSyncActive = true;
            var snapshot = await _connection.DownloadParametersAsync(timeout, recoveryPasses, progress);
            sessionToken.ThrowIfCancellationRequested();

            // Publish atomically from the caller's point of view. Do not leave stale names
            // from a previous firmware/configuration in the cache.
            _cache.Clear();
            foreach (var parameter in snapshot) _cache[parameter.Name] = parameter;
            return snapshot;
        }
        finally
        {
            _bulkSyncActive = false;
            _operationLock.Release();
        }
    }

    public async Task<ReceivedParameter> ReadAsync(string name, TimeSpan? timeout = null, int retries = 2)
    {
        ThrowIfDisposed();
        var sessionToken = _connection.VehicleSessionToken;
        await _operationLock.WaitAsync(sessionToken);
        try
        {
            sessionToken.ThrowIfCancellationRequested();
            var parameter = await _connection.RequestParameterValueAsync(name, timeout, retries);
            sessionToken.ThrowIfCancellationRequested();
            _cache[name] = parameter;
            return parameter;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task<ReceivedParameter> WriteAsync(
        string name,
        double value,
        TimeSpan? timeout = null,
        int retries = 2)
    {
        ThrowIfDisposed();
        var sessionToken = _connection.VehicleSessionToken;
        await _operationLock.WaitAsync(sessionToken);
        try
        {
            sessionToken.ThrowIfCancellationRequested();
            if (!_cache.TryGetValue(name, out var current))
                throw new InvalidOperationException($"Parameter {name} is not in the synchronized cache. Refresh parameters before writing.");

            // Preserve the type and the encoding that were actually observed for this parameter.
            // This avoids silently changing MAV_PARAM_TYPE or applying the wrong union/cast rule.
            var confirmed = await _connection.SetParameterValueAsync(
                name,
                value,
                current.Type,
                current.Encoding,
                timeout,
                retries);
            sessionToken.ThrowIfCancellationRequested();
            _cache[name] = confirmed;
            return confirmed;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public void Clear() => _cache.Clear();

    private void OnParameterReceived(ReceivedParameter parameter)
    {
        if (!_connection.IsVehicleSessionActive) return;
        // DownloadParametersAsync builds its own isolated index map. Do not let a failed
        // bulk transfer partially mutate the last known-good cache. Only the completed
        // snapshot is committed by SynchronizeAsync.
        if (_bulkSyncActive) return;
        _cache[parameter.Name] = parameter;
        ParameterUpdated?.Invoke(parameter);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(MavlinkParameterService));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _connection.ParameterReceived -= OnParameterReceived;
        // Do not dispose the semaphore here: an in-flight operation may be unwinding
        // because the vehicle session was canceled and still needs to Release() it.
    }
}
