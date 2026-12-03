#if VEKTOR_DESKTOP_HOST
using System.IO.Pipes;

namespace Vektor.Desktop.Services;

public sealed class SingleInstanceCoordinator : IDisposable
{
    private const string MutexName = "VektorControl.Desktop.SingleInstance";
    private const string PipeName = "VektorControl.Desktop.Activation";
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _handlerGate = new();
    private Action? _activationHandler;
    private bool _pendingActivation;

    private SingleInstanceCoordinator(Mutex mutex, bool isPrimary)
    {
        _mutex = mutex;
        IsPrimary = isPrimary;
        Current = this;
        if (isPrimary) _ = Task.Run(ListenAsync);
    }

    public static SingleInstanceCoordinator? Current { get; private set; }
    public bool IsPrimary { get; }

    public static SingleInstanceCoordinator Acquire()
    {
        var mutex = new Mutex(true, MutexName, out var createdNew);
        return new SingleInstanceCoordinator(mutex, createdNew);
    }

    public void SetActivationHandler(Action handler)
    {
        lock (_handlerGate)
        {
            _activationHandler = handler;
            if (!_pendingActivation) return;
            _pendingActivation = false;
            handler();
        }
    }

    public void SignalPrimary()
    {
        if (IsPrimary) return;
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(500);
            client.WriteByte(1);
            client.Flush();
        }
        catch (Exception error) when (error is IOException or TimeoutException or UnauthorizedAccessException)
        {
            // The primary instance may still be starting. The single-instance mutex
            // remains authoritative even if activation could not be delivered yet.
        }
    }

    private async Task ListenAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(_cts.Token);
                var buffer = new byte[1];
                if (await server.ReadAsync(buffer, _cts.Token) <= 0) continue;
                Action? handler;
                lock (_handlerGate)
                {
                    handler = _activationHandler;
                    if (handler is null) _pendingActivation = true;
                }
                handler?.Invoke();
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
                return;
            }
            catch (IOException)
            {
                if (_cts.IsCancellationRequested) return;
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (IsPrimary)
        {
            try { _mutex.ReleaseMutex(); }
            catch (ApplicationException) { }
        }
        _mutex.Dispose();
        _cts.Dispose();
        if (ReferenceEquals(Current, this)) Current = null;
    }
}

#endif
