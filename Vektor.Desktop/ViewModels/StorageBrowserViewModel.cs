using System.Collections.ObjectModel;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class StorageEntryViewModel : ViewModelBase
{
    public StorageEntryViewModel(MavlinkFtpDirectoryEntry entry)
    {
        Name = entry.Name;
        IsDirectory = entry.IsDirectory;
        Size = entry.Size;
        ModifiedUtc = entry.ModifiedUtc;
    }

    public string Name { get; }
    public bool IsDirectory { get; }
    public long Size { get; }
    public DateTimeOffset? ModifiedUtc { get; }
    public string TypeText => IsDirectory ? "Folder" : "File";
    public string SizeText => IsDirectory ? "—" : FormatSize(Size);
    public string ModifiedText => ModifiedUtc is { } value ? value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : "—";
    public string Glyph => IsDirectory ? "▣" : "▤";

    private static string FormatSize(long value)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        var size = Math.Max(0, (double)value);
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return unit == 0 ? $"{size:F0} {units[unit]}" : $"{size:F1} {units[unit]}";
    }
}

public sealed class StorageBrowserViewModel : ViewModelBase, IDisposable
{
    private readonly MavlinkFtpClient _ftp;
    private string _currentPath = "/";
    private string _pathDraft = "/";
    private StorageEntryViewModel? _selectedEntry;
    private bool _isBusy;
    private bool _isSupported;
    private bool _isActive;
    private string _availabilityText = "Connect to a vehicle to inspect storage.";
    private string _status = "MAVLink FTP explorer is ready.";
    private string _progressText = string.Empty;
    private string _newFolderName = string.Empty;
    private CancellationTokenSource? _operationCancellation;
    private string? _pendingDeleteKey;
    private DateTimeOffset _pendingDeleteUntil;

    public StorageBrowserViewModel(MavlinkFtpClient ftp) => _ftp = ftp;

    public ObservableCollection<StorageEntryViewModel> Entries { get; } = [];

    public string CurrentPath
    {
        get => _currentPath;
        private set
        {
            if (!SetField(ref _currentPath, value)) return;
            PathDraft = value;
            OnPropertyChanged(nameof(CanGoUp));
        }
    }

    public string PathDraft { get => _pathDraft; set => SetField(ref _pathDraft, value); }
    public string NewFolderName
    {
        get => _newFolderName;
        set
        {
            if (!SetField(ref _newFolderName, value)) return;
            OnPropertyChanged(nameof(CanCreateDirectory));
        }
    }

    public StorageEntryViewModel? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (!SetField(ref _selectedEntry, value)) return;
            NotifyActions();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetField(ref _isBusy, value)) return;
            NotifyActions();
        }
    }

    public bool IsSupported
    {
        get => _isSupported;
        private set
        {
            if (!SetField(ref _isSupported, value)) return;
            NotifyActions();
        }
    }

    public string AvailabilityText { get => _availabilityText; private set => SetField(ref _availabilityText, value); }
    public string Status { get => _status; private set => SetField(ref _status, value); }
    public string ProgressText { get => _progressText; private set => SetField(ref _progressText, value); }

    public bool CanBrowse => IsSupported && !IsBusy;
    public bool CanGoUp => CanBrowse && CurrentPath != "/";
    public bool CanOpen => CanBrowse && SelectedEntry is { IsDirectory: true };
    public bool CanDownload => CanBrowse && SelectedEntry is { IsDirectory: false };
    public bool CanDelete => CanBrowse && SelectedEntry is not null;
    public bool CanUpload => CanBrowse;
    public bool CanCreateDirectory => CanBrowse && !string.IsNullOrWhiteSpace(NewFolderName);
    public bool CanCancel => IsBusy;

    public void UpdateVehicleSupport(bool sessionActive, ulong capabilities)
    {
        var supported = sessionActive && (capabilities & MavlinkFtpClient.CapabilityFlag) != 0;
        var becameSupported = supported && !IsSupported;
        IsSupported = supported;
        AvailabilityText = !sessionActive
            ? "Connect to a vehicle to inspect storage."
            : supported
                ? "MAVLink FTP v1 advertised by the vehicle. Root and standard virtual directories can be browsed."
                : "Waiting for the vehicle to advertise MAVLink FTP support.";
        if (!supported)
        {
            CancelOperation();
            Entries.Clear();
            SelectedEntry = null;
            CurrentPath = "/";
            ProgressText = string.Empty;
            Status = sessionActive ? "MAVLink FTP support has not been advertised yet." : "Storage disconnected.";
        }
        else if (becameSupported)
        {
            Status = "MAVLink FTP explorer is ready.";
            if (_isActive) _ = RefreshAsync();
        }
    }

    public Task ActivateAsync()
    {
        _isActive = true;
        return RefreshAsync();
    }

    public void Deactivate() => _isActive = false;

    public Task RefreshAsync() => NavigateToAsync(CurrentPath);
    public Task GoToDraftPathAsync() => NavigateToAsync(PathDraft);
    public Task GoRootAsync() => NavigateToAsync("/");
    public Task GoLogsAsync() => NavigateToAsync("@MAV_LOG");
    public Task GoParametersAsync() => NavigateToAsync("@PARAM");
    public Task GoUpAsync() => NavigateToAsync(MavlinkFtpClient.ParentRemotePath(CurrentPath));

    public async Task OpenSelectedAsync()
    {
        if (SelectedEntry is not { IsDirectory: true } folder) return;
        await NavigateToAsync(MavlinkFtpClient.CombineRemotePath(CurrentPath, folder.Name));
    }

    public async Task NavigateToAsync(string path)
    {
        if (!CanBrowse) return;
        path = MavlinkFtpClient.NormalizeRemotePath(path, directory: true);
        await RunAsync(async token =>
        {
            Status = $"Reading {path}…";
            var textProgress = new Progress<string>(text => ProgressText = text);
            var entries = await _ftp.ListDirectoryAsync(path, textProgress, token);
            token.ThrowIfCancellationRequested();
            Entries.Clear();
            foreach (var entry in entries) Entries.Add(new StorageEntryViewModel(entry));
            SelectedEntry = null;
            CurrentPath = path;
            Status = $"{entries.Count} entries · {path}";
            ProgressText = string.Empty;
        });
    }

    public async Task DownloadSelectedAsync(Stream destination)
    {
        if (SelectedEntry is not { IsDirectory: false } file || !CanDownload) return;
        var path = MavlinkFtpClient.CombineRemotePath(CurrentPath, file.Name);
        await RunAsync(async token =>
        {
            Status = $"Downloading {file.Name}…";
            var progress = new Progress<(long Current, long Total)>(value =>
                ProgressText = $"{FormatBytes(value.Current)} / {FormatBytes(value.Total)}");
            await _ftp.DownloadFileAsync(path, destination, progress, token);
            Status = $"Downloaded {file.Name}.";
            ProgressText = string.Empty;
        });
    }

    public async Task UploadAsync(Stream source, string remoteName)
    {
        if (!CanUpload) return;
        remoteName = (remoteName ?? string.Empty).Trim();
        if (remoteName.Length == 0) throw new ArgumentException("A remote filename is required.", nameof(remoteName));
        var path = MavlinkFtpClient.CombineRemotePath(CurrentPath, remoteName);
        await RunAsync(async token =>
        {
            Status = $"Uploading {remoteName}…";
            var progress = new Progress<(long Current, long? Total)>(value =>
                ProgressText = value.Total is { } total
                    ? $"{FormatBytes(value.Current)} / {FormatBytes(total)}"
                    : FormatBytes(value.Current));
            await _ftp.UploadFileAsync(path, source, progress, token);
            Status = $"Uploaded {remoteName}.";
            ProgressText = string.Empty;
        });
        if (IsSupported) await RefreshAsync();
    }

    public async Task CreateDirectoryAsync()
    {
        if (!CanCreateDirectory) return;
        var name = NewFolderName.Trim().Trim('/');
        var path = MavlinkFtpClient.CombineRemotePath(CurrentPath, name);
        await RunAsync(async token =>
        {
            Status = $"Creating {name}…";
            await _ftp.CreateDirectoryAsync(path, token);
            NewFolderName = string.Empty;
            Status = $"Created {name}.";
        });
        if (IsSupported) await RefreshAsync();
    }

    public async Task RequestDeleteSelectedAsync()
    {
        if (SelectedEntry is not { } entry || !CanDelete) return;
        var key = MavlinkFtpClient.CombineRemotePath(CurrentPath, entry.Name);
        var now = DateTimeOffset.UtcNow;
        if (!string.Equals(_pendingDeleteKey, key, StringComparison.Ordinal) || now > _pendingDeleteUntil)
        {
            _pendingDeleteKey = key;
            _pendingDeleteUntil = now.AddSeconds(5);
            Status = $"Press Delete again within 5 seconds to remove {entry.Name}.";
            return;
        }

        _pendingDeleteKey = null;
        var path = key;
        await RunAsync(async token =>
        {
            Status = $"Removing {entry.Name}…";
            if (entry.IsDirectory) await _ftp.RemoveDirectoryAsync(path, token);
            else await _ftp.RemoveFileAsync(path, token);
            Status = $"Removed {entry.Name}.";
        });
        if (IsSupported) await RefreshAsync();
    }

    public async Task ResetSessionsAsync()
    {
        if (!CanBrowse) return;
        await RunAsync(async token =>
        {
            Status = "Resetting remote MAVFTP sessions…";
            await _ftp.ResetSessionsAsync(token);
            Status = "Remote MAVFTP sessions reset.";
        });
    }

    public void CancelOperation() => _operationCancellation?.Cancel();

    public void ReportClientError(string message)
    {
        if (!string.IsNullOrWhiteSpace(message)) Status = message;
    }

    private async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        if (IsBusy) return;
        _operationCancellation?.Dispose();
        _operationCancellation = new CancellationTokenSource();
        IsBusy = true;
        try
        {
            await operation(_operationCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            Status = "Storage operation cancelled.";
            ProgressText = string.Empty;
        }
        catch (Exception error)
        {
            Status = error.Message;
            ProgressText = string.Empty;
        }
        finally
        {
            IsBusy = false;
            _operationCancellation?.Dispose();
            _operationCancellation = null;
        }
    }

    private void NotifyActions()
    {
        foreach (var name in new[]
                 {
                     nameof(CanBrowse), nameof(CanGoUp), nameof(CanOpen), nameof(CanDownload), nameof(CanDelete),
                     nameof(CanUpload), nameof(CanCreateDirectory), nameof(CanCancel)
                 }) OnPropertyChanged(name);
    }

    private static string FormatBytes(long value)
    {
        if (value < 1024) return $"{value} B";
        if (value < 1024 * 1024) return $"{value / 1024.0:F1} KB";
        if (value < 1024L * 1024 * 1024) return $"{value / (1024.0 * 1024):F1} MB";
        return $"{value / (1024.0 * 1024 * 1024):F1} GB";
    }

    public void Dispose()
    {
        CancelOperation();
        _operationCancellation?.Dispose();
        _ftp.Dispose();
    }
}
