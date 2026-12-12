using System.Globalization;
using System.Text.Json.Serialization;

namespace GorgonNexus.Core.Models;

public sealed class CharacterExport
{
    public string Character { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public string? MostRecentArea { get; set; }
    public string? Timestamp { get; set; }
    public string? Report { get; set; }
    public int ReportVersion { get; set; }
    public string? Race { get; set; }
    public Dictionary<string, CharacterSkill> Skills { get; set; } = new();
    public Dictionary<string, long> RecipeCompletions { get; set; } = new();
    public Dictionary<string, double> CurrentStats { get; set; } = new();
    public Dictionary<string, long> Currencies { get; set; } = new();

    [JsonPropertyName("NPCs")]
    public Dictionary<string, NpcFavor> Npcs { get; set; } = new();

    public List<string> ActiveQuests { get; set; } = new();
    public List<string> CompletedQuests { get; set; } = new();
    public List<string> ActiveWorkOrders { get; set; } = new();
    public List<string> CompletedWorkOrders { get; set; } = new();
    public List<int> TitleIds { get; set; } = new();

    [JsonIgnore]
    public DateTimeOffset TimestampUtc => ParseTimestamp(Timestamp);

    [JsonIgnore]
    public string Identity => $"{Character} / {ServerName}";

    public int SkillLevel(string skill)
    {
        if (Skills.TryGetValue(skill, out var data))
        {
            return data.Level + data.BonusLevels;
        }

        return 0;
    }

    private static DateTimeOffset ParseTimestamp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DateTimeOffset.MinValue;
        }

        var normalized = value.Trim().Replace(' ', 'T');
        if (!normalized.EndsWith('Z') && !normalized.Contains('+', StringComparison.Ordinal))
        {
            normalized += "Z";
        }

        return DateTimeOffset.TryParse(
            normalized,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : DateTimeOffset.MinValue;
    }
}

public sealed class CharacterSkill
{
    public int Level { get; set; }
    public int BonusLevels { get; set; }
    public long XpTowardNextLevel { get; set; }
    public long XpNeededForNextLevel { get; set; }
    public List<string>? Abilities { get; set; }
}

public sealed class NpcFavor
{
    public string? FavorLevel { get; set; }
    public double? Favor { get; set; }
    public long? CouncilsSpent { get; set; }
    public long? CouncilsSpentAtVendor { get; set; }
    public string? VendorResetTime { get; set; }
    public long? GiftsThisWeek { get; set; }
    public string? PlayerNotes { get; set; }

    [JsonIgnore]
    public long EffectiveCouncilsSpent => CouncilsSpent ?? CouncilsSpentAtVendor ?? 0;
}

public sealed class StorageExport
{
    public string Character { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public string? Timestamp { get; set; }
    public string? Report { get; set; }
    public int ReportVersion { get; set; }
    public List<StorageItem> Items { get; set; } = new();

    [JsonIgnore]
    public DateTimeOffset TimestampUtc => ParseTimestamp(Timestamp);

    private static DateTimeOffset ParseTimestamp(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DateTimeOffset.MinValue;
        }

        var normalized = value.Trim().Replace(' ', 'T');
        if (!normalized.EndsWith('Z') && !normalized.Contains('+', StringComparison.Ordinal))
        {
            normalized += "Z";
        }

        return DateTimeOffset.TryParse(
            normalized,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : DateTimeOffset.MinValue;
    }
}

public sealed class StorageItem
{
    [JsonPropertyName("TypeID")]
    public int TypeId { get; set; }

    public string? StorageVault { get; set; }
    public int StackSize { get; set; }
    public double Value { get; set; }
    public string? Name { get; set; }
    public string? PetHusbandryState { get; set; }
}

public sealed class CharacterBundle
{
    public CharacterExport Character { get; init; } = new();
    public StorageExport? Storage { get; init; }
    public string CharacterFile { get; init; } = string.Empty;
    public string? StorageFile { get; init; }
    public string CharacterName => Character.Character;
    public string ServerName => Character.ServerName;
    public string DisplayName => $"{Character.Character} ({Character.ServerName})";
    public int IndustryLevel => Character.SkillLevel("Industry");
}

public sealed class CharacterScanResult
{
    public IReadOnlyList<CharacterBundle> Characters { get; init; } = Array.Empty<CharacterBundle>();
    public string ReportsFolder { get; init; } = string.Empty;
    public int FilesScanned { get; init; }
    public DateTimeOffset ScannedAt { get; init; } = DateTimeOffset.UtcNow;
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
}
