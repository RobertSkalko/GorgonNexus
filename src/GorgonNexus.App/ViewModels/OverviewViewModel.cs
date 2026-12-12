using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.VendorRoutes.Models;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class OverviewViewModel : ObservableObject
{
    private readonly AppHost _host;
    private string _dataVersion = "No game data";
    private string _dataPath = string.Empty;
    private string _reportsPath = string.Empty;
    private string _lastScan = "Not scanned";
    private string _readyText = "No characters ready";
    private string _vendorResetText = "No vendor data";
    private string _characterSummary = "0 characters";
    private bool _isDataMissing = true;

    public OverviewViewModel(AppHost host)
    {
        _host = host;
        OpenReportsCommand = new RelayCommand(() => OpenFolder(_host.ReportsFolder));
        OpenGameDataCommand = new RelayCommand(() => OpenFolder(_host.GameData?.DataDirectory ?? string.Empty));
        DismissAlertsCommand = new RelayCommand(() => Alerts.Clear());
    }

    public ObservableCollection<OverviewCharacterRow> Characters { get; } = new();
    public ObservableCollection<WorkOrderAlert> Alerts { get; } = new();

    public string DataVersion
    {
        get => _dataVersion;
        set => SetProperty(ref _dataVersion, value);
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

    public string ReadyText
    {
        get => _readyText;
        set => SetProperty(ref _readyText, value);
    }

    public string VendorResetText
    {
        get => _vendorResetText;
        set => SetProperty(ref _vendorResetText, value);
    }

    public string CharacterSummary
    {
        get => _characterSummary;
        set => SetProperty(ref _characterSummary, value);
    }

    public bool IsDataMissing
    {
        get => _isDataMissing;
        set => SetProperty(ref _isDataMissing, value);
    }

    public bool HasAlerts => Alerts.Count > 0;

    public ICommand OpenReportsCommand { get; }
    public ICommand OpenGameDataCommand { get; }
    public ICommand DismissAlertsCommand { get; }

    public void Update(
        AppHost host,
        WorkOrderEvaluation? workOrders,
        VendorRouteResult? vendorRoutes,
        IEnumerable<WorkOrderAlert> alerts)
    {
        DataVersion = host.GameData is null ? "No game data" : $"v{host.GameData.Version}";
        DataPath = host.GameData?.DataDirectory ?? "Not downloaded";
        ReportsPath = host.ReportsFolder;
        LastScan = host.LastScan.ScannedAt == default
            ? "Not scanned"
            : host.LastScan.ScannedAt.ToLocalTime().ToString("g");
        CharacterSummary = $"{host.LastScan.Characters.Count} character{(host.LastScan.Characters.Count == 1 ? string.Empty : "s")} · {host.LastScan.FilesScanned} report files";
        IsDataMissing = host.GameData is null;

        var ready = workOrders?.Characters.Count(value => value.AllEligibleAvailable) ?? 0;
        ReadyText = ready == 0
            ? "No characters ready"
            : $"{ready} character{(ready == 1 ? string.Empty : "s")} ready";

        var reset = vendorRoutes?.FullyResetCharacters.Count ?? 0;
        VendorResetText = reset == 0
            ? "No characters fully reset"
            : $"{reset} character{(reset == 1 ? string.Empty : "s")} fully reset";

        Alerts.Clear();
        foreach (var alert in alerts)
        {
            Alerts.Add(alert);
        }

        OnPropertyChanged(nameof(HasAlerts));

        Characters.Clear();
        var workOrderByCharacter = workOrders?.Characters
            .ToDictionary(
                value => $"{value.CharacterName}\u001f{value.ServerName}",
                value => value,
                StringComparer.OrdinalIgnoreCase) ??
            new Dictionary<string, CharacterWorkOrderStatus>(StringComparer.OrdinalIgnoreCase);
        var vendorByCharacter = vendorRoutes?.ResetStatuses
            .ToDictionary(
                value => $"{value.CharacterName}\u001f{value.ServerName}",
                value => value,
                StringComparer.OrdinalIgnoreCase) ??
            new Dictionary<string, CharacterVendorResetStatus>(StringComparer.OrdinalIgnoreCase);

        foreach (var character in host.LastScan.Characters)
        {
            var key = $"{character.CharacterName}\u001f{character.ServerName}";
            workOrderByCharacter.TryGetValue(key, out var workOrder);
            vendorByCharacter.TryGetValue(key, out var vendor);
            Characters.Add(new OverviewCharacterRow
            {
                CharacterName = character.CharacterName,
                ServerName = character.ServerName,
                IndustryLevel = character.IndustryLevel,
                LastExport = character.Character.TimestampUtc == DateTimeOffset.MinValue
                    ? "Unknown"
                    : character.Character.TimestampUtc.ToLocalTime().ToString("g"),
                WorkOrderSummary = workOrder?.Summary ?? "No work order data",
                VendorSummary = vendor?.Summary ?? "No vendor data",
                IsWorkOrderReady = workOrder?.AllEligibleAvailable ?? false,
                IsVendorReset = vendor?.AllReset ?? false
            });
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

public sealed class OverviewCharacterRow
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public int IndustryLevel { get; init; }
    public string LastExport { get; init; } = string.Empty;
    public string WorkOrderSummary { get; init; } = string.Empty;
    public string VendorSummary { get; init; } = string.Empty;
    public bool IsWorkOrderReady { get; init; }
    public bool IsVendorReset { get; init; }
    public string DisplayName => $"{CharacterName} ({ServerName})";
}
