namespace GorgonNexus.WorkOrders.Models;

public sealed class WorkOrderDefinition
{
    public string Key { get; init; } = string.Empty;
    public string InternalName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? ItemInternalName { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public int IndustryLevel { get; init; }
    public string CraftSkill { get; init; } = string.Empty;
    public long GoldReward { get; init; }
    public long IndustryXp { get; init; }
    public string? BoardNpc { get; init; }
    public string? BoardAreaKey { get; init; }
    public string BoardAreaName { get; init; } = string.Empty;
    public int ReuseDays { get; init; }
    public string? Description { get; init; }
    public bool IsBuiltIn { get; init; }
}

public enum WorkOrderAvailability
{
    Available,
    Active,
    Cooldown,
    Ineligible,
    Missing
}

public sealed class WorkOrderStatus
{
    public WorkOrderDefinition Definition { get; init; } = new();
    public WorkOrderAvailability Availability { get; init; }
    public DateTimeOffset? CooldownUntilUtc { get; init; }
    public DateTimeOffset? FirstSeenCompletedUtc { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed class CharacterWorkOrderStatus
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public int IndustryLevel { get; init; }
    public DateTimeOffset LastExportUtc { get; init; }
    public string? AreaName { get; init; }
    public IReadOnlyList<WorkOrderStatus> Statuses { get; init; } = Array.Empty<WorkOrderStatus>();
    public int EligibleCount { get; init; }
    public int AvailableCount { get; init; }
    public bool HasEligible { get; init; }
    public bool AllEligibleAvailable { get; init; }
    public string Summary { get; init; } = string.Empty;
    public string DisplayName => $"{CharacterName} ({ServerName})";
}

public sealed class WorkOrderAlert
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<string> WorkOrderNames { get; init; } = Array.Empty<string>();
    public DateTimeOffset DetectedAt { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class WorkOrderEvaluation
{
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.UtcNow;
    public IReadOnlyList<WorkOrderDefinition> TrackedDefinitions { get; init; } =
        Array.Empty<WorkOrderDefinition>();
    public IReadOnlyList<CharacterWorkOrderStatus> Characters { get; init; } =
        Array.Empty<CharacterWorkOrderStatus>();
    public IReadOnlyList<WorkOrderAlert> NewAlerts { get; init; } = Array.Empty<WorkOrderAlert>();
    public int CharactersReady => Characters.Count(value => value.AllEligibleAvailable);
}

public sealed class WorkOrderItemNeed
{
    public string ItemName { get; init; } = string.Empty;
    public string? ItemInternalName { get; init; }
    public int Quantity { get; init; }
    public int WorkOrderCount { get; init; }
    public int MinIndustryLevel { get; init; }
    public int MaxIndustryLevel { get; init; }
    public IReadOnlyList<string> WorkOrderNames { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> CraftSkills { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> BoardNames { get; init; } = Array.Empty<string>();
    public double ItemValue { get; init; }
}

public sealed class WorkOrderObservation
{
    public string CharacterName { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public string QuestKey { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenCompletedUtc { get; set; }
    public DateTimeOffset CooldownUntilUtc { get; set; }
    public int ReuseDays { get; set; }
}

public sealed class WorkOrderObservationFile
{
    public List<WorkOrderObservation> Entries { get; set; } = new();
}

public sealed class WorkOrderSelectionItem : System.ComponentModel.INotifyPropertyChanged
{
    private bool _isSelected;

    public WorkOrderDefinition Definition { get; init; } = new();

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public bool IsBuiltIn { get; init; }
    public string SearchText =>
        $"{Definition.Name} {Definition.CraftSkill} {Definition.ItemName} {Definition.BoardAreaName}";
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}
