using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using GorgonNexus.App.Services;
using GorgonNexus.Core.Models;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly DispatcherTimer _reportTimer;
    private readonly DispatcherTimer _backgroundTimer;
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

    public MainViewModel(AppHost host)
    {
        _host = host;
        Overview = new OverviewViewModel(host);
        WorkOrders = new WorkOrdersViewModel(host, RefreshAfterSettingsChangeAsync);
        VendorRoutes = new VendorRoutesViewModel(host);
        Data = new DataViewModel(host, () => RefreshAllAsync(checkGameData: false));
        Settings = new SettingsViewModel(host, OnSettingsSavedAsync);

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
        _backgroundTimer.Tick += async (_, _) => await RefreshAllAsync(checkGameData: true);

        RefreshCommand = new AsyncRelayCommand(() => RefreshAllAsync(checkGameData: false));
        UpdateGameDataCommand = new AsyncRelayCommand(UpdateGameDataAsync);
        CheckAppUpdateCommand = new AsyncRelayCommand(() => CheckAppUpdateAsync(false));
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

    public bool IsNotificationOpen
    {
        get => _isNotificationOpen;
        set => SetProperty(ref _isNotificationOpen, value);
    }

    public bool HasAlerts => Alerts.Count > 0;
    public string LatestAlertMessage => Alerts.FirstOrDefault()?.Message ?? string.Empty;
    public string AlertCountText => $"{Alerts.Count} alert{(Alerts.Count == 1 ? string.Empty : "s")}";
    public string AlertBadgeText => Alerts.Count > 9 ? "9+" : Alerts.Count.ToString();

    public ICommand RefreshCommand { get; }
    public ICommand UpdateGameDataCommand { get; }
    public ICommand CheckAppUpdateCommand { get; }
    public ICommand DismissAlertsCommand { get; }
    public ICommand ShowWorkOrdersCommand { get; }
    public ICommand ShowVendorRoutesCommand { get; }
    public ICommand ExitCommand { get; }

    public event EventHandler? ExitRequested;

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
                return;
            }

            StatusText = $"Gorgon Nexus {check.LatestVersion} is available";

            if (autoInstall && _host.SettingsService.Settings.AutoUpdateApp)
            {
                var download = await _host.DownloadAppUpdateAsync();
                if (download.Downloaded && download.StagedExecutable is not null)
                {
                    StatusText = $"Installing Gorgon Nexus {download.Version}";
                    _host.ApplyAppUpdate(download.StagedExecutable);
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    StatusText = download.Message;
                }
            }
        }
        catch (Exception error)
        {
            StatusText = $"Update check failed: {error.Message}";
        }
    }

    private void UpdateFromHost()
    {
        DataVersionText = _host.DataVersionText;
        CharacterCountText = _host.CharacterCountText;
        ReadyWorkOrderCharacters = _host.WorkOrderEvaluation?.CharactersReady ?? 0;

        WorkOrders.Update(_host.WorkOrderEvaluation, Alerts);
        VendorRoutes.RefreshFromHost();
        FullyResetCharacters = VendorRoutes.FullyResetCharacters;
        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result, Alerts);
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
        WorkOrders.Update(_host.WorkOrderEvaluation, Alerts);
        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result, Alerts);
        StatusText = alert.Message;
    }

    private void DismissAlerts()
    {
        IsNotificationOpen = false;
        Alerts.Clear();
        NotifyAlertProperties();
        WorkOrders.Update(_host.WorkOrderEvaluation, Alerts);
        Overview.Update(_host, _host.WorkOrderEvaluation, VendorRoutes.Result, Alerts);
    }

    private void NotifyAlertProperties()
    {
        OnPropertyChanged(nameof(HasAlerts));
        OnPropertyChanged(nameof(LatestAlertMessage));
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
}
