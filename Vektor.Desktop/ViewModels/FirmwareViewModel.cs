using Vektor.Desktop.Localization;
using Vektor.Desktop.Services.Firmware;

namespace Vektor.Desktop.ViewModels;

public sealed class FirmwareViewModel : ViewModelBase
{
    private bool _discovering;
    private string _deviceStatusKey = "FirmwareWaiting";
    private string _deviceDetail = "";
    private string _operationKey = "";
    private string _operationDetail = "";
    private string _fileName = "";
    private DfuFirmwareImage? _image;
    private WindowsDfuDevice[] _devices = [];
    private string? _selectedDevice;
    private bool _confirmed;
    private bool _busy;
    private bool _flashing;
    private int _percent;

    public bool IsAvailable => OperatingSystem.IsWindows();
    public bool IsBusy { get => _busy; private set { if (SetField(ref _busy, value)) UpdateActions(); } }
    public bool IsFlashing { get => _flashing; private set => SetField(ref _flashing, value); }
    public bool CanChoose => !IsBusy;
    public bool CanConfirm => IsAvailable && !IsBusy && _image is not null && SelectedDevice is not null;
    public bool CanFlash => CanConfirm && Confirmed;
    public bool Confirmed { get => _confirmed; set { if (SetField(ref _confirmed, value)) OnPropertyChanged(nameof(CanFlash)); } }
    public string FileName { get => _fileName; private set => SetField(ref _fileName, value); }
    public int Percent { get => _percent; private set => SetField(ref _percent, value); }
    public string DeviceStatus => Translate(_deviceStatusKey, _deviceDetail);
    public string OperationStatus => Translate(_operationKey, _operationDetail);
    public IReadOnlyList<string> Devices => _devices.Select(device => device.Label).ToArray();
    public string? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (!SetField(ref _selectedDevice, value)) return;
            Confirmed = false;
            UpdateActions();
        }
    }

    internal Func<Task<string?>>? PrepareFlash { get; set; }

    internal async Task RefreshDevicesAsync()
    {
        if (!OperatingSystem.IsWindows() || _discovering || IsBusy) return;
        _discovering = true;
        try
        {
            var (devices, detected) = await Task.Run(WindowsDfu.Discover);
            if (IsBusy) return;
            UpdateDevices(devices);
            SetDeviceStatus(devices.Length switch
            {
                > 1 => "FirmwareChooseDevice",
                1 => "FirmwareConnected",
                _ => detected > 0 ? "FirmwareNeedsDriver" : "FirmwareWaiting"
            });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (IsBusy) return;
            UpdateDevices([]);
            SetDeviceStatus("FirmwareDiscoveryFailed", error.Message);
        }
        finally { _discovering = false; }
    }

    internal async Task LoadAsync(string name, Func<Task<Stream>> open)
    {
        if (IsBusy) return;
        IsBusy = true;
        _image = null;
        Confirmed = false;
        FileName = name;
        SetOperation("FirmwareLoading");
        try
        {
            await using var stream = await open();
            if (stream.CanSeek && stream.Length > DfuFirmwareImage.MaxHexCharacters)
                throw new InvalidDataException("Firmware file is too large.");
            _image = await Task.Run(() =>
            {
                using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, true, 4096, leaveOpen: true);
                return DfuFirmwareImage.ReadHex(reader);
            });
            SetOperation("FirmwareLoaded");
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            SetOperation("FirmwareLoadFailed", error.Message);
        }
        finally { IsBusy = false; }
    }

    internal void PickerFailed(string detail) => SetOperation("FirmwareLoadFailed", detail);

    internal async Task FlashAsync()
    {
        if (!OperatingSystem.IsWindows() || !CanFlash || _image is not { } image ||
            _devices.SingleOrDefault(device => device.Label == SelectedDevice) is not { } selected)
            return;

        IsBusy = true;
        IsFlashing = true;
        Confirmed = false;
        Percent = 0;
        SetOperation("FirmwarePreparing");
        var progress = new Progress<DfuProgress>(update =>
        {
            if (!IsFlashing) return;
            Percent = update.Phase switch
            {
                DfuPhase.Erase => update.Percent / 5,
                DfuPhase.Write => 20 + update.Percent * 2 / 5,
                _ => 60 + update.Percent * 2 / 5
            };
            SetOperation(update.Phase switch
            {
                DfuPhase.Erase => "FirmwareErasing",
                DfuPhase.Write => "FirmwareWriting",
                _ => "FirmwareVerifying"
            });
        });
        try
        {
            if (PrepareFlash is { } prepare && await prepare() is { } reason)
            {
                SetOperation(reason);
                return;
            }
            await Task.Run(() => FlashDevice(selected, image, progress));
            Percent = 100;
            SetOperation("FirmwareVerified");
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or InvalidOperationException)
        {
            SetOperation("FirmwareFlashFailed", error.Message);
        }
        finally
        {
            IsFlashing = false;
            IsBusy = false;
        }
        await RefreshDevicesAsync();
    }

    private static void FlashDevice(WindowsDfuDevice selected, DfuFirmwareImage image, IProgress<DfuProgress> progress)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        using var mutex = new Mutex(false, @"Local\Vektor.Stm32Dfu");
        try
        {
            if (!mutex.WaitOne(0)) throw new IOException("Another Vektor session is already flashing a device.");
        }
        catch (AbandonedMutexException) { }
        try
        {
            var (devices, _) = WindowsDfu.Discover();
            if (!devices.Contains(selected)) throw new IOException("The selected DFU device is no longer available.");
            using var usb = new WindowsDfu(selected);
            new Stm32Dfu(usb).Flash(image, progress);
        }
        finally { mutex.ReleaseMutex(); }
    }

    internal void RefreshLanguage()
    {
        OnPropertyChanged(nameof(DeviceStatus));
        OnPropertyChanged(nameof(OperationStatus));
    }

    private void UpdateDevices(WindowsDfuDevice[] devices)
    {
        if (_devices.SequenceEqual(devices)) return;
        var previous = _devices.FirstOrDefault(device => device.Label == SelectedDevice);
        Confirmed = false;
        _devices = devices;
        OnPropertyChanged(nameof(Devices));
        SelectedDevice = devices.Length == 1 ? devices[0].Label
            : previous is not null && devices.Contains(previous) ? previous.Label : null;
        OnPropertyChanged(nameof(SelectedDevice));
    }

    private void UpdateActions()
    {
        OnPropertyChanged(nameof(CanChoose));
        OnPropertyChanged(nameof(CanConfirm));
        OnPropertyChanged(nameof(CanFlash));
    }

    private void SetDeviceStatus(string key, string detail = "")
    {
        if (_deviceStatusKey == key && _deviceDetail == detail) return;
        (_deviceStatusKey, _deviceDetail) = (key, detail);
        OnPropertyChanged(nameof(DeviceStatus));
    }

    private void SetOperation(string key, string detail = "")
    {
        (_operationKey, _operationDetail) = (key, detail);
        OnPropertyChanged(nameof(OperationStatus));
    }

    private static string Translate(string key, string detail) => key.Length == 0 ? ""
        : string.Format(UiLanguage.ResourceText(key), detail);
}
