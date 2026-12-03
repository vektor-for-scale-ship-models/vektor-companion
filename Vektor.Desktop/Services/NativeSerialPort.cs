using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Vektor.Desktop.Services;

/// <summary>
/// Small Windows serial-port transport that avoids the optional System.IO.Ports assembly.
/// Vektor.Desktop is a Windows desktop application, so using the Win32 communications API
/// keeps COM-port support self-contained and removes an extra runtime/NuGet dependency.
/// </summary>
internal sealed class NativeSerialPort : IDisposable
{
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x00000080;
    private const uint FileFlagOverlapped = 0x40000000;
    private const uint MaxDword = 0xFFFFFFFF;

    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;

    private NativeSerialPort(SafeFileHandle handle)
    {
        _handle = handle;
        // Serial telemetry is latency-sensitive. A large FileStream buffer can batch
        // MAVLink frames until kilobytes have accumulated, making a high-rate stream
        // look like a ~1 Hz UI update. A one-byte FileStream buffer disables that
        // extra user-space batching; MavlinkConnection controls the read chunk size.
        _stream = new FileStream(handle, FileAccess.ReadWrite, 1, isAsync: true);
    }

    public Stream BaseStream => _stream;

    public static NativeSerialPort Open(string portName, int baudRate)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Serial COM ports are currently supported on Windows only. Use udp:<port> on other platforms.");
        if (string.IsNullOrWhiteSpace(portName))
            throw new ArgumentException("A COM port name is required.", nameof(portName));
        if (baudRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(baudRate));

        var path = portName.StartsWith(@"\\.\", StringComparison.Ordinal)
            ? portName
            : @"\\.\" + portName;

        var handle = CreateFileW(
            path,
            GenericRead | GenericWrite,
            0,
            IntPtr.Zero,
            OpenExisting,
            FileAttributeNormal | FileFlagOverlapped,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new IOException($"Could not open serial port {portName}: {new Win32Exception(error).Message}", new Win32Exception(error));
        }

        try
        {
            var dcb = new Dcb { DCBlength = (uint)Marshal.SizeOf<Dcb>() };
            if (!GetCommState(handle, ref dcb))
                ThrowLastWin32($"Could not read serial settings for {portName}");

            dcb.BaudRate = checked((uint)baudRate);
            dcb.Flags = 0x00000001; // fBinary=1, no parity/flow control, DTR/RTS disabled.
            dcb.ByteSize = 8;
            dcb.Parity = 0;         // NOPARITY
            dcb.StopBits = 0;       // ONESTOPBIT

            if (!SetCommState(handle, ref dcb))
                ThrowLastWin32($"Could not configure serial port {portName}");

            var timeouts = new CommTimeouts
            {
                ReadIntervalTimeout = MaxDword,
                ReadTotalTimeoutMultiplier = 0,
                ReadTotalTimeoutConstant = 1000,
                WriteTotalTimeoutMultiplier = 0,
                WriteTotalTimeoutConstant = 1000
            };
            if (!SetCommTimeouts(handle, ref timeouts))
                ThrowLastWin32($"Could not configure timeouts for {portName}");

            _ = SetupComm(handle, 4096, 4096);
            _ = PurgeComm(handle, 0x0008 | 0x0004); // PURGE_RXCLEAR | PURGE_TXCLEAR

            return new NativeSerialPort(handle);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public static string[] GetPortNames()
    {
        if (!OperatingSystem.IsWindows())
            return Array.Empty<string>();

        // QueryDosDevice returns a MULTI_SZ containing all DOS device names.
        var capacity = 32 * 1024;
        while (capacity <= 1024 * 1024)
        {
            var buffer = new char[capacity];
            var length = QueryDosDeviceW(null, buffer, buffer.Length);
            if (length != 0)
            {
                var ports = new List<string>();
                var start = 0;
                for (var i = 0; i < length; i++)
                {
                    if (buffer[i] != '\0')
                        continue;

                    if (i > start)
                    {
                        var name = new string(buffer, start, i - start);
                        if (name.Length > 3 && name.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
                            && int.TryParse(name.AsSpan(3), out _))
                            ports.Add(name);
                    }
                    start = i + 1;
                }

                return ports
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(static name => ParseComNumber(name))
                    .ThenBy(static name => name, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }

            var error = Marshal.GetLastWin32Error();
            if (error != 122) // ERROR_INSUFFICIENT_BUFFER
                return Array.Empty<string>();
            capacity *= 2;
        }

        return Array.Empty<string>();
    }

    private static int ParseComNumber(string name) =>
        int.TryParse(name.AsSpan(3), out var number) ? number : int.MaxValue;

    private static void ThrowLastWin32(string message)
    {
        var error = Marshal.GetLastWin32Error();
        throw new IOException($"{message}: {new Win32Exception(error).Message}", new Win32Exception(error));
    }

    public void Dispose()
    {
        _stream.Dispose();
        // FileStream owns and closes _handle. SafeFileHandle.Dispose is idempotent and makes
        // the ownership explicit if construction ever changes.
        _handle.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Dcb
    {
        public uint DCBlength;
        public uint BaudRate;
        public uint Flags;
        public ushort wReserved;
        public ushort XonLim;
        public ushort XoffLim;
        public byte ByteSize;
        public byte Parity;
        public byte StopBits;
        public sbyte XonChar;
        public sbyte XoffChar;
        public sbyte ErrorChar;
        public sbyte EofChar;
        public sbyte EvtChar;
        public ushort wReserved1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CommTimeouts
    {
        public uint ReadIntervalTimeout;
        public uint ReadTotalTimeoutMultiplier;
        public uint ReadTotalTimeoutConstant;
        public uint WriteTotalTimeoutMultiplier;
        public uint WriteTotalTimeoutConstant;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCommState(SafeFileHandle hFile, ref Dcb lpDcb);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCommState(SafeFileHandle hFile, ref Dcb lpDcb);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCommTimeouts(SafeFileHandle hFile, ref CommTimeouts lpCommTimeouts);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupComm(SafeFileHandle hFile, uint dwInQueue, uint dwOutQueue);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PurgeComm(SafeFileHandle hFile, uint dwFlags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint QueryDosDeviceW(string? lpDeviceName, [Out] char[] lpTargetPath, int ucchMax);
}
