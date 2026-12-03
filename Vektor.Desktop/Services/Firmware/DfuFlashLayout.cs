namespace Vektor.Desktop.Services.Firmware;

internal sealed class DfuFlashLayout
{
    internal const uint FlashStart = 0x08000000;
    internal const int MaxFlashSize = 2 * 1024 * 1024;
    internal sealed record Sector(uint Address, int Size);

    // F405 reserves the first 64 KiB for the bootloader and parameter storage.
    internal static readonly DfuFlashLayout F405 = new("STM32F405", 32 * 1024, 64 * 1024, 1024 * 1024,
        [16, 16, 16, 16, 64, 128, 128, 128, 128, 128, 128, 128]);
    // The existing H743 profile reserves sector 0 and the final two sectors.
    internal static readonly DfuFlashLayout H743 = new("STM32H743", 128 * 1024, 128 * 1024, 14 * 128 * 1024,
        Enumerable.Repeat(128, 16).ToArray());
    internal static IReadOnlyList<DfuFlashLayout> Supported { get; } = [F405, H743];

    private DfuFlashLayout(string name, int bootloaderSize, int applicationOffset, int applicationEndOffset, int[] sectorSizesKiB)
    {
        Name = name;
        BootloaderEnd = FlashStart + (uint)bootloaderSize;
        ApplicationStart = FlashStart + (uint)applicationOffset;
        ApplicationEnd = FlashStart + (uint)applicationEndOffset;
        var sectors = new List<Sector>();
        var address = FlashStart;
        foreach (var sizeKiB in sectorSizesKiB)
        {
            sectors.Add(new(address, sizeKiB * 1024));
            address += (uint)(sizeKiB * 1024);
        }
        Sectors = sectors;
        FlashEnd = address;
    }

    internal string Name { get; }
    internal uint BootloaderEnd { get; }
    internal uint ApplicationStart { get; }
    internal uint ApplicationEnd { get; }
    internal uint FlashEnd { get; }
    internal IReadOnlyList<Sector> Sectors { get; }

    internal bool IsRamStackPointer(uint address) => ReferenceEquals(this, F405)
        ? address is > 0x20000000 and <= 0x20020000 or > 0x10000000 and <= 0x10010000
        : address is > 0x20000000 and <= 0x20020000 or // DTCM
            > 0x24000000 and <= 0x24080000 or // AXI SRAM
            > 0x30000000 and <= 0x30048000 or // D2 SRAM
            > 0x38000000 and <= 0x38010000;   // D3 SRAM
}
