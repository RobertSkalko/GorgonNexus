using System.Collections.ObjectModel;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.WorkOrders;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class WorkOrdersViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly Func<Task> _refresh;
    private WorkOrderEvaluation? _evaluation;
    private WorkOrderCharacterRow? _selectedCharacter;
    private string _statusMessage = string.Empty;
    private string _trackedCountText = "0 tracked";
    private string _selectedSummary = "No character selected";

    public WorkOrdersViewModel(AppHost host, Func<Task> refresh)
    {
        _host = host;
        _refresh = refresh;
        OpenPickerCommand = new RelayCommand(() => PickerRequested?.Invoke(this, EventArgs.Empty));
        RemoveCommand = new AsyncRelayCommand(RemoveSelectedAsync, () => SelectedOrder?.CanRemove == true);
        ClearCommand = new AsyncRelayCommand(ClearTrackedAsync, () => HasRemovableOrders);
        DismissAlertsCommand = new RelayCommand(() => Alerts.Clear());
    }

    public ObservableCollection<WorkOrderCharacterRow> Characters { get; } = new();
    public ObservableCollection<WorkOrderRow> Orders { get; } = new();
    public ObservableCollection<WorkOrderItemNeed> ItemNeeds { get; } = new();
    public ObservableCollection<WorkOrderAlert> Alerts { get; } = new();

    public WorkOrderCharacterRow? SelectedCharacter
    {
        get => _selectedCharacter;
        set
        {
            if (SetProperty(ref _selectedCharacter, value))
            {
                RebuildOrders();
                SelectedSummary = value is null ? "No character selected" : value.Status.Summary;
            }
        }
    }

    public WorkOrderRow? SelectedOrder { get; set; }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string TrackedCountText
    {
        get => _trackedCountText;
        set => SetProperty(ref _trackedCountText, value);
    }

    public string SelectedSummary
    {
        get => _selectedSummary;
        set => SetProperty(ref _selectedSummary, value);
    }

    public bool HasCharacters => Characters.Count > 0;
    public bool HasOrders => Orders.Count > 0;
    public bool HasItemNeeds => ItemNeeds.Count > 0;
    public bool HasAlerts => Alerts.Count > 0;
    public bool HasRemovableOrders => Orders.Any(order => order.CanRemove);

    public ICommand OpenPickerCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand DismissAlertsCommand { get; }

    public event EventHandler? PickerRequested;

    public void Update(WorkOrderEvaluation? evaluation, IEnumerable<WorkOrderAlert> alerts)
    {
        _evaluation = evaluation;
        var previous = SelectedCharacter?.Identity;
        Characters.Clear();

        if (evaluation is not null)
        {
            foreach (var character in evaluation.Characters)
            {
                Characters.Add(new WorkOrderCharacterRow(character));
            }
        }

        var selected = Characters.FirstOrDefault(value => value.Identity == previous)
                       ?? Characters.FirstOrDefault(value => value.Status.AllEligibleAvailable)
                       ?? Characters.FirstOrDefault();
        _selectedCharacter = selected;
        OnPropertyChanged(nameof(SelectedCharacter));
        OnPropertyChanged(nameof(HasCharacters));

        Alerts.Clear();
        foreach (var alert in alerts)
        {
            Alerts.Add(alert);
        }

        OnPropertyChanged(nameof(HasAlerts));

        var tracked = evaluation?.TrackedDefinitions ??
                      _host.WorkOrderTracker?.TrackedDefinitions(_host.SettingsService.Settings.TrackedWorkOrders) ??
                      Array.Empty<WorkOrderDefinition>();
        TrackedCountText = $"{tracked.Count} tracked";
        ItemNeeds.Clear();
        if (_host.WorkOrderTracker is not null)
        {
            foreach (var need in _host.WorkOrderTracker.BuildItemSummary(_host.SettingsService.Settings.TrackedWorkOrders))
            {
                ItemNeeds.Add(need);
            }
        }

        RebuildOrders();
        SelectedSummary = selected?.Status.Summary ?? "No character selected";
        OnPropertyChanged(nameof(HasItemNeeds));
        OnPropertyChanged(nameof(HasRemovableOrders));
        OnPropertyChanged(nameof(StatusMessage));
    }

    public async Task AddTrackedAsync(IEnumerable<string> keys)
    {
        var settings = _host.SettingsService.Settings;
        foreach (var key in keys)
        {
            if (!settings.TrackedWorkOrders.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                settings.TrackedWorkOrders.Add(key);
            }
        }

        await _host.SettingsService.SaveAsync();
        StatusMessage = "Work order tracking updated";
        await _refresh();
    }

    private async Task RemoveSelectedAsync()
    {
        if (SelectedOrder is null || !SelectedOrder.CanRemove)
        {
            return;
        }

        await RemoveKeyAsync(SelectedOrder.Definition.Key);
    }

    private async Task ClearTrackedAsync()
    {
        var settings = _host.SettingsService.Settings;
        settings.TrackedWorkOrders.RemoveAll(key =>
            !HellfreezeWorkOrders.Keys.Contains(key, StringComparer.OrdinalIgnoreCase));
        await _host.SettingsService.SaveAsync();
        StatusMessage = "Cleared optional tracked work orders";
        await _refresh();
    }

    private async Task RemoveKeyAsync(string key)
    {
        var settings = _host.SettingsService.Settings;
        settings.TrackedWorkOrders.RemoveAll(value =>
            string.Equals(value, key, StringComparison.OrdinalIgnoreCase));
        await _host.SettingsService.SaveAsync();
        StatusMessage = "Work order removed";
        await _refresh();
    }

    private void RebuildOrders()
    {
        Orders.Clear();
        var statusByKey = SelectedCharacter?.Status.Statuses
            .ToDictionary(
                value => value.Definition.Key,
                value => value,
                StringComparer.OrdinalIgnoreCase) ??
            new Dictionary<string, WorkOrderStatus>(StringComparer.OrdinalIgnoreCase);

        var definitions = _evaluation?.TrackedDefinitions ??
                          _host.WorkOrderTracker?.TrackedDefinitions(_host.SettingsService.Settings.TrackedWorkOrders) ??
                          Array.Empty<WorkOrderDefinition>();

        foreach (var definition in definitions)
        {
            statusByKey.TryGetValue(definition.Key, out var status);
            Orders.Add(new WorkOrderRow(definition, status));
        }

        OnPropertyChanged(nameof(HasOrders));
        OnPropertyChanged(nameof(HasRemovableOrders));
    }
}

public sealed class WorkOrderCharacterRow
{
    public WorkOrderCharacterRow(CharacterWorkOrderStatus status)
    {
        Status = status;
    }

    public CharacterWorkOrderStatus Status { get; }
    public string Identity => $"{Status.CharacterName}\u001f{Status.ServerName}";
    public string CharacterName => Status.CharacterName;
    public string ServerName => Status.ServerName;
    public string DisplayName => Status.DisplayName;
    public int IndustryLevel => Status.IndustryLevel;
    public string LastExport => Status.LastExportUtc == DateTimeOffset.MinValue
        ? "Unknown export time"
        : $"Exported {Status.LastExportUtc.ToLocalTime():g}";
    public string AreaName => Status.AreaName ?? "Unknown area";
    public bool IsReady => Status.AllEligibleAvailable;
    public string ReadyText => IsReady ? "READY" : $"{Status.AvailableCount}/{Status.EligibleCount}";
    public string Summary => Status.Summary;
}

public sealed class WorkOrderRow
{
    public WorkOrderRow(WorkOrderDefinition definition, WorkOrderStatus? status)
    {
        Definition = definition;
        Status = status;
    }

    public WorkOrderDefinition Definition { get; }
    public WorkOrderStatus? Status { get; }
    public string Name => Definition.Name;
    public string CraftSkill => Definition.CraftSkill;
    public int IndustryLevel => Definition.IndustryLevel;
    public string ItemName => Definition.ItemName;
    public int Quantity => Definition.Quantity;
    public string Board => Definition.BoardAreaName;
    public string BoardNpc => Definition.BoardNpc ?? string.Empty;
    public long GoldReward => Definition.GoldReward;
    public long IndustryXp => Definition.IndustryXp;
    public bool IsBuiltIn => Definition.IsBuiltIn;
    public bool CanRemove => !Definition.IsBuiltIn;
    public WorkOrderAvailability Availability =>
        Status?.Availability ?? WorkOrderAvailability.Missing;
    public string StatusText => Availability switch
    {
        WorkOrderAvailability.Available => "Available",
        WorkOrderAvailability.Active => "Active",
        WorkOrderAvailability.Cooldown => "Cooldown",
        WorkOrderAvailability.Ineligible => "Level too low",
        _ => "Unknown"
    };
    public string Reason => Status?.Reason ?? "No data for this character";
    public string CooldownText => Status?.CooldownUntilUtc is { } value
        ? $"until {value.ToLocalTime():g}"
        : string.Empty;
}
