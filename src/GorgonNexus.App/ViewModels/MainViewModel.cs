using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using GorgonNexus.App.Services;
using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly DispatcherTimer _reportTimer;
    private readonly DispatcherTimer _backgroundTimer;
    private readonly DispatcherTimer _updateRestartTimer;
    private NavItemViewModel? _selectedNav;
    private object? _currentPage;
    private string _statusText = "Starting";
    private string _busyText = string.Empty;
    private bool _isBusy;
    private string _dataVersionText = "No game data";
    private string _characterCountText = "0 characters";
    private int _readyWorkOrderCharacters;
    private int _fullyResetCharacters;
    private bool _isNotificationOpen;
    private string? _stagedUpdateExecutable;
    private int _updateRestartSeconds;
    private bool _isUpdateBannerVisible;
    private string _updateBannerTitle = string.Empty;
    private string _updateBannerDetail = string.Empty;
    private double _updateProgressValue;
    private bool _isUpdateProgressVisible;
    private bool _isUpdateProgressIndeterminate;
    private bool _isUpdateActionVisible;
    private string _updateActionText = "Install now";
    private bool _isUpdateDownloadActive;
    private DateTimeOffset _lastAppUpdateCheckUtc = DateTimeOffset.UtcNow;

    private static readonly TimeSpan PeriodicAppUpdateCheckInterval = TimeSpan.FromHours(6);

    public MainViewModel(AppHost host)
    {
        _host = host;
        Overview = new OverviewViewModel(host);
        WorkOrders = new WorkOrdersViewModel(host, RefreshAfterSettingsChangeAsync);
        VendorRoutes = new VendorRoutesViewModel(host);
        VendorRoutes.ResultsChanged += OnVendorRoutesResultsChanged;
        Data = new DataViewModel(host, () => RefreshAllAsync(checkGameData: false));
        Settings = new SettingsViewModel(host, OnSettingsSavedAsync);
        Settings.ViewWhatsNewRequested += (_, _) => ShowCurrentWhatsNew();

        NavItems = new ObservableCollection<NavItemViewModel>
        {
            new("Overview", "Overview", "\uE80F"),
            new("WorkOrders", "Work Orders", "\uE8F1"),
            new("VendorRoutes", "Vendor Routes", "\uE7B8"),
            new("Data", "Game Data", "\uE8F4"),
            new("Settings", "Settings", "\uE713")
        };

        _reportTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _reportTimer.Tick += async (_, _) =>
        {
            _reportTimer.Stop();
            await RefreshAfterReportsChangeAsync();
        };

        _backgroundTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(5)
        };
        _backgroundTimer.Tick += async (_, _) => await RunBackgroundRefreshAsync();

        _updateRestartTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _updateRestartTimer.Tick += (_, _) => OnUpdateRestartTick();

        RefreshCommand = new AsyncRelayCommand(() => RefreshAllAsync(checkGameData: false));
        UpdateGameDataCommand = new AsyncRelayCommand(UpdateGameDataAsync);
        CheckAppUpdateCommand = new AsyncRelayCommand(() => CheckAppUpdateAsync(false));
        InstallUpdateCommand = new AsyncRelayCommand(InstallUpdateAsync);
        DismissAlertsCommand = new RelayCommand(DismissAlerts);
        ShowWorkOrdersCommand = new RelayCommand(() =>
        {
            IsNotificationOpen = false;
            SelectedNav = NavItems.First(item => item.Key == "WorkOrders");
        });
        ShowVendorRoutesCommand = new RelayCommand(() => SelectedNav = NavItems.First(item => item.Key == "VendorRoutes"));
        ExitCommand = new RelayCommand(() => ExitRequested?.Invoke(this, EventArgs.Empty));

        _host.ReportsChanged += OnReportsChanged;
        _host.WorkOrderAlertRaised += OnWorkOrderAlertRaised;
        _host.StateChanged += OnHostStateChanged;
        _host.SettingsService.Changed += OnSettingsChanged;

        SelectedNav = NavItems[0];
    }

    public OverviewViewModel Overview { get; }
    public WorkOrdersViewModel WorkOrders { get; }
    public VendorRoutesViewModel VendorRoutes { get; }
    public DataViewModel Data { get; }
    public SettingsViewModel Settings { get; }
    public ObservableCollection<NavItemViewModel> NavItems { get; }
    public ObservableCollection<WorkOrderAlert> Alerts { get; } = new();

    public NavItemViewModel? SelectedNav
    {
        get => _selectedNav;
        set
        {
            if (!SetProperty(ref _selectedNav, value) || value is null)
            {
                return;
            }

            IsNotificationOpen = false;
            CurrentPage = value.Key switch
            {
                "WorkOrders" => WorkOrders,
                "VendorRoutes" => VendorRoutes,
                "Data" => Data,
                "Settings" => Settings,
                _ => Overview
            };
            OnPropertyChanged(nameof(CurrentPageTitle));
        }
    }

    public object? CurrentPage
    {
        get => _currentPage;
        private set => SetProperty(ref _currentPage, value);
    }

    public string CurrentPageTitle => SelectedNav?.Label ?? "Overview";

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string BusyText
    {
        get => _busyText;
        set => SetProperty(ref _busyText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public string DataVersionText
    {
        get => _dataVersionText;
        set => SetProperty(ref _dataVersionText, value);
    }

    public string CharacterCountText
    {
        get => _characterCountText;
        set => SetProperty(ref _characterCountText, value);
    }

    public int ReadyWorkOrderCharacters
    {
        get => _readyWorkOrderCharacters;
        set
        {
            if (SetProperty(ref _readyWorkOrderCharacters, value))
            {
                OnPropertyChanged(nameof(OverviewSummary));
            }
        }
    }

    public int FullyResetCharacters
    {
        get => _fullyResetCharacters;
        set
        {
            if (SetProperty(ref _fullyResetCharacters, value))
            {
                OnPropertyChanged(nameof(OverviewSummary));
            }
        }
    }

    public string OverviewSummary =>
        $"{ReadyWorkOrderCharacters} work-order ready · {FullyResetCharacters} vendor-ready characters";

    public string AppVersionText => $"Gorgon Nexus {_host.CurrentVersion}";
    public string AppVersionNumber => _host.CurrentVersion;

    public bool IsNotificationOpen
    {
        get => _isNotificationOpen;
        set => SetProperty(ref _isNotificationOpen, value);
    }

    public bool IsUpdateBannerVisible
    {
        get => _isUpdateBannerVisible;
        private set => SetProperty(ref _isUpdateBannerVisible, value);
    }

    public string UpdateBannerTitle
    {
        get => _updateBannerTitle;
        private set => SetProperty(ref _updateBannerTitle, value);
    }

    public string UpdateBannerDetail
    {
        get => _updateBannerDetail;
        private set => SetProperty(ref _updateBannerDetail, value);
    }

    public double UpdateProgressValue
    {
        get => _updateProgressValue;
        private set => SetProperty(ref _updateProgressValue, value);
    }

    public bool IsUpdateProgressVisible
    {
        get => _isUpdateProgressVisible;
        private set => SetProperty(ref _isUpdateProgressVisible, value);
    }

    public bool IsUpdateProgressIndeterminate
    {
        get => _isUpdateProgressIndeterminate;
        private set => SetProperty(ref _isUpdateProgressIndeterminate, value);
    }

    public bool IsUpdateActionVisible
    {
        get => _isUpdateActionVisible;
        private set => SetProperty(ref _isUpdateActionVisible, value);
    }

    public string UpdateActionText
    {
        get => _updateActionText;
        private set => SetProperty(ref _updateActionText, value);
    }

    public bool HasAlerts => Alerts.Count > 0;
    public string AlertCountText => $"{Alerts.Count} alert{(Alerts.Count == 1 ? string.Empty : "s")}";
    public string AlertBadgeText => Alerts.Count > 9 ? "9+" : Alerts.Count.ToString();

    public ICommand RefreshCommand { get; }
    public ICommand UpdateGameDataCommand { get; }
    public ICommand CheckAppUpdateCommand { get; }
    public ICommand InstallUpdateCommand { get; }
    public ICommand DismissAlertsCommand { get; }
    public ICommand ShowWorkOrdersCommand { get; }
    public ICommand ShowVendorRoutesCommand { get; }
    public ICommand ExitCommand { get; }

    public event EventHandler? ExitRequested;
    public event EventHandler<UpdateAttentionEventArgs>? UpdateAttentionRequested;
    public event EventHandler<WhatsNewRequestedEventArgs>? WhatsNewRequested;

    public async Task InitializeAsync()
    {
        IsBusy = true;
        BusyText = "Loading game data and character exports";
        StatusText = "Starting";

        try
        {
            await _host.InitializeAsync();
            UpdateFromHost();
            await CheckAppUpdateAsync(true);
            await HandleWhatsNewAsync();
            StatusText = $"Ready · {_host.DataVersionText} · {_host.CharacterCountText}";
            _backgroundTimer.Start();
        }
        catch (Exception error)
        {
            StatusText = error.Message;
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }
    }

    public async Task RefreshAllAsync(bool checkGameData)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = checkGameData ? "Checking game data and exports" : "Refreshing exports";

        try
        {
            await _host.RefreshAllAsync(checkGameData);
            UpdateFromHost();
            StatusText = $"Refreshed {DateTime.Now:t} · {_host.DataVersionText} · {_host.CharacterCountText}";
        }
        catch (Exception error)
        {
            StatusText = error.Message;
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }
    }

    public async Task UpdateGameDataAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = "Downloading the current game data";

        try
        {
            var progress = new Progress<GameDataUpdateProgress>(value =>
            {
                BusyText = value.TotalFiles > 0
                    ? $"{value.Message} ({value.CompletedFiles}/{value.TotalFiles})"
                    : value.Message;
            });

            var result = await _host.UpdateGameDataAsync(true, progress);
            UpdateFromHost();
            StatusText = result.Message;
        }
        catch (Exception error)
        {
            StatusText = $"Game data update failed: {error.Message}";
        }
        finally
        {
            IsBusy = false;
            BusyText = string.Empty;
        }
    }

    public async Task CheckAppUpdateAsync(bool autoInstall)
    {
        if (_isUpdateDownloadActive)
        {
            return;
        }

        _lastAppUpdateCheckUtc = DateTimeOffset.UtcNow;
        try
        {
            var check = await _host.CheckAppUpdateAsync();
            Data.UpdateFromHost();

            if (!check.IsConfigured)
            {
                StatusText = "App updates are not configured";
                return;
            }

            if (check.Error is not null)
            {
                StatusText = $"Update check failed: {check.Error}";
                return;
            }

            if (!check.UpdateAvailable)
            {
                StatusText = $"Gorgon Nexus {check.CurrentVersion} is current";
                HideUpdateBanner();
                return;
            }

            StatusText = $"Gorgon Nexus {check.LatestVersion} is available";
            _stagedUpdateExecutable = null;

            if (autoInstall && _host.SettingsService.Settings.AutoUpdateApp)
            {
                ShowUpdateBanner(
                    $"Gorgon Nexus {check.LatestVersion} is available",
                    "Starting the update download now.");
                RaiseUpdateAttention(
                    $"Gorgon Nexus {check.LatestVersion} is available",
                    "Gorgon Nexus is downloading the update and will restart when it is ready.");
                await DownloadUpdateAsync(check.LatestVersion);
                return;
            }

            ShowUpdateBanner(
                $"Gorgon Nexus {check.LatestVersion} is available",
                "Install the update to restart with the new version.");
            SetUpdateAction("Install now", true);
        }
        catch (Exception error)
        {
            StatusText = $"Update check failed: {error.Message}";
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_stagedUpdateExecutable is not null)
        {
            ApplyStagedUpdate();
            return;
        }

        var check = _host.AppUpdateCheck;
        if (check is null || !check.UpdateAvailable)
        {
            StatusText = "No app update is available";
            return;
        }

        ShowUpdateBanner(
            $"Gorgon Nexus {check.LatestVersion} is available",
            "Starting the update download now.");
        RaiseUpdateAttention(
            $"Gorgon Nexus {check.LatestVersion}",
            "Downloading the update now. Gorgon Nexus will restart when it is ready.");
        await DownloadUpdateAsync(check.LatestVersion);
    }

    private async Task RunBackgroundRefreshAsync()
    {
        await RefreshAllAsync(checkGameData: true);
        if (IsBusy || _isUpdateDownloadActive || IsUpdateBannerVisible)
        {
            return;
        }

        if (DateTimeOffset.UtcNow - _lastAppUpdateCheckUtc < PeriodicAppUpdateCheckInterval)
        {
            return;
        }

        await CheckAppUpdateAsync(autoInstall: false);
    }

    private async Task DownloadUpdateAsync(string? version)
    {
        _isUpdateDownloadActive = true;
        try
        {
            _updateRestartTimer.Stop();
            UpdateProgressValue = 0;
            IsUpdateProgressVisible = true;
            IsUpdateProgressIndeterminate = true;
            SetUpdateAction("Installing", false);
            UpdateBannerDetail = "Connecting to GitHub";
            StatusText = $"Downloading Gorgon Nexus {version}";

            var progress = new Progress<AppUpdateDownloadProgress>(value =>
            {
                if (value.Percent is double percent)
                {
                    IsUpdateProgressIndeterminate = false;
                    UpdateProgressValue = percent;
                    UpdateBannerDetail =
                        $"Downloading {FormatBytes(value.BytesReceived)} of {FormatBytes(value.TotalBytes ?? 0)} ({percent:0}%)";
                }
                else
                {
                    UpdateBannerDetail = $"Downloading {FormatBytes(value.BytesReceived)}";
                }
            });

            var download = await _host.DownloadAppUpdateAsync(progress);
            if (!download.Downloaded || download.StagedExecutable is null)
            {
                IsUpdateProgressVisible = false;
                IsUpdateProgressIndeterminate = false;
                UpdateBannerTitle = $"Gorgon Nexus {version} could not be installed";
                UpdateBannerDetail = download.Message;
                SetUpdateAction("Retry", true);
                StatusText = download.Message;
                return;
            }

            _stagedUpdateExecutable = download.StagedExecutable;
            IsUpdateProgressIndeterminate = false;
            UpdateProgressValue = 100;
            IsUpdateProgressVisible = false;
            UpdateBannerTitle = $"Gorgon Nexus {version} is ready";
            SetUpdateAction("Restart now", true);
            _updateRestartSeconds = 10;
            UpdateBannerDetail = $"Restarting in {_updateRestartSeconds} seconds to finish installing.";
            StatusText = $"Installing Gorgon Nexus {version}";
            _updateRestartTimer.Start();
            RaiseUpdateAttention(
                $"Gorgon Nexus {version} is ready",
                $"Restarting in {_updateRestartSeconds} seconds to finish the update.");
        }
        finally
        {
            _isUpdateDownloadActive = false;
        }
    }

    private void OnUpdateRestartTick()
    {
        _updateRestartSeconds--;
        if (_updateRestartSeconds <= 0)
        {
            ApplyStagedUpdate();
            return;
        }

        UpdateBannerDetail = $"Restarting in {_updateRestartSeconds} seconds to finish installing.";
    }

    private void ApplyStagedUpdate()
    {
        _updateRestartTimer.Stop();
        var executable = _stagedUpdateExecutable;
        if (executable is null)
        {
            return;
        }

        _stagedUpdateExecutable = null;
        StatusText = "Restarting to install the update";
        _host.ApplyAppUpdate(executable);
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowUpdateBanner(string title, string detail)
    {
        UpdateBannerTitle = title;
        UpdateBannerDetail = detail;
        IsUpdateBannerVisible = true;
    }

    private void HideUpdateBanner()
    {
        _updateRestartTimer.Stop();
        _stagedUpdateExecutable = null;
        IsUpdateBannerVisible = false;
        IsUpdateProgressVisible = false;
        IsUpdateProgressIndeterminate = false;
        IsUpdateActionVisible = false;
        UpdateProgressValue = 0;
    }

    private void SetUpdateAction(string text, bool visible)
    {
        UpdateActionText = text;
        IsUpdateActionVisible = visible;
    }

    private void RaiseUpdateAttention(string title, string message) =>
        UpdateAttentionRequested?.Invoke(this, new UpdateAttentionEventArgs(title, message));

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
        {
            return $"{bytes / (1024d * 1024 * 1024):0.0} GB";
        }

        if (bytes >= 1024 * 1024)
        {
            return $"{bytes / (1024d * 1024):0.0} MB";
        }

        if (bytes >= 1024)
        {
            return $"{bytes / 1024d:0} KB";
        }

        return $"{bytes} B";
    }

    private void OnVendorRoutesResultsChanged(object? sender, EventArgs e)
    {
        FullyResetCharacters = VendorRoutes.FullyResetCharacters;
        var navItem = NavItems.FirstOrDefault(item => item.Key == "VendorRoutes");
        if (navItem is not null)
        {
            navItem.Badge = FullyResetCharacters;
        }

        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result);
    }

    private void UpdateFromHost()
    {
        DataVersionText = _host.DataVersionText;
        CharacterCountText = _host.CharacterCountText;
        ReadyWorkOrderCharacters = _host.WorkOrderEvaluation?.CharactersReady ?? 0;

        WorkOrders.Update(_host.WorkOrderEvaluation);
        VendorRoutes.RefreshFromHost();
        FullyResetCharacters = VendorRoutes.FullyResetCharacters;
        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result);
        Data.UpdateFromHost();

        NavItems.First(item => item.Key == "WorkOrders").Badge = ReadyWorkOrderCharacters;
        NavItems.First(item => item.Key == "VendorRoutes").Badge = FullyResetCharacters;
        OnPropertyChanged(nameof(OverviewSummary));
        NotifyAlertProperties();
    }

    private async Task RefreshAfterReportsChangeAsync()
    {
        await _host.RefreshExportsAsync();
        await _host.EvaluateWorkOrdersAsync();
        UpdateFromHost();
        StatusText = $"Exports refreshed {DateTime.Now:t}";
    }

    private async Task RefreshAfterSettingsChangeAsync()
    {
        await _host.RefreshAllAsync(false);
        UpdateFromHost();
    }

    private async Task OnSettingsSavedAsync()
    {
        VendorRoutes.MinimumVendorMoney = _host.SettingsService.Settings.VendorMoneyThreshold;
        await _host.ApplySettingsAsync();
        UpdateFromHost();
        StatusText = "Settings saved";
    }

    private void OnReportsChanged(object? sender, EventArgs e)
    {
        _reportTimer.Stop();
        _reportTimer.Start();
    }

    private void OnWorkOrderAlertRaised(object? sender, WorkOrderAlert alert)
    {
        Alerts.Insert(0, alert);
        while (Alerts.Count > 20)
        {
            Alerts.RemoveAt(Alerts.Count - 1);
        }

        NotifyAlertProperties();
        WorkOrders.Update(_host.WorkOrderEvaluation);
        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result);
        StatusText = alert.Message;
    }

    private void DismissAlerts()
    {
        IsNotificationOpen = false;
        Alerts.Clear();
        NotifyAlertProperties();
        WorkOrders.Update(_host.WorkOrderEvaluation);
        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result);
    }

    private void NotifyAlertProperties()
    {
        OnPropertyChanged(nameof(HasAlerts));
        OnPropertyChanged(nameof(AlertCountText));
        OnPropertyChanged(nameof(AlertBadgeText));
    }

    private void OnHostStateChanged(object? sender, EventArgs e)
    {
        Data.UpdateFromHost();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Settings.LoadFromSettings();
    }

    public Task MarkWhatsNewSeenAsync(string version) =>
        _host.SaveLastSeenVersionAsync(version);

    private async Task HandleWhatsNewAsync()
    {
        var currentVersion = _host.CurrentVersion;
        var settings = _host.SettingsService.Settings;

        if (_host.SettingsService.IsFirstRun)
        {
            await _host.SaveLastSeenVersionAsync(currentVersion);
            return;
        }

        if (string.Equals(settings.LastSeenVersion, currentVersion, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_host.AppUpdateCheck is { UpdateAvailable: true } && settings.AutoUpdateApp)
        {
            return;
        }

        var previousVersion = settings.LastSeenVersion;
        var entries = ChangelogService.GetEntriesSince(
            ChangelogService.Bundled,
            previousVersion,
            currentVersion);

        if (entries.Count == 0)
        {
            await _host.SaveLastSeenVersionAsync(currentVersion);
            return;
        }

        WhatsNewRequested?.Invoke(
            this,
            new WhatsNewRequestedEventArgs(
                entries,
                previousVersion,
                currentVersion,
                ResolveReleaseUrl(currentVersion),
                true));
    }

    private void ShowCurrentWhatsNew()
    {
        var currentVersion = _host.CurrentVersion;
        var entries = ChangelogService.GetCurrentEntries(ChangelogService.Bundled, currentVersion);
        WhatsNewRequested?.Invoke(
            this,
            new WhatsNewRequestedEventArgs(
                entries,
                null,
                currentVersion,
                ResolveReleaseUrl(currentVersion),
                false));
    }

    private string? ResolveReleaseUrl(string currentVersion)
    {
        var check = _host.AppUpdateCheck;
        if (check is not null &&
            check.Error is null &&
            check.LatestVersion is not null &&
            AppVersion.Compare(check.LatestVersion, currentVersion) == 0 &&
            !string.IsNullOrWhiteSpace(check.ReleaseUrl))
        {
            return check.ReleaseUrl;
        }

        return _host.GetReleaseUrl(currentVersion);
    }
}

public sealed class WhatsNewRequestedEventArgs : EventArgs
{
    public WhatsNewRequestedEventArgs(
        IReadOnlyList<ChangelogEntry> entries,
        string? previousVersion,
        string currentVersion,
        string? releaseUrl,
        bool isUpdate)
    {
        Entries = entries;
        PreviousVersion = previousVersion;
        CurrentVersion = currentVersion;
        ReleaseUrl = releaseUrl;
        IsUpdate = isUpdate;
    }

    public IReadOnlyList<ChangelogEntry> Entries { get; }
    public string? PreviousVersion { get; }
    public string CurrentVersion { get; }
    public string? ReleaseUrl { get; }
    public bool IsUpdate { get; }
}

public sealed class UpdateAttentionEventArgs : EventArgs
{
    public UpdateAttentionEventArgs(string title, string message)
    {
        Title = title;
        Message = message;
    }

    public string Title { get; }
    public string Message { get; }
}
