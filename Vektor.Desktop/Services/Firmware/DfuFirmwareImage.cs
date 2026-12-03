using System.Buffers.Binary;

namespace Vektor.Desktop.Services.Firmware;

internal sealed class DfuFirmwareImage
{
    internal const int MaxHexCharacters = 8 * 1024 * 1024;

    internal sealed record Sector(uint Address, byte[] Bytes);

    private DfuFirmwareImage(DfuFlashLayout layout, IReadOnlyList<Sector> sectors, IReadOnlyList<Sector> bootloaderSectors)
    {
        Layout = layout;
        Sectors = sectors;
        BootloaderSectors = bootloaderSectors;
    }
    internal DfuFlashLayout Layout { get; }
    internal IReadOnlyList<Sector> Sectors { get; }
    internal IReadOnlyList<Sector> BootloaderSectors { get; }

    internal static DfuFirmwareImage ReadHex(TextReader reader)
    {
        var image = new byte[DfuFlashLayout.MaxFlashSize];
        Array.Fill(image, (byte)0xff);
        var written = new System.Collections.BitArray(image.Length);
        var lineNumber = 0;
        var characters = 0;
        uint addressBase = 0;
        var ended = false;
        while (reader.ReadLine() is { } raw)
        {
            lineNumber++;
            characters += raw.Length + 1;
            if (characters > MaxHexCharacters)
                throw new InvalidDataException("Firmware file is too large.");
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (ended || line.Length is < 11 or > 521 || line[0] != ':' || line.Length % 2 == 0)
                throw BadRecord(lineNumber);

            byte[] record;
            try { record = Convert.FromHexString(line[1..]); }
            catch (FormatException) { throw BadRecord(lineNumber); }
            var count = record[0];
            if (record.Length != count + 5 || (record.Sum(value => (int)value) & 0xff) != 0)
                throw BadRecord(lineNumber);
            var offset = BinaryPrimitives.ReadUInt16BigEndian(record.AsSpan(1));
            switch (record[3])
            {
                case 0 when count > 0 && offset + count <= 0x10000:
                    var address = (ulong)addressBase + offset;
                    if (address < DfuFlashLayout.FlashStart || address + count > DfuFlashLayout.FlashStart + (ulong)image.Length)
                        throw new InvalidDataException($"Address 0x{address:X8} is outside the supported application area.");
                    for (var index = 0; index < count; index++)
                    {
                        var position = (int)(address - DfuFlashLayout.FlashStart) + index;
                        if (written[position]) throw BadRecord(lineNumber);
                        written[position] = true;
                        image[position] = record[4 + index];
                    }
                    break;
                case 1 when count == 0 && offset == 0:
                    ended = true;
                    break;
                case 2 when count == 2 && offset == 0:
                    addressBase = (uint)BinaryPrimitives.ReadUInt16BigEndian(record.AsSpan(4)) << 4;
                    break;
                case 4 when count == 2 && offset == 0:
                    addressBase = (uint)BinaryPrimitives.ReadUInt16BigEndian(record.AsSpan(4)) << 16;
                    break;
                case 3 or 5 when count == 4 && offset == 0:
                    // Execution-start records do not supply flash data.
                    break;
                default:
                    throw BadRecord(lineNumber);
            }
        }

        if (!ended)
            throw new InvalidDataException("The firmware must contain an application vector table and an end-of-file record.");
        var candidates = DfuFlashLayout.Supported.Where(layout => HasValidVectors(layout, image, written)).ToArray();
        if (candidates.Length != 1)
            throw new InvalidDataException("The firmware's application vector table is invalid or incompatible with the supported memory layout.");
        var layout = candidates[0];
        for (var index = (int)(layout.ApplicationEnd - DfuFlashLayout.FlashStart); index < image.Length; index++)
        {
            if (written[index])
                throw new InvalidDataException($"Address 0x{DfuFlashLayout.FlashStart + index:X8} is outside the supported application area.");
        }

        var sectors = new List<Sector>();
        foreach (var sector in layout.Sectors)
        {
            // Keep application writes separate from optional blank-controller bootloader recovery.
            if (sector.Address < layout.ApplicationStart || sector.Address >= layout.ApplicationEnd) continue;
            var offset = (int)(sector.Address - DfuFlashLayout.FlashStart);
            if (Enumerable.Range(offset, sector.Size).Any(index => written[index]))
                sectors.Add(new Sector(sector.Address, image.AsSpan(offset, sector.Size).ToArray()));
        }
        var bootloaderSectors = new List<Sector>();
        if (HasValidVectors(layout, image, written, DfuFlashLayout.FlashStart, layout.BootloaderEnd))
        {
            foreach (var sector in layout.Sectors.Where(sector => sector.Address < layout.BootloaderEnd))
            {
                var offset = (int)(sector.Address - DfuFlashLayout.FlashStart);
                bootloaderSectors.Add(new Sector(sector.Address, image.AsSpan(offset, sector.Size).ToArray()));
            }
        }
        return new DfuFirmwareImage(layout, sectors, bootloaderSectors);
    }

    private static bool HasValidVectors(DfuFlashLayout layout, byte[] image, System.Collections.BitArray written)
        => HasValidVectors(layout, image, written, layout.ApplicationStart, layout.ApplicationEnd);

    private static bool HasValidVectors(DfuFlashLayout layout, byte[] image, System.Collections.BitArray written,
        uint start, uint end)
    {
        var offset = (int)(start - DfuFlashLayout.FlashStart);
        if (Enumerable.Range(offset, 8).Any(index => !written[index])) return false;
        var stackPointer = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(offset));
        var resetVector = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(offset + 4));
        return (stackPointer & 7) == 0 && layout.IsRamStackPointer(stackPointer) &&
            (resetVector & 1) != 0 && resetVector >= start && resetVector < end &&
            written[(int)((resetVector & ~1u) - DfuFlashLayout.FlashStart)];
    }

    private static InvalidDataException BadRecord(int lineNumber) =>
        new($"Invalid Intel HEX record at line {lineNumber}.");
}
