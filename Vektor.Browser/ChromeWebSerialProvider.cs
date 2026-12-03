using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Vektor.Desktop.Services;

namespace Vektor.Browser;

[SupportedOSPlatform("browser")]
internal static partial class BrowserSerialInterop
{
    [JSImport("available", "VektorSerial")]
    internal static partial bool Available();

    [JSImport("openSelectedPort", "VektorSerial")]
    internal static partial Task<bool> OpenSelectedPortAsync(int baudRate);

    [JSImport("readChunk", "VektorSerial")]
    internal static partial Task<string?> ReadChunkAsync();

    [JSImport("writeChunk", "VektorSerial")]
    internal static partial Task WriteChunkAsync(string base64);

    [JSImport("closeSelectedPort", "VektorSerial")]
    internal static partial Task CloseSelectedPortAsync();

    [JSImport("loadSettings", "VektorSerial")]
    internal static partial string? LoadSettings();

    [JSImport("saveSettings", "VektorSerial")]
    internal static partial void SaveSettings(string value);
}

/// <summary>
/// Registered before the shared UI initializes. The placeholder endpoint causes
/// Chrome's own chooser to appear only as the result of clicking Connect.
/// No USB VID/PID filters are applied; the user must grant port access.
/// </summary>
internal sealed class ChromeWebSerialProvider : IPlatformSerialPortProvider
{
    private const string Endpoint = "webserial:request";

    public IReadOnlyList<SerialEndpointInfo> GetPorts() =>
        BrowserSerialInterop.Available()
            ? [new SerialEndpointInfo(Endpoint, "USB serial · Select in Chrome…")]
            : [];

    public bool CanOpen(string endpoint) => endpoint == Endpoint;

    public async Task<Stream> OpenAsync(string endpoint, int baudRate, CancellationToken cancellationToken)
    {
        if (!CanOpen(endpoint)) throw new ArgumentException("Unknown Chrome serial endpoint.", nameof(endpoint));
        cancellationToken.ThrowIfCancellationRequested();
        // This call begins navigator.serial.requestPort in a user-gesture handler.
        if (!await BrowserSerialInterop.OpenSelectedPortAsync(baudRate))
            throw new IOException("Chrome did not open a serial port.");
        if (cancellationToken.IsCancellationRequested)
        {
            await BrowserSerialInterop.CloseSelectedPortAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }
        return new WebSerialStream();
    }
}

/// <summary>
/// Duplex Stream adapter so the existing shared MAVLink parser/encoder is unchanged.
/// Uses base64 over JS interop for portable byte-accurate transfers in the first prototype.
/// </summary>
internal sealed class WebSerialStream : Stream
{
    private bool _closed;
    private byte[] _remaining = [];
    private int _offset;
    public override bool CanRead => !_closed;
    public override bool CanSeek => false;
    public override bool CanWrite => !_closed;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("Asynchronous reads only.");
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Asynchronous writes only.");

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) =>
        ReadCoreAsync(buffer.AsMemory(offset, count), token);

    public override ValueTask<int> ReadAsync(Memory<byte> destination, CancellationToken token = default) =>
        new(ReadCoreAsync(destination, token));

    private async Task<int> ReadCoreAsync(Memory<byte> destination, CancellationToken token)
    {
        if (_closed) return 0;
        if (destination.IsEmpty) return 0;
        if (_offset == _remaining.Length)
        {
            token.ThrowIfCancellationRequested();
            // A canceled read is normal during explicit Disconnect, but a missing
            // port during an active connection must be reported as link loss.
            // Empty chunks are not EOF: retry rather than returning a zero-length
            // read that would spin the shared MAVLink receive loop.
            do
            {
                string? encoded;
                try { encoded = await BrowserSerialInterop.ReadChunkAsync().WaitAsync(token); }
                catch (JSException error) { throw new IOException($"Chrome USB serial read failed: {error.Message}", error); }
                if (encoded is null)
                {
                    token.ThrowIfCancellationRequested();
                    throw new IOException("Chrome USB serial port closed or device unplugged.");
                }
                _remaining = Convert.FromBase64String(encoded);
                _offset = 0;
            } while (_remaining.Length == 0);
        }
        var length = Math.Min(destination.Length, _remaining.Length - _offset);
        _remaining.AsMemory(_offset, length).CopyTo(destination);
        _offset += length;
        return length;
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken token) =>
        WriteAsync(buffer.AsMemory(offset, count), token).AsTask();

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> source, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (_closed) throw new ObjectDisposedException(nameof(WebSerialStream));
        try { await BrowserSerialInterop.WriteChunkAsync(Convert.ToBase64String(source.Span)).WaitAsync(token); }
        catch (JSException error) { throw new IOException($"Chrome USB serial write failed: {error.Message}", error); }
    }

    protected override void Dispose(bool disposing)
    {
        if (!_closed && disposing)
        {
            _closed = true;
            // The normal connection owner has canceled its read token before disposing.
            // JavaScript also closes the port on pagehide/navigation.
            _ = BrowserSerialInterop.CloseSelectedPortAsync();
        }
        base.Dispose(disposing);
    }
}
