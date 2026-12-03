namespace Vektor.Desktop.Services;

/// <summary>
/// Describes a serial endpoint that can be presented in the connection picker.
/// Endpoint is the opaque transport address used by MavlinkConnection; DisplayName
/// is the friendly text shown to the operator.
/// </summary>
public sealed record SerialEndpointInfo(string Endpoint, string DisplayName)
{
    public override string ToString() => DisplayName;
}

/// <summary>
/// Platform hook for serial transports that cannot be implemented in the portable
/// Vektor.Desktop assembly (notably Android USB Host serial).
/// </summary>
public interface IPlatformSerialPortProvider
{
    IReadOnlyList<SerialEndpointInfo> GetPorts();
    bool CanOpen(string endpoint);
    Task<Stream> OpenAsync(string endpoint, int baudRate, CancellationToken cancellationToken);
}

/// <summary>
/// Registry populated by the Android host before Avalonia creates the application
/// view model. Windows keeps using the built-in Win32 serial implementation.
/// </summary>
public static class PlatformSerialPorts
{
    private static readonly object Gate = new();
    private static IPlatformSerialPortProvider? _provider;

    public static void Register(IPlatformSerialPortProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        lock (Gate) _provider = provider;
    }

    public static void Unregister(IPlatformSerialPortProvider provider)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_provider, provider)) _provider = null;
        }
    }

    public static IReadOnlyList<SerialEndpointInfo> GetPorts()
    {
        IPlatformSerialPortProvider? provider;
        lock (Gate) provider = _provider;

        if (provider is not null)
        {
            try { return provider.GetPorts(); }
            catch { return Array.Empty<SerialEndpointInfo>(); }
        }

        if (OperatingSystem.IsWindows())
            return NativeSerialPort.GetPortNames()
                .Select(static name => new SerialEndpointInfo(name, name))
                .ToArray();

        return Array.Empty<SerialEndpointInfo>();
    }

    public static async Task<Stream> OpenAsync(
        string endpoint,
        int baudRate,
        CancellationToken cancellationToken)
    {
        IPlatformSerialPortProvider? provider;
        lock (Gate) provider = _provider;

        if (provider is not null && provider.CanOpen(endpoint))
            return await provider.OpenAsync(endpoint, baudRate, cancellationToken).ConfigureAwait(false);

        if (OperatingSystem.IsWindows())
            return NativeSerialPort.Open(endpoint, baudRate).BaseStream;

        throw new PlatformNotSupportedException(
            $"Serial endpoint '{endpoint}' is not supported on this platform.");
    }
}
