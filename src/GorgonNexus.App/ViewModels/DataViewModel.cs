using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;

namespace GorgonNexus.App.ViewModels;

public sealed class DataViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly Func<Task> _refresh;
    private string _localVersion = "Not downloaded";
    private string _remoteVersion = "Unknown";
    private string _gameDataStatus = "Not checked";
    private string _appUpdateStatus = "Not checked";
    private string _dataPath = string.Empty;
    private string _reportsPath = string.Empty;
    private string _lastScan = "Not scanned";
    private string _characterSummary = "0 characters";
    private string _statusMessage = string.Empty;
    private string _progressText = string.Empty;
    private bool _isBusy;
    private bool _appUpdateAvailable;
    private bool _appUpdateConfigured;
    private bool _hasAppUpdateAsset;

    public DataViewModel(AppHost host, Func<Task> refresh)
    {
        _host = host;
        _refresh = refresh;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        CheckGameDataCommand = new AsyncRelayCommand(CheckGameDataAsync);
        UpdateGameDataCommand = new AsyncRelayCommand(UpdateGameDataAsync);
        CheckAppUpdateCommand = new AsyncRelayCommand(CheckAppUpdateAsync);
        InstallAppUpdateCommand = new AsyncRelayCommand(InstallAppUpdateAsync, () => _appUpdateAvailable && _hasAppUpdateAsset);
        OpenReportsCommand = new RelayCommand(() => OpenFolder(_host.ReportsFolder));
        OpenDataCommand = new RelayCommand(() => OpenFolder(_host.GameData?.DataDirectory ?? AppPaths.GameDataRoot));
        OpenAppDataCommand = new RelayCommand(() => OpenFolder(AppPaths.Root));
    }

    public ObservableCollection<DataCharacterRow> Characters { get; } = new();

    public string LocalVersion
    {
        get => _localVersion;
        set => SetProperty(ref _localVersion, value);
    }

    public string RemoteVersion
    {
        get => _remoteVersion;
        set => SetProperty(ref _remoteVersion, value);
    }

    public string GameDataStatus
    {
        get => _gameDataStatus;
        set => SetProperty(ref _gameDataStatus, value);
    }

    public string AppUpdateStatus
    {
        get => _appUpdateStatus;
        set => SetProperty(ref _appUpdateStatus, value);
    }

    public string DataPath
    {
        get => _dataPath;
        set => SetProperty(ref _dataPath, value);
    }

    public string ReportsPath
    {
        get => _reportsPath;
        set => SetProperty(ref _reportsPath, value);
    }

    public string LastScan
    {
        get => _lastScan;
        set => SetProperty(ref _lastScan, value);
    }

    public string CharacterSummary
    {
        get => _characterSummary;
        set => SetProperty(ref _characterSummary, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string ProgressText
    {
        get => _progressText;
        set => SetProperty(ref _progressText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public bool AppUpdateAvailable
    {
        get => _appUpdateAvailable;
        set => SetProperty(ref _appUpdateAvailable, value);
    }

    public bool AppUpdateConfigured
    {
        get => _appUpdateConfigured;
        set => SetProperty(ref _appUpdateConfigured, value);
    }

    public string CurrentAppVersion => _host.AppUpdateService.CurrentVersion;

    public ICommand RefreshCommand { get; }
    public ICommand CheckGameDataCommand { get; }
    public ICommand UpdateGameDataCommand { get; }
    public ICommand CheckAppUpdateCommand { get; }
    public ICommand InstallAppUpdateCommand { get; }
    public ICommand OpenReportsCommand { get; }
    public ICommand OpenDataCommand { get; }
    public ICommand OpenAppDataCommand { get; }

    public event EventHandler? ExitRequested;

    public void UpdateFromHost()
    {
        LocalVersion = _host.GameData is null ? "Not downloaded" : $"v{_host.GameData.Version}";
        RemoteVersion = _host.GameDataCheck?.RemoteVersion is { } remote ? $"v{remote}" : "Unknown";
        DataPath = _host.GameData?.DataDirectory ?? AppPaths.GameDataRoot;
        ReportsPath = _host.ReportsFolder;
        LastScan = _host.LastScan.ScannedAt == default
            ? "Not scanned"
            : _host.LastScan.ScannedAt.ToLocalTime().ToString("g");
        CharacterSummary =
            $"{_host.LastScan.Characters.Count} characters · {_host.LastScan.FilesScanned} report files";

        if (_host.GameDataCheck is { } check)
        {
            GameDataStatus = check.RemoteVersion is null
                ? "Version check failed"
                : check.UpdateAvailable
                    ? $"Update available: v{check.RemoteVersion}"
                    : "Current";
        }

        var appCheck = _host.AppUpdateCheck;
        AppUpdateConfigured = appCheck?.IsConfigured == true;
        AppUpdateAvailable = appCheck?.UpdateAvailable == true;
        _hasAppUpdateAsset = !string.IsNullOrWhiteSpace(appCheck?.AssetUrl);
        AppUpdateStatus = appCheck is null
            ? "Not checked"
            : !appCheck.IsConfigured
                ? "Set a GitHub owner and repository in Settings"
                : appCheck.Error is not null
                    ? appCheck.Error
                    : appCheck.UpdateAvailable
                        ? $"Version {appCheck.LatestVersion} is available"
                        : $"Version {appCheck.CurrentVersion} is current";

        Characters.Clear();
        foreach (var character in _host.LastScan.Characters)
        {
            Characters.Add(new DataCharacterRow
            {
                CharacterName = character.CharacterName,
                ServerName = character.ServerName,
                IndustryLevel = character.IndustryLevel,
                ExportTime = character.Character.TimestampUtc == DateTimeOffset.MinValue
                    ? "Unknown"
                    : character.Character.TimestampUtc.ToLocalTime().ToString("g"),
                StorageItems = character.Storage?.Items.Count ?? 0,
                CharacterFile = Path.GetFileName(character.CharacterFile),
                StorageFile = character.StorageFile is null
                    ? "No storage export"
                    : Path.GetFileName(character.StorageFile)
            });
        }

        OnPropertyChanged(nameof(CurrentAppVersion));
        OnPropertyChanged(nameof(AppUpdateAvailable));
        OnPropertyChanged(nameof(AppUpdateConfigured));
    }

    private async Task RefreshAsync()
    {
        IsBusy = true;
        ProgressText = "Refreshing character exports";
        try
        {
            await _refresh();
            StatusMessage = "Exports refreshed";
        }
        catch (Exception error)
        {
            StatusMessage = error.Message;
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
        }
    }

    private async Task CheckGameDataAsync()
    {
        IsBusy = true;
        ProgressText = "Checking the Project Gorgon CDN";
        try
        {
            var check = await _host.CheckGameDataAsync();
            GameDataStatus = check.RemoteVersion is null
                ? "Version check failed"
                : check.UpdateAvailable
                    ? $"Update available: v{check.RemoteVersion}"
                    : "Current";
            StatusMessage = check.UpdateAvailable
                ? $"Game data v{check.RemoteVersion} is available"
                : "Game data is current";
        }
        catch (Exception error)
        {
            StatusMessage = error.Message;
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
        }
    }

    private async Task UpdateGameDataAsync()
    {
        IsBusy = true;
        try
        {
            var progress = new Progress<GameDataUpdateProgress>(value =>
            {
                ProgressText = value.TotalFiles > 0
                    ? $"{value.Message} ({value.CompletedFiles}/{value.TotalFiles})"
                    : value.Message;
            });
            var result = await _host.UpdateGameDataAsync(true, progress);
            await _refresh();
            StatusMessage = result.Message;
            ProgressText = string.Empty;
        }
        catch (Exception error)
        {
            StatusMessage = $"Update failed: {error.Message}";
            ProgressText = string.Empty;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CheckAppUpdateAsync()
    {
        IsBusy = true;
        ProgressText = "Checking GitHub releases";
        try
        {
            var check = await _host.CheckAppUpdateAsync();
            UpdateFromHost();
            StatusMessage = check.Error ?? (check.IsConfigured
                ? check.UpdateAvailable
                    ? $"Version {check.LatestVersion} is available"
                    : $"Version {check.CurrentVersion} is current"
                : "App update repository is not configured");
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
        }
    }

    private async Task InstallAppUpdateAsync()
    {
        IsBusy = true;
        ProgressText = "Downloading the app update";
        try
        {
            var download = await _host.DownloadAppUpdateAsync();
            if (!download.Downloaded || download.StagedExecutable is null)
            {
                StatusMessage = download.Message;
                return;
            }

            StatusMessage = $"Installing {download.Version}";
            _host.ApplyAppUpdate(download.StagedExecutable);
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception error)
        {
            StatusMessage = error.Message;
        }
        finally
        {
            IsBusy = false;
            ProgressText = string.Empty;
        }
    }

    private static void OpenFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
    }
}

public sealed class DataCharacterRow
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public int IndustryLevel { get; init; }
    public string ExportTime { get; init; } = string.Empty;
    public int StorageItems { get; init; }
    public string CharacterFile { get; init; } = string.Empty;
    public string StorageFile { get; init; } = string.Empty;
    public string DisplayName => $"{CharacterName} ({ServerName})";
}
