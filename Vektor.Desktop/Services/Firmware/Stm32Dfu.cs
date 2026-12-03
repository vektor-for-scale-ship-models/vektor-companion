using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Vektor.Desktop.Services.Firmware;

internal sealed record DfuAlternate(byte Number, string Description, int TransferSize);

internal interface IDfuTransport
{
    IReadOnlyList<DfuAlternate> Alternates { get; }
    void SelectAlternate(byte alternate);
    void Transfer(bool input, byte request, ushort value, byte[] buffer);
}

internal enum DfuPhase { Erase, Write, Verify }
internal sealed record DfuProgress(DfuPhase Phase, int Percent);

internal sealed class Stm32Dfu(IDfuTransport device)
{
    private const byte Download = 1, Upload = 2, GetStatus = 3, ClearStatus = 4, Abort = 6;
    private const byte Idle = 2, DownloadIdle = 5, UploadIdle = 9, Error = 10;

    internal void Flash(DfuFirmwareImage image, IProgress<DfuProgress>? progress)
    {
        var targets = FindFlashTargets(image.Layout);
        var sectors = image.Sectors.ToList();
        // An application at an offset cannot boot on an erased controller. Install the
        // combined image's validated bootloader only if its entire region is blank.
        // Existing bootloaders and F405 parameter sectors remain untouched.
        if (IsBootloaderBlank(image.Layout, targets))
        {
            if (image.BootloaderSectors.Count == 0)
                throw new InvalidDataException("The controller has no bootloader. Select a combined firmware HEX file containing the matching bootloader (_with_bl.hex).");
            sectors.AddRange(image.BootloaderSectors);
        }
        // Confirm that each interface is readable before issuing the first erase.
        foreach (var group in sectors.GroupBy(sector => targets[sector.Address]))
        {
            Prepare(group.Key);
            BeginRead(group.First().Address);
            device.Transfer(true, Upload, 2, new byte[group.Key.TransferSize]);
            ReturnToIdle();
        }

        var count = sectors.Count;
        var completed = 0;
        progress?.Report(new(DfuPhase.Erase, 0));
        foreach (var sector in sectors)
        {
            Prepare(targets[sector.Address]);
            Command(0x41, sector.Address);
            progress?.Report(new(DfuPhase.Erase, ++completed * 100 / count));
        }

        completed = 0;
        progress?.Report(new(DfuPhase.Write, 0));
        foreach (var sector in sectors)
        {
            var target = targets[sector.Address];
            Prepare(target);
            var buffer = new byte[target.TransferSize];
            Command(0x21, sector.Address);
            for (var offset = 0; offset < sector.Bytes.Length; offset += buffer.Length)
            {
                sector.Bytes.AsSpan(offset, buffer.Length).CopyTo(buffer);
                if (buffer.AsSpan().IndexOfAnyExcept((byte)0xff) < 0) continue;
                SendDownload((ushort)(2 + offset / buffer.Length), buffer);
            }
            progress?.Report(new(DfuPhase.Write, ++completed * 100 / count));
        }

        completed = 0;
        progress?.Report(new(DfuPhase.Verify, 0));
        foreach (var sector in sectors)
        {
            var target = targets[sector.Address];
            Prepare(target);
            var buffer = new byte[target.TransferSize];
            BeginRead(sector.Address);
            for (var offset = 0; offset < sector.Bytes.Length; offset += buffer.Length)
            {
                var address = sector.Address + (uint)offset;
                device.Transfer(true, Upload, (ushort)(2 + offset / buffer.Length), buffer);
                if (!buffer.AsSpan().SequenceEqual(sector.Bytes.AsSpan(offset, buffer.Length)))
                    throw new IOException($"Flash readback differs at 0x{address:X8}.");
            }
            ReturnToIdle();
            progress?.Report(new(DfuPhase.Verify, ++completed * 100 / count));
        }
    }

    private bool IsBootloaderBlank(DfuFlashLayout layout, Dictionary<uint, DfuAlternate> targets)
    {
        foreach (var sector in layout.Sectors.Where(sector => sector.Address < layout.BootloaderEnd))
        {
            var target = targets[sector.Address];
            Prepare(target);
            BeginRead(sector.Address);
            var buffer = new byte[target.TransferSize];
            for (var offset = 0; offset < sector.Size; offset += buffer.Length)
            {
                device.Transfer(true, Upload, (ushort)(2 + offset / buffer.Length), buffer);
                if (buffer.AsSpan().IndexOfAnyExcept((byte)0xff) >= 0)
                {
                    ReturnToIdle();
                    return false;
                }
            }
            ReturnToIdle();
        }
        return true;
    }

    private Dictionary<uint, DfuAlternate> FindFlashTargets(DfuFlashLayout layout)
    {
        var targets = new Dictionary<uint, DfuAlternate>();
        var expected = layout.Sectors.ToDictionary(sector => sector.Address, sector => sector.Size);
        foreach (var alternate in device.Alternates)
        {
            var fields = alternate.Description.Split('/', StringSplitOptions.TrimEntries);
            if (!fields[0].Equals("@Internal Flash", StringComparison.OrdinalIgnoreCase) ||
                fields.Length < 3 || fields.Length % 2 == 0 ||
                alternate.TransferSize is < 32 or > 4096 ||
                alternate.TransferSize % 32 != 0)
                continue;

            for (var index = 1; index < fields.Length; index += 2)
            {
                if (!fields[index].StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
                    !uint.TryParse(fields[index].AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address))
                    throw UnsupportedLayout(layout);
                foreach (var region in fields[index + 1].Split(',', StringSplitOptions.TrimEntries))
                {
                    var match = Regex.Match(region, @"\A([0-9]{1,3})\s*\*\s*([0-9]{1,3})\s*[Kk]([a-gA-G])\z");
                    if (!match.Success || !uint.TryParse(match.Groups[1].Value, out var pages) || pages is 0 or > 16 ||
                        !int.TryParse(match.Groups[2].Value, out var sizeKiB) || sizeKiB is 0 or > 128)
                        throw UnsupportedLayout(layout);
                    var size = sizeKiB * 1024;
                    var writable = match.Groups[3].Value.Equals("g", StringComparison.OrdinalIgnoreCase);
                    for (var page = 0; page < pages; page++, address += (uint)size)
                    {
                        if (!expected.TryGetValue(address, out var expectedSize) || size != expectedSize ||
                            size % alternate.TransferSize != 0 || !writable || !targets.TryAdd(address, alternate))
                            throw UnsupportedLayout(layout);
                    }
                }
            }
        }

        // The layout is a compatibility check, not an identifier for the PCB.
        foreach (var sector in layout.Sectors)
        {
            if (!targets.ContainsKey(sector.Address)) throw UnsupportedLayout(layout);
        }
        return targets;
    }

    private static InvalidDataException UnsupportedLayout(DfuFlashLayout layout) =>
        new($"The DFU device's flash layout does not match the firmware's {layout.Name} memory layout.");

    private void Prepare(DfuAlternate alternate)
    {
        ReturnToIdle();
        device.SelectAlternate(alternate.Number);
        ReturnToIdle();
    }

    private void BeginRead(uint address)
    {
        Command(0x21, address);
        ReturnToIdle();
    }

    private void Command(byte command, uint address)
    {
        var data = new byte[5];
        data[0] = command;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(1), address);
        SendDownload(0, data);
    }

    private void SendDownload(ushort block, byte[] data)
    {
        device.Transfer(false, Download, block, data);
        var timeout = Stopwatch.StartNew();
        var status = new byte[6];
        while (true)
        {
            device.Transfer(true, GetStatus, 0, status);
            CheckStatus(status);
            if (status[4] == DownloadIdle) return;
            if (status[4] is not (3 or 4))
                throw new IOException($"Unexpected DFU state {status[4]} after download.");
            var delay = status[1] | (status[2] << 8) | (status[3] << 16);
            if (timeout.ElapsedMilliseconds + delay > 30_000)
                throw new IOException("The DFU device timed out while programming flash.");
            Thread.Sleep(Math.Max(1, delay));
        }
    }

    private void ReturnToIdle()
    {
        var status = new byte[6];
        device.Transfer(true, GetStatus, 0, status);
        if (status[4] == Error)
            device.Transfer(false, ClearStatus, 0, []);
        else if (status[4] is DownloadIdle or UploadIdle)
            device.Transfer(false, Abort, 0, []);
        else
            CheckStatus(status);

        device.Transfer(true, GetStatus, 0, status);
        CheckStatus(status);
        if (status[4] != Idle) throw new IOException($"Could not return the DFU device to idle (state {status[4]}).");
    }

    private static void CheckStatus(byte[] status)
    {
        if (status[0] != 0 || status[4] == Error)
            throw new IOException($"The DFU device reported status 0x{status[0]:X2}, state {status[4]}.");
    }
}
