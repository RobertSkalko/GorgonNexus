namespace GorgonNexus.VendorRoutes.Models;

public enum SellCategory
{
    Books,
    Gear,
    Jewelry,
    Potions,
    Skins,
    Skulls,
    Custom
}

public enum VendorDealQuality
{
    Excellent,
    Good,
    Fair,
    Poor
}

public enum VendorPriority
{
    High,
    Normal,
    Low
}

public sealed class VendorCategoryProfile
{
    public SellCategory Category { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> ItemKeywords { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ExcludedItemKeywords { get; init; } = Array.Empty<string>();
    public bool MatchesItem(IEnumerable<string> keywords) =>
        keywords.Any(keyword =>
            ItemKeywords.Contains(keyword, StringComparer.OrdinalIgnoreCase)) &&
        !keywords.Any(keyword =>
            ExcludedItemKeywords.Contains(keyword, StringComparer.OrdinalIgnoreCase));
}

public sealed class VendorOffer
{
    public SellCategory Category { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public bool IsSelected { get; init; }
    public int WeeklyPool { get; init; }
    public int MaxSaleValue { get; init; }
    public int Available { get; init; }
    public double Score { get; init; }
    public VendorDealQuality Quality { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string CapDisplay => $"up to {MaxSaleValue:N0}/item";
}

public sealed class VendorRoute
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public string NpcKey { get; init; } = string.Empty;
    public string NpcName { get; init; } = string.Empty;
    public string AreaKey { get; init; } = string.Empty;
    public string AreaName { get; init; } = string.Empty;
    public string FavorTier { get; init; } = "Neutral";
    public int VendorMoneyAvailable { get; init; }
    public int VendorMoneyCap { get; init; }
    public DateTimeOffset? ResetAtUtc { get; init; }
    public bool ResetElapsed { get; init; }
    public VendorPriority Priority { get; init; }
    public IReadOnlyList<VendorOffer> Offers { get; init; } = Array.Empty<VendorOffer>();
    public string AcceptedTypesDisplay { get; init; } = string.Empty;
    public int BestMaxSaleValue { get; init; }
    public double BestScore { get; init; }
    public VendorDealQuality BestQuality { get; init; }
    public string CharacterDisplay => $"{CharacterName} ({ServerName})";
    public string MoneyDisplay => $"{VendorMoneyAvailable:N0} / {VendorMoneyCap:N0}";
    public string MaxSaleDisplay => $"up to {BestMaxSaleValue:N0} per item";
    public string ResetText { get; init; } = "No reset timer";
}

public sealed class VendorZoneGroup
{
    public string AreaKey { get; init; } = string.Empty;
    public string AreaName { get; init; } = string.Empty;
    public IReadOnlyList<VendorRoute> Routes { get; init; } = Array.Empty<VendorRoute>();
    public int VendorCount => Routes.Count;
    public int CharacterCount => Routes.Select(route => route.CharacterDisplay)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Count();
}

public sealed class CharacterVendorResetStatus
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public int VendorsWithActivity { get; init; }
    public int ActiveTimers { get; init; }
    public bool AllReset { get; init; }
    public DateTimeOffset? NextResetUtc { get; init; }
    public string Summary { get; init; } = string.Empty;
    public string DisplayName => $"{CharacterName} ({ServerName})";
}

public sealed class VendorCharacterSummary
{
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public int RouteCount { get; init; }
    public bool AllReset { get; init; }
    public string ResetSummary { get; init; } = string.Empty;
    public string DisplayName => $"{CharacterName} ({ServerName})";
}

public sealed class VendorRouteQuery
{
    public HashSet<SellCategory> Categories { get; init; } = new()
    {
        SellCategory.Books,
        SellCategory.Gear
    };

    public int MinimumVendorMoney { get; init; } = 3000;
    public Dictionary<SellCategory, int> MinimumCategoryValue { get; init; } = new();
    public int? CustomItemTypeId { get; init; }
    public string? CustomItemName { get; init; }
}

public sealed class VendorRouteResult
{
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.UtcNow;
    public VendorRouteQuery Query { get; init; } = new();
    public IReadOnlyList<VendorZoneGroup> Zones { get; init; } = Array.Empty<VendorZoneGroup>();
    public IReadOnlyList<CharacterVendorResetStatus> ResetStatuses { get; init; } =
        Array.Empty<CharacterVendorResetStatus>();
    public IReadOnlyList<VendorCharacterSummary> Characters { get; init; } =
        Array.Empty<VendorCharacterSummary>();
    public int RouteCount => Zones.Sum(zone => zone.Routes.Count);
    public IReadOnlyList<CharacterVendorResetStatus> FullyResetCharacters =>
        ResetStatuses.Where(status => status.AllReset && status.VendorsWithActivity > 0).ToList();
}

public sealed class VendorCategorySelection
{
    public SellCategory Category { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsSelected { get; set; }
    public int MinimumValue { get; set; }
}

public sealed class VendorBuyTier
{
    public string Tier { get; init; } = string.Empty;
    public int WeeklyPool { get; init; }
    public IReadOnlyList<string> ItemTypes { get; init; } = Array.Empty<string>();
    public bool BuysEverything => ItemTypes.Count == 0;
    public double MaxSaleFraction => BuysEverything ? 0.25 : 0.02;
}

public sealed class VendorBuyProfile
{
    public int TierRank { get; init; }
    public string Tier { get; init; } = string.Empty;
    public IReadOnlyList<VendorBuyTier> Tiers { get; init; } = Array.Empty<VendorBuyTier>();
    public IReadOnlyList<string> AcceptedTypes { get; init; } = Array.Empty<string>();

    public VendorBuyTier? TierFor(IEnumerable<string> categoryKeywords)
    {
        var keywords = categoryKeywords.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var typed = Tiers
            .Where(tier => tier.ItemTypes.Any(type => keywords.Contains(type)))
            .OrderByDescending(tier => tier.WeeklyPool)
            .FirstOrDefault();

        return typed ?? Tiers.FirstOrDefault(tier => tier.BuysEverything);
    }

    public int? WeeklyPoolFor(IEnumerable<string> categoryKeywords) =>
        TierFor(categoryKeywords)?.WeeklyPool;
}
