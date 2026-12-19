using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.Core.Services;

namespace GorgonNexus.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly Func<Task> _saved;
    private string _gameFolder = string.Empty;
    private bool _autoUpdateGameData;
    private bool _autoUpdateApp;
    private bool _minimizeToTray;
    private bool _startMaximized;
    private bool _startMinimized;
    private int _vendorMoneyThreshold;
    private string _updateOwner = string.Empty;
    private string _updateRepository = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _hasErrorLog;

    public SettingsViewModel(AppHost host, Func<Task> saved)
    {
        _host = host;
        _saved = saved;
        BrowseGameFolderCommand = new RelayCommand(BrowseGameFolder);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        OpenAppDataCommand = new RelayCommand(() => OpenFolder(AppPaths.Root));
        OpenErrorLogCommand = new RelayCommand(OpenErrorLog, () => File.Exists(AppPaths.ErrorLogFile));
        ViewWhatsNewCommand = new RelayCommand(() => ViewWhatsNewRequested?.Invoke(this, EventArgs.Empty));
        LoadFromSettings();
    }

    public string GameFolder
    {
        get => _gameFolder;
        set => SetProperty(ref _gameFolder, value);
    }

    public bool AutoUpdateGameData
    {
        get => _autoUpdateGameData;
        set => SetProperty(ref _autoUpdateGameData, value);
    }

    public bool AutoUpdateApp
    {
        get => _autoUpdateApp;
        set => SetProperty(ref _autoUpdateApp, value);
    }

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set => SetProperty(ref _minimizeToTray, value);
    }

    public bool StartMaximized
    {
        get => _startMaximized;
        set => SetProperty(ref _startMaximized, value);
    }

    public bool StartMinimized
    {
        get => _startMinimized;
        set => SetProperty(ref _startMinimized, value);
    }

    public int VendorMoneyThreshold
    {
        get => _vendorMoneyThreshold;
        set => SetProperty(ref _vendorMoneyThreshold, Math.Max(0, value));
    }

    public string UpdateOwner
    {
        get => _updateOwner;
        set => SetProperty(ref _updateOwner, value);
    }

    public string UpdateRepository
    {
        get => _updateRepository;
        set => SetProperty(ref _updateRepository, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool HasErrorLog
    {
        get => _hasErrorLog;
        private set => SetProperty(ref _hasErrorLog, value);
    }

    public string AppDataFolder => AppPaths.Root;
    public string DefaultGameFolder => AppPaths.DefaultGameFolder;
    public string AppVersionText => $"Gorgon Nexus {_host.CurrentVersion}";
    public string BuildFlavorText => _host.BuildFlavorText;
    public bool IsPortableBuild => _host.IsPortableBuild;

    public ICommand BrowseGameFolderCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand OpenAppDataCommand { get; }
    public ICommand OpenErrorLogCommand { get; }
    public ICommand ViewWhatsNewCommand { get; }

    public event EventHandler? ViewWhatsNewRequested;

    public void LoadFromSettings()
    {
        var settings = _host.SettingsService.Settings;
        GameFolder = string.IsNullOrWhiteSpace(settings.GameFolder)
            ? AppPaths.DefaultGameFolder
            : settings.GameFolder;
        AutoUpdateGameData = settings.AutoUpdateGameData;
        AutoUpdateApp = settings.AutoUpdateApp;
        MinimizeToTray = settings.MinimizeToTray;
        StartMaximized = settings.StartMaximized;
        StartMinimized = settings.StartMinimized;
        VendorMoneyThreshold = settings.VendorMoneyThreshold;
        UpdateOwner = settings.UpdateOwner;
        UpdateRepository = settings.UpdateRepository;
        HasErrorLog = File.Exists(AppPaths.ErrorLogFile);
    }

    private async Task SaveAsync()
    {
        var settings = _host.SettingsService.Settings;
        settings.GameFolder = string.IsNullOrWhiteSpace(GameFolder)
            ? AppPaths.DefaultGameFolder
            : GameFolder.Trim();
        settings.AutoUpdateGameData = AutoUpdateGameData;
        settings.AutoUpdateApp = AutoUpdateApp;
        settings.MinimizeToTray = MinimizeToTray;
        settings.StartMaximized = StartMaximized;
        settings.StartMinimized = StartMinimized;
        settings.VendorMoneyThreshold = Math.Max(0, VendorMoneyThreshold);
        settings.UpdateOwner = UpdateOwner.Trim();
        settings.UpdateRepository = UpdateRepository.Trim();

        await _host.SettingsService.SaveAsync();
        await _saved();
        StatusMessage = "Settings saved";
    }

    private void OpenErrorLog()
    {
        var path = AppPaths.ErrorLogFile;
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private void BrowseGameFolder()
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select the Project Gorgon data folder",
            SelectedPath = Directory.Exists(GameFolder) ? GameFolder : AppPaths.DefaultGameFolder,
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            GameFolder = dialog.SelectedPath;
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
