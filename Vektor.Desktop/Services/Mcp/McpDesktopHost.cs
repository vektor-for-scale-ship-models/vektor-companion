#if VEKTOR_DESKTOP_HOST
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Threading;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Services.Mcp;

/// <summary>Opt-in, same-user IPC to the running desktop; no TCP listener or device access in the bridge.</summary>
internal sealed class McpDesktopHost : IDisposable
{
    internal static string PipeName => "VektorControl.Mcp." + Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(Environment.UserDomainName + "\\" + Environment.UserName)))[..24];
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _listener;
    private readonly McpTools _tools;
    private readonly MainWindowViewModel _model;
    private readonly object _gate = new();
    private NamedPipeServerStream? _pipe;
    private int _disposed;

    internal McpDesktopHost(MainWindowViewModel model)
    {
        _tools = new McpTools(model);
        _model = model;
        // Bind synchronously so a failed enable is reported by the settings switch.
        _pipe = CreatePipe();
        _listener = Task.Run(ListenAsync);
    }

    private static NamedPipeServerStream CreatePipe() => new(PipeName, PipeDirection.InOut, 1,
        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                NamedPipeServerStream pipe;
                lock (_gate)
                {
                    if (_stop.IsCancellationRequested) return;
                    pipe = _pipe ??= CreatePipe();
                }
                await using var pipeLifetime = pipe;
                await pipe.WaitForConnectionAsync(_stop.Token);
                using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, leaveOpen: true);
                await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };
                var protocol = new McpProtocol(async (name, args) =>
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        _stop.Token.ThrowIfCancellationRequested();
                        return _tools.Invoke(name, args);
                    }));
                while (!_stop.IsCancellationRequested && await McpProtocol.ReadLineAsync(reader, _stop.Token) is { } line)
                {
                    var response = await protocol.HandleAsync(line);
                    if (response is not null) await writer.WriteLineAsync(response.AsMemory(), _stop.Token);
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { return; }
            catch (ObjectDisposedException) when (_stop.IsCancellationRequested) { return; }
            catch (IOException) { /* Client disconnected or sent an oversized message; accept the next client. */ }
            catch (Exception error)
            {
                await Console.Error.WriteLineAsync($"MCP listener stopped: {error.Message}");
                Dispatcher.UIThread.Post(() =>
                {
                    if (_stop.IsCancellationRequested) return;
                    _model.Settings.McpEnabled = false;
                    _model.ReportStatus($"MCP stopped: {error.Message}");
                });
                return;
            }
            finally
            {
                lock (_gate)
                {
                    _pipe?.Dispose();
                    _pipe = null;
                }
            }
        }
    }

    internal static async Task<int> RunStdioBridgeAsync()
    {
        try
        {
            await using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var stop = new CancellationTokenSource();
            await pipe.ConnectAsync(5000, stop.Token);
            var input = Console.OpenStandardInput();
            var output = Console.OpenStandardOutput();
            var upstream = input.CopyToAsync(pipe, stop.Token);
            var downstream = pipe.CopyToAsync(output, stop.Token);
            var completed = await Task.WhenAny(upstream, downstream);
            await completed;
            stop.Cancel();
            // Closing the pipe also interrupts pending I/O on platforms without cancellable pipe reads.
            pipe.Dispose();
            // A console stdin read may not support cancellation. Observe pending faults
            // without delaying process exit when the desktop disables MCP.
            _ = Task.WhenAll(upstream, downstream).ContinueWith(task => { _ = task.Exception; }, TaskScheduler.Default);
            return 0;
        }
        catch (Exception error) when (error is IOException or TimeoutException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync("Cannot reach Vektor MCP. Enable Settings > MCP in the desktop (or use --enable-mcp); close any other MCP client. " + error.Message);
            return 1;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        lock (_gate)
        {
            _stop.Cancel();
            _pipe?.Dispose();
            _pipe = null;
        }
        // Do not block the UI thread: an in-flight request may be waiting on its dispatcher.
        _ = _listener.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
    }
}
#endif
