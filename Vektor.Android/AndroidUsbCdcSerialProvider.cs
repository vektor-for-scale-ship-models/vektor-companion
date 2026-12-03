using System.Buffers;
using System.Buffers.Binary;
using Android.App;
using Android.Content;
using Android.Hardware.Usb;
using Android.OS;
using Vektor.Desktop.Services;

namespace Vektor.Android;

/// <summary>
/// Android USB-host implementation for CDC ACM virtual COM ports. This is the
/// transport exposed by Vektor's native USB serial connection, so MAVLink can
/// use the same byte stream as the Windows COM-port transport.
/// </summary>
internal sealed class AndroidUsbCdcSerialProvider : IPlatformSerialPortProvider, IDisposable
{
    private const string ActionUsbPermission = "com.vektor.gui.USB_PERMISSION";
    private const string ExtraPermissionDeviceId = "com.vektor.gui.USB_PERMISSION_DEVICE_ID";
    private const string EndpointPrefix = "usb-cdc:";

    private readonly Activity _activity;
    private readonly object _permissionGate = new();
    private readonly Dictionary<int, TaskCompletionSource<bool>> _permissionWaiters = new();
    private readonly PermissionReceiver _permissionReceiver;
    private readonly Dictionary<int, HashSet<AndroidUsbCdcStream>> _activeStreams = new();
    private bool _receiverRegistered;
    private bool _disposed;

    public AndroidUsbCdcSerialProvider(Activity activity)
    {
        _activity = activity;
        _permissionReceiver = new PermissionReceiver(this);
    }

    public void StartMonitoring() => EnsurePermissionReceiver();

    private UsbManager Manager =>
        (UsbManager?)_activity.GetSystemService(Context.UsbService)
        ?? throw new PlatformNotSupportedException("Android USB Host service is not available.");

    public IReadOnlyList<SerialEndpointInfo> GetPorts()
    {
        if (_disposed || !_activity.PackageManager.HasSystemFeature("android.hardware.usb.host"))
            return Array.Empty<SerialEndpointInfo>();

        var result = new List<SerialEndpointInfo>();
        foreach (var device in Manager.DeviceList.Values.OrderBy(static device => device.DeviceId))
        {
            var ports = FindCdcPorts(device);
            for (var index = 0; index < ports.Count; index++)
            {
                var port = ports[index];
                var endpoint = $"{EndpointPrefix}{device.DeviceId}:{port.DataInterface.Id}";
                var label = FriendlyDeviceName(device);
                var suffix = ports.Count > 1 ? $" · port {index + 1}" : string.Empty;
                result.Add(new SerialEndpointInfo(
                    endpoint,
                    $"USB · {label} · {device.VendorId:X4}:{device.ProductId:X4}{suffix}"));
            }
        }

        return result;
    }

    public bool CanOpen(string endpoint) =>
        endpoint.StartsWith(EndpointPrefix, StringComparison.OrdinalIgnoreCase);

    public async Task<Stream> OpenAsync(string endpoint, int baudRate, CancellationToken cancellationToken)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(AndroidUsbCdcSerialProvider));
        if (baudRate <= 0) throw new ArgumentOutOfRangeException(nameof(baudRate));
        if (!TryParseEndpoint(endpoint, out var deviceId, out var dataInterfaceId))
            throw new ArgumentException("Invalid Android USB serial endpoint.", nameof(endpoint));

        var device = Manager.DeviceList.Values.FirstOrDefault(candidate => candidate.DeviceId == deviceId)
            ?? throw new IOException("The USB serial device is no longer attached.");
        var port = FindCdcPorts(device).FirstOrDefault(candidate => candidate.DataInterface.Id == dataInterfaceId)
            ?? throw new IOException("The USB device no longer exposes the selected CDC ACM port.");

        await EnsurePermissionAsync(device, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var connection = Manager.OpenDevice(device)
            ?? throw new IOException("Android could not open the USB serial device.");

        try
        {
            if (!connection.ClaimInterface(port.ControlInterface, true))
                throw new IOException("Could not claim the USB CDC control interface.");
            if (!ReferenceEquals(port.ControlInterface, port.DataInterface)
                && !connection.ClaimInterface(port.DataInterface, true))
                throw new IOException("Could not claim the USB CDC data interface.");

            ConfigureCdcAcm(connection, port.ControlInterface, baudRate);
            var stream = new AndroidUsbCdcStream(
                device.DeviceId, connection, port.ControlInterface, port.DataInterface, port.ReadEndpoint, port.WriteEndpoint,
                OnStreamDisposed);
            lock (_permissionGate)
            {
                if (!_activeStreams.TryGetValue(device.DeviceId, out var streams))
                    _activeStreams[device.DeviceId] = streams = new HashSet<AndroidUsbCdcStream>();
                streams.Add(stream);
            }
            return stream;
        }
        catch
        {
            try { connection.ReleaseInterface(port.DataInterface); } catch { }
            try { connection.ReleaseInterface(port.ControlInterface); } catch { }
            connection.Close();
            connection.Dispose();
            throw;
        }
    }

    private async Task EnsurePermissionAsync(UsbDevice device, CancellationToken cancellationToken)
    {
        var manager = Manager;
        if (manager.HasPermission(device)) return;

        EnsurePermissionReceiver();
        TaskCompletionSource<bool> waiter;
        lock (_permissionGate)
        {
            if (!_permissionWaiters.TryGetValue(device.DeviceId, out waiter!))
            {
                waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _permissionWaiters[device.DeviceId] = waiter;

                var intent = new Intent(ActionUsbPermission);
                intent.SetPackage(_activity.PackageName);
                intent.PutExtra(ExtraPermissionDeviceId, device.DeviceId);
                var flags = PendingIntentFlags.UpdateCurrent;
                if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
                    flags |= PendingIntentFlags.Immutable;
                var permissionIntent = PendingIntent.GetBroadcast(_activity, device.DeviceId, intent, flags)
                    ?? throw new InvalidOperationException("Could not create the Android USB permission request.");
                manager.RequestPermission(device, permissionIntent);
                permissionIntent.Dispose();
            }
        }

        try
        {
            var granted = await waiter.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (!granted) throw new UnauthorizedAccessException("USB serial permission was denied.");
        }
        finally
        {
            lock (_permissionGate)
            {
                if (_permissionWaiters.TryGetValue(device.DeviceId, out var current) && ReferenceEquals(current, waiter))
                    _permissionWaiters.Remove(device.DeviceId);
            }
        }
    }

    private void EnsurePermissionReceiver()
    {
        if (_receiverRegistered) return;
        var filter = new IntentFilter(ActionUsbPermission);
        filter.AddAction(UsbManager.ActionUsbDeviceAttached);
        filter.AddAction(UsbManager.ActionUsbDeviceDetached);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
            _activity.RegisterReceiver(_permissionReceiver, filter, ReceiverFlags.NotExported);
        else
#pragma warning disable CA1422
            _activity.RegisterReceiver(_permissionReceiver, filter);
#pragma warning restore CA1422
        _receiverRegistered = true;
    }

    private void OnPermissionResult(Intent intent)
    {
        if (string.Equals(intent.Action, ActionUsbPermission, StringComparison.Ordinal))
        {
            // Immutable pending intents retain our original extras, but Android cannot
            // fill in ExtraPermissionGranted or ExtraDevice. Query the actual grant
            // for the original device instead of treating a missing extra as denial.
            var deviceId = intent.GetIntExtra(ExtraPermissionDeviceId, -1);
            TaskCompletionSource<bool>? waiter;
            lock (_permissionGate) _permissionWaiters.TryGetValue(deviceId, out waiter);
            if (waiter is null) return;

            var manager = Manager;
            var device = manager.DeviceList?.Values.FirstOrDefault(candidate => candidate.DeviceId == deviceId);
            if (device is null)
                waiter.TrySetException(new IOException("The USB serial device was disconnected."));
            else
                waiter.TrySetResult(manager.HasPermission(device));
            return;
        }

        if (string.Equals(intent.Action, UsbManager.ActionUsbDeviceDetached, StringComparison.Ordinal))
        {
#pragma warning disable CA1422
            var device = intent.GetParcelableExtra(UsbManager.ExtraDevice) as UsbDevice;
#pragma warning restore CA1422
            if (device is not null) CloseStreamsForDevice(device.DeviceId);
        }
    }

    private void CloseStreamsForDevice(int deviceId)
    {
        AndroidUsbCdcStream[] streams = Array.Empty<AndroidUsbCdcStream>();
        TaskCompletionSource<bool>? permissionWaiter = null;
        lock (_permissionGate)
        {
            if (_activeStreams.TryGetValue(deviceId, out var active))
            {
                streams = active.ToArray();
                _activeStreams.Remove(deviceId);
            }
            if (_permissionWaiters.Remove(deviceId, out var waiter)) permissionWaiter = waiter;
        }
        permissionWaiter?.TrySetException(new IOException("The USB serial device was disconnected."));
        foreach (var stream in streams) stream.Dispose();
    }

    private void OnStreamDisposed(AndroidUsbCdcStream stream)
    {
        lock (_permissionGate)
        {
            if (!_activeStreams.TryGetValue(stream.DeviceId, out var streams)) return;
            streams.Remove(stream);
            if (streams.Count == 0) _activeStreams.Remove(stream.DeviceId);
        }
    }

    private static void ConfigureCdcAcm(UsbDeviceConnection connection, UsbInterface controlInterface, int baudRate)
    {
        // USB CDC ACM SET_LINE_CODING: DWORD baud, 1 stop bit, no parity, 8 data bits.
        var lineCoding = new byte[7];
        BinaryPrimitives.WriteUInt32LittleEndian(lineCoding.AsSpan(0, 4), checked((uint)baudRate));
        lineCoding[4] = 0;
        lineCoding[5] = 0;
        lineCoding[6] = 8;

        var requestType = (UsbAddressing)0x21; // host-to-device | class | interface
        var lineResult = connection.ControlTransfer(requestType, 0x20, 0, controlInterface.Id, lineCoding, lineCoding.Length, 1000);
        if (lineResult < 0)
            throw new IOException("USB CDC device rejected the serial line configuration.");

        // Assert DTR + RTS. Native USB virtual COM implementations commonly use DTR as
        // the signal that the host is ready to receive the stream.
        var controlResult = connection.ControlTransfer(requestType, 0x22, 0x0003, controlInterface.Id, Array.Empty<byte>(), 0, 1000);
        if (controlResult < 0)
            throw new IOException("USB CDC device rejected DTR/RTS activation.");
    }

    private static List<CdcPort> FindCdcPorts(UsbDevice device)
    {
        var controls = new List<UsbInterface>();
        var dataInterfaces = new List<UsbInterface>();
        for (var i = 0; i < device.InterfaceCount; i++)
        {
            var usbInterface = device.GetInterface(i);
            if (usbInterface.InterfaceClass == UsbClass.Comm && (int)usbInterface.InterfaceSubclass == 2)
                controls.Add(usbInterface);
            else if (usbInterface.InterfaceClass == UsbClass.CdcData)
                dataInterfaces.Add(usbInterface);
        }

        var result = new List<CdcPort>();
        var usedDataIds = new HashSet<int>();
        foreach (var control in controls)
        {
            // CDC ACM descriptors normally place the corresponding data interface directly
            // after the control interface. Prefer that pairing, then fall back to the first
            // unused CDC data interface that actually exposes bulk IN/OUT endpoints.
            var orderedData = dataInterfaces
                .Where(candidate => !usedDataIds.Contains(candidate.Id))
                .OrderBy(candidate => candidate.Id == control.Id + 1 ? 0 : 1)
                .ThenBy(candidate => Math.Abs(candidate.Id - control.Id));

            foreach (var data in orderedData)
            {
                if (!TryGetBulkEndpoints(data, out var read, out var write)) continue;
                usedDataIds.Add(data.Id);
                result.Add(new CdcPort(control, data, read, write));
                break;
            }
        }
        return result;
    }

    private static bool TryGetBulkEndpoints(UsbInterface dataInterface, out UsbEndpoint read, out UsbEndpoint write)
    {
        read = null!;
        write = null!;
        for (var i = 0; i < dataInterface.EndpointCount; i++)
        {
            var endpoint = dataInterface.GetEndpoint(i);
            if (endpoint.Type != UsbAddressing.XferBulk) continue;
            if (endpoint.Direction == UsbAddressing.In) read = endpoint;
            else if (endpoint.Direction == UsbAddressing.Out) write = endpoint;
        }
        return read is not null && write is not null;
    }

    private static string FriendlyDeviceName(UsbDevice device)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(device.ProductName)) return device.ProductName!;
            if (!string.IsNullOrWhiteSpace(device.ManufacturerName)) return device.ManufacturerName!;
        }
        catch (Java.Lang.SecurityException)
        {
            // Some Android versions hide string descriptors before USB permission is granted.
        }
        return $"CDC serial #{device.DeviceId}";
    }

    private static bool TryParseEndpoint(string endpoint, out int deviceId, out int dataInterfaceId)
    {
        deviceId = 0;
        dataInterfaceId = 0;
        if (!endpoint.StartsWith(EndpointPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        var parts = endpoint[EndpointPrefix.Length..].Split(':');
        return parts.Length == 2
            && int.TryParse(parts[0], out deviceId)
            && int.TryParse(parts[1], out dataInterfaceId);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        AndroidUsbCdcStream[] activeStreams;
        lock (_permissionGate) activeStreams = _activeStreams.Values.SelectMany(static streams => streams).ToArray();
        foreach (var stream in activeStreams) stream.Dispose();

        if (_receiverRegistered)
        {
            try { _activity.UnregisterReceiver(_permissionReceiver); } catch { }
            _receiverRegistered = false;
        }
        lock (_permissionGate)
        {
            foreach (var waiter in _permissionWaiters.Values)
                waiter.TrySetException(new ObjectDisposedException(nameof(AndroidUsbCdcSerialProvider)));
            _permissionWaiters.Clear();
            _activeStreams.Clear();
        }
        _permissionReceiver.Dispose();
    }

    private sealed record CdcPort(
        UsbInterface ControlInterface,
        UsbInterface DataInterface,
        UsbEndpoint ReadEndpoint,
        UsbEndpoint WriteEndpoint);

    private sealed class PermissionReceiver : BroadcastReceiver
    {
        private readonly AndroidUsbCdcSerialProvider _owner;

        public PermissionReceiver(AndroidUsbCdcSerialProvider owner) => _owner = owner;

        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent is not null) _owner.OnPermissionResult(intent);
        }
    }

    private sealed class AndroidUsbCdcStream : Stream
    {
        private readonly int _deviceId;
        private readonly UsbDeviceConnection _connection;
        private readonly UsbInterface _controlInterface;
        private readonly UsbInterface _dataInterface;
        private readonly UsbEndpoint _readEndpoint;
        private readonly UsbEndpoint _writeEndpoint;
        private readonly Action<AndroidUsbCdcStream> _disposedCallback;
        private int _disposed;

        public AndroidUsbCdcStream(
            int deviceId,
            UsbDeviceConnection connection,
            UsbInterface controlInterface,
            UsbInterface dataInterface,
            UsbEndpoint readEndpoint,
            UsbEndpoint writeEndpoint,
            Action<AndroidUsbCdcStream> disposedCallback)
        {
            _deviceId = deviceId;
            _connection = connection;
            _controlInterface = controlInterface;
            _dataInterface = dataInterface;
            _readEndpoint = readEndpoint;
            _writeEndpoint = writeEndpoint;
            _disposedCallback = disposedCallback;
        }

        public int DeviceId => _deviceId;

        public override bool CanRead => Volatile.Read(ref _disposed) == 0;
        public override bool CanSeek => false;
        public override bool CanWrite => Volatile.Read(ref _disposed) == 0;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override int Read(byte[] buffer, int offset, int count) => ReadCore(buffer, offset, count);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return ReadCore(buffer, offset, count, cancellationToken);
            }, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (System.Runtime.InteropServices.MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer, out var segment)
                && segment.Array is { } array)
                return new ValueTask<int>(ReadAsync(array, segment.Offset, segment.Count, cancellationToken));

            return ReadMemoryAsync(buffer, cancellationToken);
        }

        private async ValueTask<int> ReadMemoryAsync(Memory<byte> destination, CancellationToken cancellationToken)
        {
            var rented = ArrayPool<byte>.Shared.Rent(destination.Length);
            try
            {
                var count = await ReadAsync(rented, 0, destination.Length, cancellationToken).ConfigureAwait(false);
                rented.AsMemory(0, count).CopyTo(destination);
                return count;
            }
            finally { ArrayPool<byte>.Shared.Return(rented); }
        }

        private int ReadCore(byte[] buffer, int offset, int count, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            if (count == 0) return 0;

            // Android bulkTransfer returns a negative value for both timeout and transport
            // failure. Use short timeouts as a cancellation poll; physical detach is handled
            // by the USB detach receiver, which disposes this stream and makes the next poll
            // throw ObjectDisposedException into MavlinkConnection's normal transport-ended path.
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();
                var result = _connection.BulkTransfer(_readEndpoint, buffer, offset, count, 250);
                if (result >= 0) return result;
            }
        }

        public override void Write(byte[] buffer, int offset, int count) => WriteCore(buffer, offset, count);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                WriteCore(buffer, offset, count);
            }, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (System.Runtime.InteropServices.MemoryMarshal.TryGetArray(buffer, out var segment)
                && segment.Array is { } array)
                return new ValueTask(WriteAsync(array, segment.Offset, segment.Count, cancellationToken));

            return WriteMemoryAsync(buffer, cancellationToken);
        }

        private async ValueTask WriteMemoryAsync(ReadOnlyMemory<byte> source, CancellationToken cancellationToken)
        {
            var rented = ArrayPool<byte>.Shared.Rent(source.Length);
            try
            {
                source.CopyTo(rented.AsMemory(0, source.Length));
                await WriteAsync(rented, 0, source.Length, cancellationToken).ConfigureAwait(false);
            }
            finally { ArrayPool<byte>.Shared.Return(rented); }
        }

        private void WriteCore(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            var written = 0;
            while (written < count)
            {
                var result = _connection.BulkTransfer(_writeEndpoint, buffer, offset + written, count - written, 1000);
                if (result <= 0)
                {
                    ThrowIfDisposed();
                    throw new IOException("USB serial write failed. The device may have been disconnected.");
                }
                written += result;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            if (disposing)
            {
                try { _connection.ReleaseInterface(_dataInterface); } catch { }
                if (!ReferenceEquals(_controlInterface, _dataInterface))
                {
                    try { _connection.ReleaseInterface(_controlInterface); } catch { }
                }
                try { _connection.Close(); } catch { }
                _connection.Dispose();
                _disposedCallback(this);
            }
            base.Dispose(disposing);
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(AndroidUsbCdcStream));
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
