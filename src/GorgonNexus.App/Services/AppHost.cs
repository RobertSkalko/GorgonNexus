using System.IO;
using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;
using GorgonNexus.VendorRoutes;
using GorgonNexus.VendorRoutes.Models;
using GorgonNexus.WorkOrders;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App.Services;

public sealed class AppHost : IDisposable
{
    private FileSystemWatcher? _reportsWatcher;
    private bool _disposed;

    public AppHost()
    {
        SettingsService = new SettingsService();
        Repository = new GameDataRepository();
        GameDataUpdater = new GameDataUpdater(Repository);
        ExportService = new CharacterExportService();
        AppUpdateService = new AppUpdateService();
        VendorRouteService = new VendorRouteService();
        LastScan = new CharacterScanResult();
    }

    public SettingsService SettingsService { get; }
    public GameDataRepository Repository { get; }
    public GameDataUpdater GameDataUpdater { get; }
    public CharacterExportService ExportService { get; }
    public AppUpdateService AppUpdateService { get; }
    public VendorRouteService VendorRouteService { get; }
    public GameDataSnapshot? GameData { get; private set; }
    public WorkOrderCatalog? WorkOrderCatalog { get; private set; }
    public WorkOrderTracker? WorkOrderTracker { get; private set; }
    public CharacterScanResult LastScan { get; private set; }
    public WorkOrderEvaluation? WorkOrderEvaluation { get; private set; }
    public GameDataCheckResult? GameDataCheck { get; private set; }
    public AppUpdateCheck? AppUpdateCheck { get; private set; }
    public string? LastError { get; private set; }

    public string ReportsFolder => SettingsService.ReportsFolder;
    public string CurrentVersion => AppUpdateService.CurrentVersion;
    public bool IsPortableBuild => AppUpdateService.IsPortableBuild;
    public string BuildFlavorText => AppUpdateService.BuildFlavorText;
    public string DataVersionText => GameData is null ? "No game data" : $"v{GameData.Version}";
    public string CharacterCountText => $"{LastScan.Characters.Count} character{(LastScan.Characters.Count == 1 ? string.Empty : "s")}";

    public event EventHandler? ReportsChanged;
    public event EventHandler? StateChanged;
    public event EventHandler<WorkOrderAlert>? WorkOrderAlertRaised;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        AppUpdateService.CleanupStagedUpdates();
        ConfigureReportsWatcher();
        await RefreshExportsAsync(cancellationToken);

        var localVersion = await Repository.ReadLocalVersionAsync(cancellationToken);
        GameData = await Repository.LoadCurrentAsync(cancellationToken);

        if (!localVersion.HasValue || GameData is null)
        {
            await UpdateGameDataAsync(true, null, cancellationToken);
        }
        else if (SettingsService.Settings.AutoUpdateGameData)
        {
            try
            {
                GameDataCheck = await GameDataUpdater.CheckAsync(cancellationToken);
                if (GameDataCheck.UpdateAvailable)
                {
                    await UpdateGameDataAsync(false, null, cancellationToken);
                }
            }
            catch (Exception error)
            {
                LastError = error.Message;
            }
        }

        BuildCatalog();
        await EvaluateWorkOrdersAsync(cancellationToken);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> RefreshExportsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            LastScan = await ExportService.ScanAsync(ReportsFolder, cancellationToken);
            return true;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            return false;
        }
    }

    public async Task<WorkOrderEvaluation?> EvaluateWorkOrdersAsync(
        CancellationToken cancellationToken = default)
    {
        if (WorkOrderTracker is null)
        {
            return null;
        }

        try
        {
            WorkOrderEvaluation = await WorkOrderTracker.EvaluateAsync(
                LastScan.Characters,
                SettingsService.Settings.TrackedWorkOrders,
                cancellationToken);

            foreach (var alert in WorkOrderEvaluation.NewAlerts)
            {
                WorkOrderAlertRaised?.Invoke(this, alert);
            }

            return WorkOrderEvaluation;
        }
        catch (Exception error)
        {
            LastError = error.Message;
            return null;
        }
    }

    public async Task RefreshAllAsync(
        bool checkGameData,
        CancellationToken cancellationToken = default)
    {
        await RefreshExportsAsync(cancellationToken);
        BuildCatalog();

        if (checkGameData)
        {
            try
            {
                GameDataCheck = await GameDataUpdater.CheckAsync(cancellationToken);
                if (SettingsService.Settings.AutoUpdateGameData && GameDataCheck.UpdateAvailable)
                {
                    await UpdateGameDataAsync(false, null, cancellationToken);
                }
            }
            catch (Exception error)
            {
                LastError = error.Message;
            }
        }

        await EvaluateWorkOrdersAsync(cancellationToken);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<GameDataUpdateResult> UpdateGameDataAsync(
        bool force,
        IProgress<GameDataUpdateProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var result = await GameDataUpdater.UpdateAsync(force, progress, cancellationToken);
        GameData = await Repository.LoadCurrentAsync(cancellationToken);
        GameDataCheck = await GameDataUpdater.CheckAsync(cancellationToken);
        BuildCatalog();
        await EvaluateWorkOrdersAsync(cancellationToken);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return result;
    }

    public VendorRouteResult BuildVendorRoutes(VendorRouteQuery query)
    {
        if (GameData is null)
        {
            return new VendorRouteResult
            {
                Query = query
            };
        }

        return VendorRouteService.Build(GameData, LastScan, query);
    }

    public async Task<GameDataCheckResult> CheckGameDataAsync(
        CancellationToken cancellationToken = default)
    {
        GameDataCheck = await GameDataUpdater.CheckAsync(cancellationToken);
        return GameDataCheck;
    }

    public async Task<AppUpdateCheck> CheckAppUpdateAsync(
        CancellationToken cancellationToken = default)
    {
        AppUpdateCheck = await AppUpdateService.CheckAsync(
            SettingsService.Settings.UpdateOwner,
            SettingsService.Settings.UpdateRepository,
            cancellationToken);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return AppUpdateCheck;
    }

    public async Task<AppUpdateDownloadResult> DownloadAppUpdateAsync(
        IProgress<AppUpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (AppUpdateCheck is null)
        {
            return new AppUpdateDownloadResult
            {
                Downloaded = false,
                Message = "Check for updates first."
            };
        }

        return await AppUpdateService.DownloadAsync(AppUpdateCheck, progress, cancellationToken);
    }

    public void ApplyAppUpdate(string stagedExecutable) =>
        AppUpdateService.ApplyAndRestart(stagedExecutable);

    public string GetReleaseUrl(string version)
    {
        var settings = SettingsService.Settings;
        var owner = string.IsNullOrWhiteSpace(settings.UpdateOwner)
            ? AppSettings.DefaultUpdateOwner
            : settings.UpdateOwner;
        var repository = string.IsNullOrWhiteSpace(settings.UpdateRepository)
            ? AppSettings.DefaultUpdateRepository
            : settings.UpdateRepository;
        return $"https://github.com/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/tag/v{Uri.EscapeDataString(AppVersion.Normalize(version))}";
    }

    public async Task SaveLastSeenVersionAsync(
        string version,
        CancellationToken cancellationToken = default)
    {
        var current = SettingsService.Settings.LastSeenVersion;
        if (!string.IsNullOrWhiteSpace(current) && AppVersion.Compare(version, current) <= 0)
        {
            return;
        }

        SettingsService.Settings.LastSeenVersion = AppVersion.Normalize(version);
        await SettingsService.SaveAsync(cancellationToken, notify: false);
    }

    public async Task ApplySettingsAsync(CancellationToken cancellationToken = default)
    {
        ConfigureReportsWatcher();
        await RefreshAllAsync(false, cancellationToken);
    }

    private void BuildCatalog()
    {
        if (GameData is null)
        {
            return;
        }

        WorkOrderCatalog = new WorkOrderCatalog(GameData);
        WorkOrderTracker = new WorkOrderTracker(WorkOrderCatalog);
    }

    private void ConfigureReportsWatcher()
    {
        _reportsWatcher?.Dispose();
        _reportsWatcher = null;

        try
        {
            var folder = ReportsFolder;
            if (!Directory.Exists(folder))
            {
                return;
            }

            _reportsWatcher = new FileSystemWatcher(folder, "*.json")
            {
                NotifyFilter = NotifyFilters.FileName |
                               NotifyFilters.LastWrite |
                               NotifyFilters.Size |
                               NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };

            _reportsWatcher.Created += OnReportsFileChanged;
            _reportsWatcher.Changed += OnReportsFileChanged;
            _reportsWatcher.Deleted += OnReportsFileChanged;
            _reportsWatcher.Renamed += OnReportsFileChanged;
        }
        catch (Exception error)
        {
            LastError = error.Message;
        }
    }

    private void OnReportsFileChanged(object sender, FileSystemEventArgs e)
    {
        ReportsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _reportsWatcher?.Dispose();
    }
}
