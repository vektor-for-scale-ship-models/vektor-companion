using System.Buffers.Binary;
using System.Text;

namespace Vektor.Desktop.Services;

public sealed record MavlinkFtpDirectoryEntry(
    string Name,
    bool IsDirectory,
    long Size,
    DateTimeOffset? ModifiedUtc);

public sealed class MavlinkFtpException : IOException
{
    public MavlinkFtpException(byte errorCode, string message) : base(message) => ErrorCode = errorCode;
    public byte ErrorCode { get; }
}

/// <summary>
/// Small MAVLink FTP v1 client used by the Hardware/Storage explorer. It deliberately
/// implements the standard request/ACK path first. ArduPilot-compatible burst reads and
/// pipelined writes can be added later without changing the view-model contract.
/// </summary>
public sealed class MavlinkFtpClient : IDisposable
{
    public const ulong CapabilityFlag = 32; // MAV_PROTOCOL_CAPABILITY_FTP

    private const byte OpTerminateSession = 1;
    private const byte OpResetSessions = 2;
    private const byte OpListDirectory = 3;
    private const byte OpOpenFileReadOnly = 4;
    private const byte OpReadFile = 5;
    private const byte OpCreateFile = 6;
    private const byte OpWriteFile = 7;
    private const byte OpRemoveFile = 8;
    private const byte OpCreateDirectory = 9;
    private const byte OpRemoveDirectory = 10;
    private const byte OpListDirectoryWithTime = 16;
    private const byte OpAck = 128;
    private const byte OpNak = 129;

    private const byte ErrEof = 6;
    private const byte ErrUnknownCommand = 7;
    private const int HeaderLength = 12;
    private const int MaxDataLength = 239;

    private readonly MavlinkConnection _connection;
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly object _responseGate = new();
    private ushort _sequence;
    private ushort _pendingSequence;
    private byte _pendingRequestOpcode;
    private TaskCompletionSource<FtpResponse>? _pendingResponse;
    private bool _disposed;

    private readonly record struct FtpResponse(
        ushort Sequence,
        byte Session,
        byte Opcode,
        byte Size,
        byte RequestOpcode,
        bool BurstComplete,
        uint Offset,
        byte[] Data)
    {
        public bool IsAck => Opcode == OpAck;
        public bool IsNak => Opcode == OpNak;
        public byte ErrorCode => IsNak && Data.Length > 0 ? Data[0] : (byte)0;
        public byte? Errno => IsNak && Data.Length > 1 ? Data[1] : null;
    }

    public MavlinkFtpClient(MavlinkConnection connection)
    {
        _connection = connection;
        _connection.FileTransferProtocolReceived += OnFileTransferProtocolReceived;
    }

    public bool IsSupported => _connection.IsVehicleSessionActive &&
                               (_connection.AutopilotCapabilities & CapabilityFlag) != 0;

    public async Task<IReadOnlyList<MavlinkFtpDirectoryEntry>> ListDirectoryAsync(
        string path,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        EnsureSupported();
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            path = NormalizeRemotePath(path, directory: true);
            try
            {
                return await ListDirectoryCoreAsync(path, OpListDirectoryWithTime, includeTime: true, progress, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception error) when (error is MavlinkFtpException { ErrorCode: 1 or ErrUnknownCommand } or TimeoutException)
            {
                // Some ArduPilot builds reject opcode 16 with generic failure or no NAK.
                // The optional timestamp extension must not prevent standard browsing.
                progress?.Report("Timestamp listing is not supported by this firmware; using standard MAVFTP listing.");
                return await ListDirectoryCoreAsync(path, OpListDirectory, includeTime: false, progress, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<IReadOnlyList<MavlinkFtpDirectoryEntry>> ListDirectoryCoreAsync(
        string path,
        byte opcode,
        bool includeTime,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var result = new List<MavlinkFtpDirectoryEntry>();
        uint offset = 0;
        while (true)
        {
            var response = await SendPathCommandAsync(opcode, path, offset, cancellationToken).ConfigureAwait(false);
            if (response.IsNak)
            {
                if (response.ErrorCode == ErrEof) break;
                throw CreateError(response, $"Unable to list {path}");
            }

            if (!response.IsAck)
                throw new IOException($"Unexpected MAVFTP opcode {response.Opcode} while listing {path}.");

            var consumed = ParseDirectoryEntries(response.Data, includeTime, result);
            if (consumed == 0)
                break; // Defensive: avoid an infinite offset loop on a malformed server response.

            offset += (uint)consumed;
            progress?.Report($"Reading {path} · {offset} entries");
        }

        return result
            .OrderByDescending(entry => entry.IsDirectory)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task DownloadFileAsync(
        string path,
        Stream destination,
        IProgress<(long Current, long Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        EnsureSupported();
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite) throw new ArgumentException("Destination stream is not writable.", nameof(destination));

        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        byte? session = null;
        try
        {
            path = NormalizeRemotePath(path, directory: false);
            var opened = await SendPathCommandAsync(OpOpenFileReadOnly, path, 0, cancellationToken).ConfigureAwait(false);
            ThrowIfNak(opened, $"Unable to open {path}");
            if (!opened.IsAck || opened.Data.Length < 4)
                throw new IOException($"MAVFTP did not return a valid file size for {path}.");

            session = opened.Session;
            var total = BinaryPrimitives.ReadUInt32LittleEndian(opened.Data.AsSpan(0, 4));
            uint offset = 0;
            while (offset < total)
            {
                var wanted = (byte)Math.Min((uint)MaxDataLength, total - offset);
                var response = await SendCommandAsync(OpReadFile, session.Value, offset, wanted, ReadOnlyMemory<byte>.Empty, cancellationToken)
                    .ConfigureAwait(false);
                if (response.IsNak && response.ErrorCode == ErrEof) break;
                ThrowIfNak(response, $"Unable to read {path}");
                if (!response.IsAck)
                    throw new IOException($"Unexpected MAVFTP opcode {response.Opcode} while reading {path}.");
                if (response.Data.Length == 0) break;

                await destination.WriteAsync(response.Data, cancellationToken).ConfigureAwait(false);
                offset += (uint)response.Data.Length;
                progress?.Report((offset, total));
            }
            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (session is { } activeSession)
                await TryTerminateSessionAsync(activeSession, cancellationToken).ConfigureAwait(false);
            _operationGate.Release();
        }
    }

    public async Task UploadFileAsync(
        string path,
        Stream source,
        IProgress<(long Current, long? Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        EnsureSupported();
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead) throw new ArgumentException("Source stream is not readable.", nameof(source));

        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        byte? session = null;
        try
        {
            path = NormalizeRemotePath(path, directory: false);
            var opened = await SendPathCommandAsync(OpCreateFile, path, 0, cancellationToken).ConfigureAwait(false);
            ThrowIfNak(opened, $"Unable to create {path}");
            if (!opened.IsAck) throw new IOException($"Unexpected MAVFTP response while creating {path}.");
            session = opened.Session;

            var buffer = new byte[MaxDataLength];
            uint offset = 0;
            long? total = source.CanSeek ? source.Length - source.Position : null;
            while (true)
            {
                var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
                if (read <= 0) break;
                var response = await SendCommandAsync(
                        OpWriteFile, session.Value, offset, (byte)read, buffer.AsMemory(0, read), cancellationToken)
                    .ConfigureAwait(false);
                ThrowIfNak(response, $"Unable to write {path}");
                if (!response.IsAck) throw new IOException($"Unexpected MAVFTP response while writing {path}.");
                offset += (uint)read;
                progress?.Report((offset, total));
            }
        }
        finally
        {
            if (session is { } activeSession)
                await TryTerminateSessionAsync(activeSession, cancellationToken).ConfigureAwait(false);
            _operationGate.Release();
        }
    }

    public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken = default) =>
        ExecutePathMutationAsync(OpCreateDirectory, NormalizeRemotePath(path, directory: true), "create directory", cancellationToken);

    public Task RemoveFileAsync(string path, CancellationToken cancellationToken = default) =>
        ExecutePathMutationAsync(OpRemoveFile, NormalizeRemotePath(path, directory: false), "remove file", cancellationToken);

    public Task RemoveDirectoryAsync(string path, CancellationToken cancellationToken = default) =>
        ExecutePathMutationAsync(OpRemoveDirectory, NormalizeRemotePath(path, directory: true), "remove directory", cancellationToken);

    public async Task ResetSessionsAsync(CancellationToken cancellationToken = default)
    {
        EnsureSupported();
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var response = await SendCommandAsync(OpResetSessions, 0, 0, 0, ReadOnlyMemory<byte>.Empty, cancellationToken)
                .ConfigureAwait(false);
            ThrowIfNak(response, "Unable to reset MAVFTP sessions");
        }
        finally { _operationGate.Release(); }
    }

    private async Task ExecutePathMutationAsync(byte opcode, string path, string action, CancellationToken cancellationToken)
    {
        EnsureSupported();
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var response = await SendPathCommandAsync(opcode, path, 0, cancellationToken).ConfigureAwait(false);
            ThrowIfNak(response, $"Unable to {action}: {path}");
            if (!response.IsAck) throw new IOException($"Unexpected MAVFTP response while trying to {action}.");
        }
        finally { _operationGate.Release(); }
    }

    private async Task TryTerminateSessionAsync(byte session, CancellationToken cancellationToken)
    {
        try
        {
            await SendCommandAsync(OpTerminateSession, session, 0, 0, ReadOnlyMemory<byte>.Empty, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // The file operation is already complete/failed. Session cleanup is best-effort;
            // a later explicit ResetSessions can recover a server-side stale handle.
        }
    }

    private Task<FtpResponse> SendPathCommandAsync(byte opcode, string path, uint offset, CancellationToken cancellationToken)
    {
        var pathBytes = Encoding.UTF8.GetBytes(path);
        if (pathBytes.Length > MaxDataLength)
            throw new ArgumentOutOfRangeException(nameof(path), $"MAVFTP path is too long ({pathBytes.Length} bytes; maximum {MaxDataLength}).");
        return SendCommandAsync(opcode, 0, offset, (byte)pathBytes.Length, pathBytes, cancellationToken);
    }

    private async Task<FtpResponse> SendCommandAsync(
        byte opcode,
        byte session,
        uint offset,
        byte size,
        ReadOnlyMemory<byte> data,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (data.Length > MaxDataLength) throw new ArgumentOutOfRangeException(nameof(data));
        if (opcode != OpReadFile && size != data.Length)
            throw new ArgumentException("MAVFTP command size must match the data length for this opcode.", nameof(size));

        var sequence = unchecked(++_sequence);
        var payload = new byte[HeaderLength + data.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(0, 2), sequence);
        payload[2] = session;
        payload[3] = opcode;
        payload[4] = size;
        payload[5] = 0; // req_opcode is response-only
        payload[6] = 0; // burst_complete
        payload[7] = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(8, 4), offset);
        data.Span.CopyTo(payload.AsSpan(HeaderLength));

        var waiter = new TaskCompletionSource<FtpResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_responseGate)
        {
            if (_pendingResponse is not null)
                throw new InvalidOperationException("A MAVFTP command is already waiting for a response.");
            _pendingSequence = sequence;
            _pendingRequestOpcode = opcode;
            _pendingResponse = waiter;
        }

        try
        {
            // The spec recommends a short timeout and retransmission using the same sequence.
            // 350 ms is intentionally conservative for USB/UDP and low-rate serial telemetry.
            for (var attempt = 0; attempt < 6; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _connection.SendFileTransferProtocolAsync(payload).ConfigureAwait(false);
                try
                {
                    var response = await waiter.Task.WaitAsync(TimeSpan.FromMilliseconds(350), cancellationToken).ConfigureAwait(false);
                    _sequence = response.Sequence;
                    return response;
                }
                catch (TimeoutException) when (attempt < 5)
                {
                    // Resend the exact same command and sequence so a server can replay its response.
                }
            }
            throw new TimeoutException($"MAVFTP command {opcode} timed out after retransmissions.");
        }
        finally
        {
            lock (_responseGate)
            {
                if (ReferenceEquals(_pendingResponse, waiter)) _pendingResponse = null;
            }
        }
    }

    private void OnFileTransferProtocolReceived(ReceivedFileTransferProtocol message)
    {
        if (_disposed || message.Payload.Length < HeaderLength) return;
        var span = message.Payload.AsSpan();
        var sequence = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(0, 2));
        var size = Math.Min(span[4], (byte)MaxDataLength);
        var available = Math.Max(0, Math.Min(size, span.Length - HeaderLength));
        var response = new FtpResponse(
            sequence,
            span[2],
            span[3],
            (byte)available,
            span[5],
            span[6] != 0,
            BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8, 4)),
            span.Slice(HeaderLength, available).ToArray());

        TaskCompletionSource<FtpResponse>? waiter = null;
        lock (_responseGate)
        {
            if (_pendingResponse is not null &&
                // ArduPilot increments ACK/NAK sequences. Some peers echo the request.
                // The next request advances from whichever reply was accepted.
                (sequence == _pendingSequence || sequence == unchecked((ushort)(_pendingSequence + 1))) &&
                response.RequestOpcode == _pendingRequestOpcode &&
                response.Opcode is OpAck or OpNak)
                waiter = _pendingResponse;
        }
        waiter?.TrySetResult(response);
    }

    private static int ParseDirectoryEntries(byte[] data, bool includeTime, List<MavlinkFtpDirectoryEntry> result)
    {
        var consumed = 0;
        var start = 0;
        while (start < data.Length)
        {
            var end = Array.IndexOf(data, (byte)0, start);
            if (end < 0) end = data.Length;
            if (end == start)
            {
                start++;
                continue;
            }

            consumed++;
            var text = Encoding.UTF8.GetString(data, start, end - start);
            if (text.Length >= 1)
            {
                var type = text[0];
                var fields = text[1..].Split('\t');
                if (type is 'F' or 'D' && fields.Length >= 1 && !string.IsNullOrEmpty(fields[0]))
                {
                    long.TryParse(fields.ElementAtOrDefault(1), out var size);
                    DateTimeOffset? modified = null;
                    if (includeTime && long.TryParse(fields.ElementAtOrDefault(2), out var seconds) && seconds > 0)
                    {
                        try { modified = DateTimeOffset.FromUnixTimeSeconds(seconds); }
                        catch (ArgumentOutOfRangeException) { }
                    }
                    result.Add(new MavlinkFtpDirectoryEntry(fields[0], type == 'D', Math.Max(0, size), modified));
                }
            }
            start = end + 1;
        }
        return consumed;
    }

    public static string NormalizeRemotePath(string path, bool directory)
    {
        path = (path ?? string.Empty).Trim().Replace('\\', '/');
        if (path.Length == 0) path = "/";
        if (path.StartsWith('@'))
        {
            // Virtual directories such as @MAV_LOG are relative aliases, not absolute paths.
            while (path.Contains("//", StringComparison.Ordinal)) path = path.Replace("//", "/", StringComparison.Ordinal);
            return directory && path.Length > 1 ? path.TrimEnd('/') : path;
        }

        if (!path.StartsWith('/')) path = "/" + path;
        while (path.Contains("//", StringComparison.Ordinal)) path = path.Replace("//", "/", StringComparison.Ordinal);
        return directory && path.Length > 1 ? path.TrimEnd('/') : path;
    }

    public static string CombineRemotePath(string directory, string name)
    {
        directory = NormalizeRemotePath(directory, directory: true);
        name = (name ?? string.Empty).Trim().Trim('/');
        if (name.Length == 0) return directory;
        if (directory == "/") return "/" + name;
        return directory.TrimEnd('/') + "/" + name;
    }

    public static string ParentRemotePath(string path)
    {
        path = NormalizeRemotePath(path, directory: true);
        if (path == "/") return "/";
        if (path.StartsWith('@') && !path.Contains('/')) return "/";
        var slash = path.LastIndexOf('/');
        if (slash <= 0) return path.StartsWith('@') ? path[..Math.Max(0, slash)] : "/";
        return path[..slash];
    }

    private void EnsureSupported()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_connection.IsVehicleSessionActive)
            throw new InvalidOperationException("Storage requires an active vehicle session.");
        if ((_connection.AutopilotCapabilities & CapabilityFlag) == 0)
            throw new NotSupportedException("The connected firmware does not advertise MAV_PROTOCOL_CAPABILITY_FTP.");
    }

    private static void ThrowIfNak(FtpResponse response, string prefix)
    {
        if (response.IsNak) throw CreateError(response, prefix);
    }

    private static MavlinkFtpException CreateError(FtpResponse response, string prefix)
    {
        var name = response.ErrorCode switch
        {
            1 => "failure",
            2 => response.Errno is { } errno ? $"filesystem error {errno}" : "filesystem error",
            3 => "invalid data size",
            4 => "invalid session",
            5 => "no sessions available",
            6 => "end of file",
            7 => "unknown command",
            8 => "file already exists",
            9 => "file is protected",
            10 => "file or directory not found",
            _ => $"error {response.ErrorCode}"
        };
        return new MavlinkFtpException(response.ErrorCode, $"{prefix}: {name}.");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _connection.FileTransferProtocolReceived -= OnFileTransferProtocolReceived;
        lock (_responseGate)
        {
            _pendingResponse?.TrySetCanceled();
            _pendingResponse = null;
        }
        _operationGate.Dispose();
    }
}
