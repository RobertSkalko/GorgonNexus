namespace GorgonNexus.Core.Models;

public sealed class AppSettings
{
    public const string DefaultUpdateOwner = "RobertSkalko";
    public const string DefaultUpdateRepository = "GorgonNexus";

    public string GameFolder { get; set; } = string.Empty;
    public bool AutoUpdateGameData { get; set; } = true;
    public bool AutoUpdateApp { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartMaximized { get; set; } = true;
    public bool StartMinimized { get; set; }
    public string UpdateOwner { get; set; } = DefaultUpdateOwner;
    public string UpdateRepository { get; set; } = DefaultUpdateRepository;
    public int VendorMoneyThreshold { get; set; } = 3000;
    public Dictionary<string, bool> VendorCategorySelections { get; set; } = new();
    public Dictionary<string, int> VendorCategoryMinimums { get; set; } = new();
    public string VendorCustomItemName { get; set; } = string.Empty;
    public List<string> TrackedWorkOrders { get; set; } = new();
    public string LastSeenVersion { get; set; } = string.Empty;
    public DateTimeOffset? LastGameDataCheckUtc { get; set; }
    public DateTimeOffset? LastAppUpdateCheckUtc { get; set; }
}

public sealed class AppUpdateCheck
{
    public string CurrentVersion { get; init; } = string.Empty;
    public string? LatestVersion { get; init; }
    public bool IsConfigured { get; init; }
    public bool UpdateAvailable { get; init; }
    public string? AssetName { get; init; }
    public string? AssetUrl { get; init; }
    public string? AssetSha256 { get; init; }
    public string? ChecksumsUrl { get; init; }
    public string? ReleaseUrl { get; init; }
    public string? Notes { get; init; }
    public string? Error { get; init; }
    public DateTimeOffset CheckedAt { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class AppUpdateDownloadResult
{
    public bool Downloaded { get; init; }
    public string? StagedExecutable { get; init; }
    public string? Version { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class AppUpdateDownloadProgress
{
    public string? Version { get; init; }
    public long BytesReceived { get; init; }
    public long? TotalBytes { get; init; }

    public double? Percent => TotalBytes is > 0
        ? Math.Clamp(BytesReceived * 100d / TotalBytes.Value, 0, 100)
        : null;
}
