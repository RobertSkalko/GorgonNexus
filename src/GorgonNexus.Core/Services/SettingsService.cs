using GorgonNexus.Core.Models;

namespace GorgonNexus.Core.Services;

public sealed class SettingsService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SettingsService()
    {
        AppPaths.EnsureCreated();
        IsFirstRun = !File.Exists(AppPaths.SettingsFile);
        Settings = JsonFile.Read<AppSettings>(AppPaths.SettingsFile) ?? new AppSettings();
        Normalize(Settings);
    }

    public AppSettings Settings { get; private set; }
    public bool IsFirstRun { get; }

    public event EventHandler? Changed;

    public async Task SaveAsync(CancellationToken cancellationToken = default, bool notify = true)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Normalize(Settings);
            await JsonFile.WriteAsync(AppPaths.SettingsFile, Settings, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }

        if (notify)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SaveNow(bool notify = true)
    {
        _gate.Wait();
        try
        {
            Normalize(Settings);
            JsonFile.Write(AppPaths.SettingsFile, Settings);
        }
        finally
        {
            _gate.Release();
        }

        if (notify)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Settings = await JsonFile.ReadAsync<AppSettings>(AppPaths.SettingsFile, cancellationToken) ??
                       new AppSettings();
            Normalize(Settings);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public string GameFolder =>
        string.IsNullOrWhiteSpace(Settings.GameFolder) ? AppPaths.DefaultGameFolder : Settings.GameFolder;

    public string ReportsFolder => AppPaths.GetReportsFolder(GameFolder);

    private static void Normalize(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.GameFolder))
        {
            settings.GameFolder = AppPaths.DefaultGameFolder;
        }

        if (settings.VendorMoneyThreshold < 0)
        {
            settings.VendorMoneyThreshold = 0;
        }

        settings.UpdateOwner = settings.UpdateOwner?.Trim() ?? string.Empty;
        settings.UpdateRepository = settings.UpdateRepository?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(settings.UpdateOwner))
        {
            settings.UpdateOwner = AppSettings.DefaultUpdateOwner;
        }

        if (string.IsNullOrWhiteSpace(settings.UpdateRepository))
        {
            settings.UpdateRepository = AppSettings.DefaultUpdateRepository;
        }
        settings.TrackedWorkOrders ??= new List<string>();
        settings.VendorCategorySelections ??= new Dictionary<string, bool>();
        settings.VendorCategoryMinimums ??= new Dictionary<string, int>();
        settings.VendorCustomItemName = settings.VendorCustomItemName?.Trim() ?? string.Empty;
        settings.LastSeenVersion = settings.LastSeenVersion?.Trim() ?? string.Empty;

        foreach (var key in settings.VendorCategoryMinimums.Keys.ToList())
        {
            if (settings.VendorCategoryMinimums[key] < 0)
            {
                settings.VendorCategoryMinimums[key] = 0;
            }
        }
    }
}
