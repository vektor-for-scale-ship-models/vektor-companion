using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Vektor.Desktop.Services.Firmware;

internal sealed record WindowsDfuDevice(string Path)
{
    public string Label => Path.Split('#').ElementAtOrDefault(2) ?? Path;
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsDfu : IDfuTransport, IDisposable
{
    private const string HardwareId = @"USB\VID_0483&PID_DF11";
    private const string InterfaceGuid = "{538e3d60-7d5d-4c33-ace4-dd40bbc1c07a}";
    private readonly SafeFileHandle _file;
    private readonly WinUsbHandle _usb;
    private readonly byte _interfaceNumber;

    internal static (WindowsDfuDevice[] Devices, int Detected) Discover()
    {
        const uint present = 0x100;
        const uint enumerator = 1;
        var ids = ReadMultiString(
                (out uint length) => CM_Get_Device_ID_List_SizeW(out length, "USB", present | enumerator),
                (buffer, length) => CM_Get_Device_ID_ListW("USB", buffer, length, present | enumerator))
            .Where(id => id.StartsWith(HardwareId + "\\", StringComparison.OrdinalIgnoreCase)).ToArray();

        var paths = new Dictionary<string, WindowsDfuDevice>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in ids)
        {
            var guids = new HashSet<Guid> { Guid.Parse(InterfaceGuid) };
            using var deviceKey = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{id}");
            if (!string.Equals(deviceKey?.GetValue("Service") as string, "WinUSB", StringComparison.OrdinalIgnoreCase))
                continue;
            using var key = deviceKey!.OpenSubKey("Device Parameters");
            if (key?.GetValue("DeviceInterfaceGUIDs") is string[] registered)
            {
                foreach (var value in registered)
                    if (Guid.TryParse(value, out var guid)) guids.Add(guid);
            }
            foreach (var guid in guids)
            {
                var interfaceClass = guid;
                var matches = ReadMultiString(
                    (out uint length) => CM_Get_Device_Interface_List_SizeW(out length, ref interfaceClass, id, 0),
                    (buffer, length) => CM_Get_Device_Interface_ListW(ref interfaceClass, id, buffer, length, 0));
                if (matches.Length == 0) continue;
                paths[id] = new WindowsDfuDevice(matches[0]);
                break;
            }
        }
        return (paths.Values.OrderBy(device => device.Label, StringComparer.OrdinalIgnoreCase).ToArray(), ids.Length);
    }

    internal WindowsDfu(WindowsDfuDevice device)
    {
        _file = CreateFileW(device.Path, 0xc0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
        if (_file.IsInvalid)
        {
            var error = LastError("Could not open the STM32 DFU device");
            _file.Dispose();
            throw error;
        }
        try
        {
            if (!WinUsb_Initialize(_file, out _usb))
                throw LastError("Could not initialize the STM32 WinUSB driver");
            var (interfaceNumber, alternates) = ReadDfuInterface();
            _interfaceNumber = interfaceNumber;
            Alternates = alternates;
        }
        catch
        {
            _usb?.Dispose();
            _file.Dispose();
            throw;
        }
    }

    public IReadOnlyList<DfuAlternate> Alternates { get; }

    private (byte InterfaceNumber, DfuAlternate[] Alternates) ReadDfuInterface()
    {
        var header = Descriptor(2, 0, 0, 9);
        if (header.Length != 9 || header[1] != 2)
            throw BadDescriptor();
        var length = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(2));
        if (length < 9 || length > 4096) throw BadDescriptor();
        var configuration = Descriptor(2, 0, 0, length);
        if (configuration.Length != length) throw BadDescriptor();

        var interfaces = new List<(byte Alternate, byte StringIndex)>();
        byte? interfaceNumber = null;
        var isDfu = false;
        var transferSize = 0;
        for (var offset = 0; offset < configuration.Length;)
        {
            var size = configuration[offset];
            if (size < 2 || offset + size > configuration.Length) throw BadDescriptor();
            var data = configuration.AsSpan(offset, size);
            if (data[1] == 4 && size >= 9)
            {
                isDfu = data[5] == 0xfe && data[6] == 1 && data[7] == 2;
                if (isDfu)
                {
                    if (interfaceNumber is not null && interfaceNumber != data[2]) throw BadDescriptor();
                    interfaceNumber = data[2];
                    interfaces.Add((data[3], data[8]));
                }
            }
            else if (isDfu && data[1] == 0x21 && size >= 9)
            {
                if ((data[2] & 3) != 3 || BinaryPrimitives.ReadUInt16LittleEndian(data[7..]) != 0x011a)
                    throw BadDescriptor();
                var sizeInBytes = BinaryPrimitives.ReadUInt16LittleEndian(data[5..]);
                if (transferSize != 0 && transferSize != sizeInBytes) throw BadDescriptor();
                transferSize = sizeInBytes;
            }
            offset += size;
        }

        if (interfaceNumber is null || transferSize == 0) throw BadDescriptor();
        var languages = Descriptor(3, 0, 0, 255);
        if (languages.Length < 4 || languages[1] != 3) throw BadDescriptor();
        var language = BinaryPrimitives.ReadUInt16LittleEndian(languages.AsSpan(2));
        var alternates = interfaces.Where(entry => entry.StringIndex != 0).Select(entry =>
        {
            var descriptor = Descriptor(3, entry.StringIndex, language, 255);
            if (descriptor.Length < 2 || descriptor[1] != 3 || descriptor[0] != descriptor.Length ||
                descriptor.Length % 2 != 0)
                throw BadDescriptor();
            return new DfuAlternate(entry.Alternate, Encoding.Unicode.GetString(descriptor, 2, descriptor.Length - 2),
                transferSize);
        }).ToArray();
        return (interfaceNumber.Value, alternates);
    }

    public void SelectAlternate(byte alternate)
    {
        if (!WinUsb_SetCurrentAlternateSetting(_usb, alternate))
            throw LastError("Could not select the STM32 internal flash interface");
    }

    public void Transfer(bool input, byte request, ushort value, byte[] buffer)
    {
        var packet = new SetupPacket(input ? (byte)0xa1 : (byte)0x21, request, value, _interfaceNumber,
            checked((ushort)buffer.Length));
        if (!WinUsb_ControlTransfer(_usb, packet, buffer, (uint)buffer.Length, out var transferred, IntPtr.Zero))
            throw LastError($"USB DFU request {request} failed");
        if (transferred != buffer.Length)
            throw new IOException($"USB DFU request {request} transferred {transferred} of {buffer.Length} bytes.");
    }

    public void Dispose()
    {
        _usb.Dispose();
        _file.Dispose();
    }

    private byte[] Descriptor(byte type, byte index, ushort language, int length)
    {
        var buffer = new byte[length];
        if (!WinUsb_GetDescriptor(_usb, type, index, language, buffer, (uint)length, out var transferred))
            throw LastError($"Could not read USB descriptor {type}");
        return buffer[..checked((int)transferred)];
    }

    private static IOException LastError(string operation)
    {
        var error = new Win32Exception(Marshal.GetLastWin32Error());
        return new IOException($"{operation}. {error.Message}", error);
    }

    private static InvalidDataException BadDescriptor() =>
        new("The device does not expose a compatible STM32 DfuSe USB interface.");

    private delegate uint GetListLength(out uint length);
    private delegate uint GetList(char[] buffer, uint length);

    private static string[] ReadMultiString(GetListLength getLength, GetList getList)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var result = getLength(out var length);
            if (result != 0) throw new IOException($"Windows USB discovery returned 0x{result:X}.");
            if (length <= 1) return [];
            var buffer = new char[length];
            result = getList(buffer, length);
            if (result == 0) return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (result != 0x1a) throw new IOException($"Windows USB discovery returned 0x{result:X}.");
        }
        throw new IOException("USB devices changed during discovery. Try again.");
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private readonly record struct SetupPacket(byte RequestType, byte Request, ushort Value, ushort Index, ushort Length);

    private sealed class WinUsbHandle() : SafeHandleZeroOrMinusOneIsInvalid(true)
    {
        protected override bool ReleaseHandle() => WinUsb_Free(handle);
    }

    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, uint length, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid guid, string device, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_Interface_ListW(ref Guid guid, string device, [Out] char[] buffer, uint length, uint flags);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security,
        uint disposition, uint flags, IntPtr template);
    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_Initialize(SafeFileHandle device, out WinUsbHandle usb);
    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_GetDescriptor(WinUsbHandle usb, byte type, byte index, ushort language,
        [Out] byte[] buffer, uint length, out uint transferred);
    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_SetCurrentAlternateSetting(WinUsbHandle usb, byte alternate);
    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_ControlTransfer(WinUsbHandle usb, SetupPacket packet,
        [In, Out] byte[] buffer, uint length, out uint transferred, IntPtr overlapped);
    [DllImport("winusb.dll")]
    private static extern bool WinUsb_Free(IntPtr usb);
}
