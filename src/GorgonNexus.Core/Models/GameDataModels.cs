using System.Text.Json.Serialization;

namespace GorgonNexus.Core.Models;

public sealed class ItemRecord
{
    public string Key { get; set; } = string.Empty;
    public int TypeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string InternalName { get; set; } = string.Empty;
    public double Value { get; set; }
    public int IconId { get; set; }
    public int MaxStackSize { get; set; }
    public string? Description { get; set; }
    public List<string> Keywords { get; set; } = new();

    public bool HasKeyword(string keyword) =>
        Keywords.Any(value => string.Equals(value, keyword, StringComparison.OrdinalIgnoreCase));

    public bool HasAnyKeyword(IEnumerable<string> keywords) =>
        keywords.Any(HasKeyword);
}

public sealed class NpcRecord
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Desc { get; set; }
    public string? AreaName { get; set; }
    public string? AreaFriendlyName { get; set; }
    public List<NpcService> Services { get; set; } = new();
}

public sealed class NpcService
{
    public string? Type { get; set; }
    public string? Favor { get; set; }
    public List<string> ItemTypes { get; set; } = new();
    public List<string> CapIncreases { get; set; } = new();
    public List<string> Unlocks { get; set; } = new();
    public List<string> Skills { get; set; } = new();
    public List<string> LevelRange { get; set; } = new();
}

public sealed class QuestRecord
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? InternalName { get; set; }
    public string? Description { get; set; }
    public string? WorkOrderSkill { get; set; }
    public int ReuseTimeDays { get; set; }
    public List<string> Keywords { get; set; } = new();
    public List<QuestObjective> Objectives { get; set; } = new();

    [JsonConverter(typeof(SingleOrArrayConverter<QuestRequirement>))]
    public List<QuestRequirement> Requirements { get; set; } = new();

    public List<QuestReward> Rewards { get; set; } = new();

    public bool IsWorkOrder =>
        Keywords.Any(value => string.Equals(value, "WorkOrder", StringComparison.OrdinalIgnoreCase)) ||
        !string.IsNullOrWhiteSpace(WorkOrderSkill);
}

public sealed class QuestObjective
{
    public string? Type { get; set; }
    public string? Description { get; set; }
    public string? ItemName { get; set; }
    public int Number { get; set; }
}

public sealed class QuestRequirement
{
    public string? T { get; set; }
    public string? Skill { get; set; }

    [JsonConverter(typeof(LenientInt32Converter))]
    public int Level { get; set; }
}

public sealed class QuestReward
{
    public string? T { get; set; }
    public string? Skill { get; set; }
    public double Xp { get; set; }
    public long Amount { get; set; }
    public string? Currency { get; set; }
}

public sealed class SkillRecord
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool Combat { get; set; }
    public int MaxBonusLevels { get; set; }
    public int Id { get; set; }
}

public sealed class AreaRecord
{
    public string Key { get; set; } = string.Empty;
    public string? FriendlyName { get; set; }
    public string? ShortFriendlyName { get; set; }
    public List<string> AdjacentAreas { get; set; } = new();

    public string DisplayName =>
        !string.IsNullOrWhiteSpace(FriendlyName) ? FriendlyName : Key;
}

public sealed class StorageVaultRecord
{
    public string Key { get; set; } = string.Empty;
    public int Id { get; set; }
    public string? Area { get; set; }
    public string? NpcFriendlyName { get; set; }
    public int NumSlots { get; set; }
    public bool HasAssociatedNpc { get; set; }
}

public sealed class GameDataSnapshot
{
    public int Version { get; init; }
    public string DataDirectory { get; init; } = string.Empty;
    public DateTimeOffset LoadedAt { get; init; } = DateTimeOffset.UtcNow;
    public IReadOnlyDictionary<string, ItemRecord> Items { get; init; } =
        new Dictionary<string, ItemRecord>();
    public IReadOnlyDictionary<int, ItemRecord> ItemsByTypeId { get; init; } =
        new Dictionary<int, ItemRecord>();
    public IReadOnlyDictionary<string, ItemRecord> ItemsByInternalName { get; init; } =
        new Dictionary<string, ItemRecord>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, NpcRecord> Npcs { get; init; } =
        new Dictionary<string, NpcRecord>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, QuestRecord> Quests { get; init; } =
        new Dictionary<string, QuestRecord>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, SkillRecord> Skills { get; init; } =
        new Dictionary<string, SkillRecord>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, AreaRecord> Areas { get; init; } =
        new Dictionary<string, AreaRecord>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, StorageVaultRecord> Vaults { get; init; } =
        new Dictionary<string, StorageVaultRecord>(StringComparer.OrdinalIgnoreCase);

    public ItemRecord? FindItemByInternalName(string? internalName)
    {
        if (string.IsNullOrWhiteSpace(internalName))
        {
            return null;
        }

        return ItemsByInternalName.TryGetValue(internalName, out var item) ? item : null;
    }

    public ItemRecord? FindItemByTypeId(int typeId) =>
        ItemsByTypeId.TryGetValue(typeId, out var item) ? item : null;

    public NpcRecord? FindNpc(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return Npcs.TryGetValue(key, out var npc) ? npc : null;
    }

    public QuestRecord? FindQuest(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return Quests.TryGetValue(key, out var quest) ? quest : null;
    }

    public AreaRecord? FindArea(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return Areas.TryGetValue(key, out var area) ? area : null;
    }

    public string AreaName(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return "Unknown area";
        }

        return FindArea(key)?.DisplayName ?? key;
    }
}

public sealed class GameDataUpdateProgress
{
    public int CompletedFiles { get; init; }
    public int TotalFiles { get; init; }
    public string CurrentFile { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public double Percent =>
        TotalFiles == 0 ? 0 : Math.Round(CompletedFiles * 100d / TotalFiles, 1);
}

public sealed class GameDataCheckResult
{
    public int? LocalVersion { get; init; }
    public int? RemoteVersion { get; init; }
    public bool UpdateAvailable { get; init; }
    public bool IsConfigured => RemoteVersion.HasValue;
    public DateTimeOffset CheckedAt { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class GameDataUpdateResult
{
    public bool Updated { get; init; }
    public int Version { get; init; }
    public string DataDirectory { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
