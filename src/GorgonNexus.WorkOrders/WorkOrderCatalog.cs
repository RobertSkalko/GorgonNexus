using GorgonNexus.Core.Models;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.WorkOrders;

public sealed class WorkOrderCatalog
{
    private static readonly IReadOnlyDictionary<string, string> BoardAreaFallbacks =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Irkima"] = "AreaCasino",
            ["Sheyna"] = "AreaRahu",
            ["Fitz the Boatman"] = "AreaSerbule",
            ["Ogamboe"] = "AreaFaeRealm1",
            ["Thimble Pete"] = "AreaEltibule",
            ["Viedesi"] = "AreaSunVale",
            ["Gremix"] = "AreaDesert1",
            ["Laura Neth"] = "AreaKurMountains",
            ["Korbok"] = "AreaVidaria"
        };

    public WorkOrderCatalog(GameDataSnapshot gameData)
    {
        GameData = gameData;
        Definitions = gameData.Quests.Values
            .Where(quest => quest.IsWorkOrder)
            .Select(BuildDefinition)
            .Where(definition => !string.IsNullOrWhiteSpace(definition.Name))
            .OrderBy(definition => definition.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(definition => definition.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        ByKey = Definitions.ToDictionary(
            definition => definition.Key,
            definition => definition,
            StringComparer.OrdinalIgnoreCase);
    }

    public GameDataSnapshot GameData { get; }
    public IReadOnlyList<WorkOrderDefinition> Definitions { get; }
    public IReadOnlyDictionary<string, WorkOrderDefinition> ByKey { get; }

    public WorkOrderDefinition? Find(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        return ByKey.TryGetValue(key, out var definition) ? definition : null;
    }

    public WorkOrderDefinition? FindHellfreeze(string key) =>
        HellfreezeWorkOrders.Keys.Contains(key, StringComparer.OrdinalIgnoreCase)
            ? Find(key) is { } definition
                ? new WorkOrderDefinition
                {
                    Key = definition.Key,
                    InternalName = definition.InternalName,
                    Name = definition.Name,
                    ItemInternalName = definition.ItemInternalName,
                    ItemName = definition.ItemName,
                    Quantity = definition.Quantity,
                    IndustryLevel = definition.IndustryLevel,
                    CraftSkill = definition.CraftSkill,
                    GoldReward = definition.GoldReward,
                    IndustryXp = definition.IndustryXp,
                    BoardNpc = definition.BoardNpc,
                    BoardAreaKey = definition.BoardAreaKey,
                    BoardAreaName = definition.BoardAreaName,
                    ReuseDays = definition.ReuseDays,
                    Description = definition.Description,
                    IsBuiltIn = true
                }
                : null
            : null;

    public IReadOnlyList<WorkOrderDefinition> ResolveTracked(IEnumerable<string> trackedKeys)
    {
        var keys = new HashSet<string>(HellfreezeWorkOrders.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var key in trackedKeys)
        {
            keys.Add(key);
        }

        return keys
            .Select(Find)
            .Where(definition => definition is not null)
            .Select(definition => definition!)
            .OrderBy(definition => definition.CraftSkill, StringComparer.OrdinalIgnoreCase)
            .ThenBy(definition => definition.IndustryLevel)
            .ThenBy(definition => definition.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private WorkOrderDefinition BuildDefinition(QuestRecord quest)
    {
        var collect = quest.Objectives.FirstOrDefault(objective =>
            string.Equals(objective.Type, "Collect", StringComparison.OrdinalIgnoreCase));
        var deliver = quest.Objectives.FirstOrDefault(objective =>
            string.Equals(objective.Type, "Scripted", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(objective.Description) &&
            objective.Description.StartsWith("Deliver to ", StringComparison.OrdinalIgnoreCase));

        var boardNpc = deliver?.Description?["Deliver to ".Length..].Trim();
        var boardAreaKey = ResolveBoardArea(boardNpc);
        var itemInternal = collect?.ItemName;
        var item = GameData.FindItemByInternalName(itemInternal);
        var industryRequirement = quest.Requirements.FirstOrDefault(requirement =>
            string.Equals(requirement.Skill, "Industry", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(requirement.T, "MinSkillLevel", StringComparison.OrdinalIgnoreCase));

        var gold = quest.Rewards
            .Where(reward => string.Equals(reward.T, "WorkOrderCurrency", StringComparison.OrdinalIgnoreCase))
            .Sum(reward => reward.Amount);

        var xp = quest.Rewards
            .Where(reward => string.Equals(reward.T, "SkillXp", StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(reward.Skill, "Industry", StringComparison.OrdinalIgnoreCase))
            .Sum(reward => reward.Xp);

        var craftSkill = string.IsNullOrWhiteSpace(quest.WorkOrderSkill) ||
                         string.Equals(quest.WorkOrderSkill, "Unknown", StringComparison.OrdinalIgnoreCase)
            ? "General"
            : quest.WorkOrderSkill;

        return new WorkOrderDefinition
        {
            Key = quest.Key,
            InternalName = quest.InternalName ?? string.Empty,
            Name = quest.Name,
            ItemInternalName = itemInternal,
            ItemName = item?.Name ?? itemInternal ?? "Unknown item",
            Quantity = collect?.Number ?? 0,
            IndustryLevel = industryRequirement?.Level ?? 0,
            CraftSkill = craftSkill,
            GoldReward = gold,
            IndustryXp = (long)xp,
            BoardNpc = boardNpc,
            BoardAreaKey = boardAreaKey,
            BoardAreaName = GameData.AreaName(boardAreaKey),
            ReuseDays = quest.ReuseTimeDays > 0 ? quest.ReuseTimeDays : 30,
            Description = quest.Description,
            IsBuiltIn = HellfreezeWorkOrders.Keys.Contains(quest.Key, StringComparer.OrdinalIgnoreCase)
        };
    }

    private string? ResolveBoardArea(string? boardNpc)
    {
        if (string.IsNullOrWhiteSpace(boardNpc))
        {
            return null;
        }

        var npc = GameData.Npcs.Values.FirstOrDefault(value =>
            string.Equals(value.Name, boardNpc, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(npc?.AreaName))
        {
            return npc.AreaName;
        }

        return BoardAreaFallbacks.TryGetValue(boardNpc, out var fallback) ? fallback : null;
    }
}
