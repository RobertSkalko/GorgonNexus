using System.Text;
using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;
using GorgonNexus.VendorRoutes.Models;

namespace GorgonNexus.VendorRoutes;

public sealed class VendorRouteService
{
    public static readonly TimeSpan VendorResetDuration = TimeSpan.FromHours(168);

    private static readonly IReadOnlyDictionary<string, int> TierRanks =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Neutral"] = 0,
            ["Despised"] = 1,
            ["Comfortable"] = 2,
            ["Friends"] = 3,
            ["CloseFriends"] = 4,
            ["BestFriends"] = 5,
            ["LikeFamily"] = 6,
            ["SoulMates"] = 7
        };

    private static readonly HashSet<string> ArmorSubtypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ClothArmor",
        "LeatherArmor",
        "MetalArmor"
    };

    private static readonly HashSet<string> BroadArmorTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Armor",
        "ArmorOrShield",
        "Equipment"
    };

    public VendorRouteResult Build(
        GameDataSnapshot data,
        CharacterScanResult scan,
        VendorRouteQuery query,
        DateTimeOffset? now = null)
    {
        var current = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var selectedCategories = query.Categories.Count > 0
            ? query.Categories.ToHashSet()
            : new HashSet<SellCategory> { SellCategory.Books, SellCategory.Gear };

        var effectiveQuery = new VendorRouteQuery
        {
            Categories = selectedCategories,
            MinimumVendorMoney = Math.Max(0, query.MinimumVendorMoney),
            MinimumCategoryValue = new Dictionary<SellCategory, int>(query.MinimumCategoryValue)
        };

        var customItem = ResolveCustomItem(data, query);
        var signatures = SellCategoryCatalog.BuildSignatures(
            data.ItemsByTypeId.Values,
            CollectVendorTypes(data),
            customItem);
        var rarity = BuildRarity(data, signatures);
        var routes = new List<VendorRoute>();

        foreach (var character in scan.Characters)
        {
            foreach (var npc in data.Npcs.Values)
            {
                var service = npc.Services.FirstOrDefault(value =>
                    string.Equals(value.Type, "Store", StringComparison.OrdinalIgnoreCase) &&
                    value.CapIncreases.Count > 0);

                if (service is null)
                {
                    continue;
                }

                var favor = FindFavor(character.Character, npc);
                var tier = favor?.FavorLevel ?? service.Favor ?? "Neutral";
                var buyProfile = BuildBuyProfile(service, tier);
                if (buyProfile.AcceptedTypes.Count == 0 && buyProfile.Tiers.Count == 0)
                {
                    continue;
                }

                var maxSaleMultiplier = MaxSaleMultiplier(character.Character);
                var spent = favor?.EffectiveCouncilsSpent ?? 0;
                var resetAt = TimeParsing.ParseUtc(favor?.VendorResetTime);
                if (!resetAt.HasValue &&
                    spent > 0 &&
                    character.Character.TimestampUtc > DateTimeOffset.MinValue)
                {
                    resetAt = character.Character.TimestampUtc + VendorResetDuration;
                }

                var resetElapsed = resetAt.HasValue && resetAt.Value <= current;
                var acceptedProfiles = SellCategoryCatalog
                    .MatchVendorTypes(buyProfile.AcceptedTypes, signatures)
                    .Concat(buyProfile.Tiers.Any(value => value.BuysEverything)
                        ? SellCategoryCatalog.All
                        : Array.Empty<VendorCategoryProfile>())
                    .DistinctBy(profile => profile.Category)
                    .Where(profile => buyProfile.TierFor(signatures[profile.Category]) is not null)
                    .ToList();

                if (acceptedProfiles.Count == 0)
                {
                    continue;
                }

                var offers = acceptedProfiles.ToDictionary(
                    profile => profile.Category,
                    profile => BuildOffer(
                        profile,
                        buyProfile,
                        signatures,
                        customItem?.Name,
                        spent,
                        resetElapsed,
                        rarity,
                        acceptedProfiles,
                        maxSaleMultiplier,
                        isSelected: selectedCategories.Contains(profile.Category)));

                var selectedProfiles = acceptedProfiles
                    .Where(profile => selectedCategories.Contains(profile.Category))
                    .Where(profile =>
                    {
                        var offer = offers[profile.Category];
                        var minimum = effectiveQuery.MinimumCategoryValue.GetValueOrDefault(profile.Category);
                        return offer.MaxSaleValue >= minimum;
                    })
                    .ToList();

                if (selectedProfiles.Count == 0)
                {
                    continue;
                }

                var selectedOffers = selectedProfiles
                    .Select(profile => offers[profile.Category])
                    .ToList();

                var bestOffer = selectedOffers
                    .OrderByDescending(offer => offer.Available)
                    .ThenByDescending(offer => offer.MaxSaleValue)
                    .First();

                if (bestOffer.Available < effectiveQuery.MinimumVendorMoney)
                {
                    continue;
                }

                var allOffers = acceptedProfiles
                    .Select(profile => offers[profile.Category])
                    .OrderByDescending(offer => offer.IsSelected)
                    .ThenByDescending(offer => offer.Score)
                    .ToList();

                var selectedBest = allOffers
                    .Where(offer => offer.IsSelected)
                    .OrderByDescending(offer => offer.Score)
                    .ThenByDescending(offer => offer.Available)
                    .First();

                routes.Add(new VendorRoute
                {
                    CharacterName = character.CharacterName,
                    ServerName = character.ServerName,
                    NpcKey = npc.Key,
                    NpcName = npc.Name,
                    AreaKey = npc.AreaName ?? string.Empty,
                    AreaName = ResolveAreaName(data, npc),
                    FavorTier = tier,
                    VendorMoneyAvailable = bestOffer.Available,
                    VendorMoneyCap = bestOffer.WeeklyPool,
                    BestMaxSaleValue = selectedBest.MaxSaleValue,
                    ResetAtUtc = resetAt,
                    ResetElapsed = resetElapsed,
                    Priority = ComputePriority(
                        bestOffer.Available,
                        bestOffer.WeeklyPool,
                        resetAt.HasValue && resetAt.Value > current),
                    Offers = allOffers,
                    AcceptedTypesDisplay = FormatAcceptedTypes(buyProfile.AcceptedTypes),
                    ResetText = FormatResetText(resetAt, current),
                    BestScore = selectedBest.Score,
                    BestQuality = selectedBest.Quality
                });
            }
        }

        var zones = routes
            .GroupBy(route => route.AreaKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => new VendorZoneGroup
            {
                AreaKey = group.Key,
                AreaName = group.First().AreaName,
                Routes = group
                    .OrderByDescending(route => route.BestScore)
                    .ThenByDescending(route => route.VendorMoneyAvailable)
                    .ThenBy(route => route.NpcName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(route => route.CharacterName, StringComparer.OrdinalIgnoreCase)
                    .ToList()
            })
            .OrderByDescending(zone => zone.Routes.Max(route => route.BestScore))
            .ThenByDescending(zone => zone.Routes.Sum(route => route.VendorMoneyAvailable))
            .ThenBy(zone => zone.AreaName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var resetStatuses = scan.Characters
            .Select(character => BuildResetStatus(character, current))
            .OrderByDescending(status => status.AllReset)
            .ThenBy(status => status.CharacterName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var characterSummaries = scan.Characters
            .Select(character =>
            {
                var key = $"{character.CharacterName}\u001f{character.ServerName}";
                var reset = resetStatuses.FirstOrDefault(status =>
                    string.Equals(
                        $"{status.CharacterName}\u001f{status.ServerName}",
                        key,
                        StringComparison.OrdinalIgnoreCase));
                return new VendorCharacterSummary
                {
                    CharacterName = character.CharacterName,
                    ServerName = character.ServerName,
                    RouteCount = routes.Count(route =>
                        string.Equals(
                            $"{route.CharacterName}\u001f{route.ServerName}",
                            key,
                            StringComparison.OrdinalIgnoreCase)),
                    AllReset = reset?.AllReset ?? false,
                    ResetSummary = reset?.Summary ?? "No vendor data"
                };
            })
            .OrderByDescending(summary => summary.RouteCount)
            .ThenBy(summary => summary.CharacterName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new VendorRouteResult
        {
            GeneratedAt = current,
            Query = effectiveQuery,
            Zones = zones,
            ResetStatuses = resetStatuses,
            Characters = characterSummaries
        };
    }

    public IReadOnlyList<VendorCategorySelection> BuildCategorySelections(VendorRouteQuery query)
    {
        return SellCategoryCatalog.All
            .Select(profile => new VendorCategorySelection
            {
                Category = profile.Category,
                Name = profile.Name,
                Description = profile.Description,
                IsSelected = query.Categories.Contains(profile.Category),
                MinimumValue = query.MinimumCategoryValue.GetValueOrDefault(profile.Category)
            })
            .ToList();
    }

    private static VendorOffer BuildOffer(
        VendorCategoryProfile profile,
        VendorBuyProfile buyProfile,
        IReadOnlyDictionary<SellCategory, HashSet<string>> signatures,
        string? customItemName,
        long spent,
        bool resetElapsed,
        IReadOnlyDictionary<SellCategory, int> rarity,
        IReadOnlyList<VendorCategoryProfile> acceptedProfiles,
        double maxSaleMultiplier,
        bool isSelected)
    {
        var tier = buyProfile.TierFor(signatures[profile.Category]);
        var weeklyPool = tier?.WeeklyPool ?? 0;
        var maxSaleValue = CalculateMaxSaleValue(tier, maxSaleMultiplier);
        var available = CalculateAvailable(weeklyPool, spent, resetElapsed);
        var count = rarity.GetValueOrDefault(profile.Category);
        var score = ScoreCategory(profile, count, acceptedProfiles, rarity);
        var quality = QualityFor(score);
        var displayName = profile.Category == SellCategory.Custom &&
                          !string.IsNullOrWhiteSpace(customItemName)
            ? customItemName
            : profile.Name;
        var rarerAlternatives = acceptedProfiles
            .Where(other => other.Category != profile.Category)
            .Where(other => rarity.GetValueOrDefault(other.Category) < count)
            .Select(other => other.Name)
            .ToList();

        var reason = !isSelected
            ? "Not part of your current sell plan."
            : rarerAlternatives.Count > 0
                ? $"This vendor also buys rarer {string.Join(", ", rarerAlternatives)}. Selling {displayName.ToLowerInvariant()} here uses up capacity better spent on those."
                : count <= 2
                    ? $"Only {count} vendor{(count == 1 ? string.Empty : "s")} buy {displayName.ToLowerInvariant()}."
                    : score >= 0.7
                        ? $"Few vendors buy {displayName.ToLowerInvariant()}; this is a strong match."
                        : score >= 0.45
                            ? $"A reasonable place to sell {displayName.ToLowerInvariant()}."
                            : $"Common category; safe to sell here but easy to replace.";

        return new VendorOffer
        {
            Category = profile.Category,
            CategoryName = profile.Category == SellCategory.Custom
                ? displayName
                : FormatOfferName(profile, buyProfile.AcceptedTypes),
            IsSelected = isSelected,
            WeeklyPool = weeklyPool,
            MaxSaleValue = maxSaleValue,
            Available = available,
            Score = Math.Round(score, 3),
            Quality = quality,
            Reason = reason
        };
    }

    private static int CalculateMaxSaleValue(VendorBuyTier? tier, double multiplier)
    {
        if (tier is null || tier.WeeklyPool <= 0)
        {
            return 0;
        }

        var value = tier.WeeklyPool * tier.MaxSaleFraction * multiplier;
        return (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    private static VendorPriority ComputePriority(
        int available,
        int pool,
        bool hasActiveTimer)
    {
        if (pool <= 0)
        {
            return VendorPriority.Normal;
        }

        if (!hasActiveTimer)
        {
            return VendorPriority.High;
        }

        return available < pool * 0.2
            ? VendorPriority.Low
            : VendorPriority.Normal;
    }

    private static string FormatResetText(DateTimeOffset? resetAt, DateTimeOffset now)
    {
        if (!resetAt.HasValue)
        {
            return "No reset timer";
        }

        var remaining = resetAt.Value - now;
        return remaining <= TimeSpan.Zero
            ? "Reset available now"
            : $"Resets in {FormatRemaining(remaining)}";
    }

    private static string FormatRemaining(TimeSpan remaining)
    {
        if (remaining.TotalDays >= 1)
        {
            return $"{(int)remaining.TotalDays}d";
        }

        if (remaining.TotalHours >= 1)
        {
            return $"{(int)remaining.TotalHours}h";
        }

        return $"{Math.Max(1, (int)remaining.TotalMinutes)}m";
    }

    private static string FormatAcceptedTypes(IReadOnlyList<string> acceptedTypes)
    {
        if (acceptedTypes.Count == 0)
        {
            return "everything";
        }

        var armorMaterials = RestrictedArmorMaterials(acceptedTypes);
        var parts = new List<string>();
        if (armorMaterials is not null)
        {
            parts.Add($"Armor ({armorMaterials} only)");
        }

        parts.AddRange(acceptedTypes
            .Where(type => !ArmorSubtypes.Contains(type))
            .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
            .Select(HumanizeType));

        return string.Join(", ", parts);
    }

    private static string FormatOfferName(
        VendorCategoryProfile profile,
        IReadOnlyList<string> acceptedTypes)
    {
        if (profile.Category != SellCategory.Gear)
        {
            return profile.Name;
        }

        var armorMaterials = RestrictedArmorMaterials(acceptedTypes);
        return armorMaterials is null
            ? profile.Name
            : $"{profile.Name} ({armorMaterials} only)";
    }

    private static string? RestrictedArmorMaterials(IReadOnlyList<string> acceptedTypes)
    {
        var restrictedArmor = acceptedTypes.Where(ArmorSubtypes.Contains).ToList();
        if (restrictedArmor.Count == 0 || acceptedTypes.Any(BroadArmorTypes.Contains))
        {
            return null;
        }

        return string.Join(
            ", ",
            restrictedArmor
                .Select(type => type[..^"Armor".Length])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value, StringComparer.OrdinalIgnoreCase));
    }

    private static string HumanizeType(string type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return type;
        }

        var builder = new StringBuilder(type.Length + 4);
        for (var index = 0; index < type.Length; index++)
        {
            var current = type[index];
            if (current == '_')
            {
                builder.Append(' ');
                continue;
            }

            if (index > 0 &&
                char.IsUpper(current) &&
                !char.IsUpper(type[index - 1]) &&
                type[index - 1] != ' ')
            {
                builder.Append(' ');
            }

            builder.Append(current);
        }

        return builder.ToString();
    }

    private static double MaxSaleMultiplier(CharacterExport character)
    {
        var value = character.CurrentStats.GetValueOrDefault("NPC_MOD_MAXSALESVALUE", 1);
        return value > 0 ? value : 1;
    }

    private static int CalculateAvailable(int cap, long spent, bool resetElapsed)
    {
        if (cap <= 0)
        {
            return 0;
        }

        if (resetElapsed || spent <= 0)
        {
            return cap;
        }

        return (int)Math.Max(0, cap - spent);
    }

    private static double ScoreCategory(
        VendorCategoryProfile profile,
        int vendorCount,
        IReadOnlyList<VendorCategoryProfile> acceptedProfiles,
        IReadOnlyDictionary<SellCategory, int> rarity)
    {
        var counts = rarity.Values.ToList();
        var min = counts.Min();
        var max = counts.Max();
        var rarityScore = max <= min ? 1 : 1 - (vendorCount - min) / (double)(max - min);
        var rarerAlternatives = acceptedProfiles
            .Where(other => other.Category != profile.Category)
            .Count(other => rarity.GetValueOrDefault(other.Category) < vendorCount);
        var score = rarityScore - rarerAlternatives * 0.22;
        return Math.Clamp(score, 0, 1);
    }

    private static VendorDealQuality QualityFor(double score) =>
        score >= 0.72 ? VendorDealQuality.Excellent :
        score >= 0.48 ? VendorDealQuality.Good :
        score >= 0.25 ? VendorDealQuality.Fair :
        VendorDealQuality.Poor;

    private static VendorBuyProfile BuildBuyProfile(NpcService service, string favorTier)
    {
        var tiers = new List<VendorBuyTier>();

        foreach (var line in service.CapIncreases)
        {
            var parts = line.Split(':', 3);
            if (parts.Length < 3 || !int.TryParse(parts[1], out var cap))
            {
                continue;
            }

            var types = parts[2]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            tiers.Add(new VendorBuyTier
            {
                Tier = parts[0].Trim(),
                WeeklyPool = cap,
                ItemTypes = types
            });
        }

        if (tiers.Count == 0)
        {
            return new VendorBuyProfile();
        }

        var playerRank = TierRanks.GetValueOrDefault(favorTier, 0);
        var eligibleRanks = tiers
            .Select(tier => TierRanks.GetValueOrDefault(tier.Tier, 0))
            .Where(rank => rank <= playerRank)
            .ToList();

        var selectedRank = eligibleRanks.Count > 0 ? eligibleRanks.Max() : tiers
            .Select(tier => TierRanks.GetValueOrDefault(tier.Tier, 0))
            .Min();

        var selectedTiers = tiers
            .Where(tier => TierRanks.GetValueOrDefault(tier.Tier, 0) == selectedRank)
            .ToList();

        var acceptedTypes = selectedTiers
            .SelectMany(tier => tier.ItemTypes)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new VendorBuyProfile
        {
            TierRank = selectedRank,
            Tier = selectedTiers.FirstOrDefault()?.Tier ?? favorTier,
            Tiers = selectedTiers,
            AcceptedTypes = acceptedTypes
        };
    }

    private static IReadOnlyDictionary<SellCategory, int> BuildRarity(
        GameDataSnapshot data,
        IReadOnlyDictionary<SellCategory, HashSet<string>> signatures)
    {
        var result = new Dictionary<SellCategory, int>();

        foreach (var profile in SellCategoryCatalog.All)
        {
            var signature = signatures[profile.Category];
            var count = data.Npcs.Values.Count(npc => npc.Services.Any(service =>
                string.Equals(service.Type, "Store", StringComparison.OrdinalIgnoreCase) &&
                service.CapIncreases.Count > 0 &&
                service.CapIncreases.Any(line =>
                {
                    var parts = line.Split(':', 3);
                    if (parts.Length < 3)
                    {
                        return false;
                    }

                    var types = parts[2]
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                    return types.Length == 0 ||
                           types.Any(signature.Contains);
                })));

            result[profile.Category] = count;
        }

        return result;
    }

    private static HashSet<string> CollectVendorTypes(GameDataSnapshot data)
    {
        var types = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var npc in data.Npcs.Values)
        {
            foreach (var service in npc.Services)
            {
                if (!string.Equals(service.Type, "Store", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var line in service.CapIncreases)
                {
                    var parts = line.Split(':', 3);
                    if (parts.Length < 3)
                    {
                        continue;
                    }

                    foreach (var type in parts[2].Split(
                                 ',',
                                 StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        types.Add(type);
                    }
                }
            }
        }

        return types;
    }

    private static ItemRecord? ResolveCustomItem(GameDataSnapshot data, VendorRouteQuery query)
    {
        if (query.CustomItemTypeId is int typeId && data.FindItemByTypeId(typeId) is { } byId)
        {
            return byId;
        }

        if (string.IsNullOrWhiteSpace(query.CustomItemName))
        {
            return null;
        }

        var name = query.CustomItemName.Trim();
        return data.Items.Values.FirstOrDefault(item =>
                   string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
               ?? data.Items.Values.FirstOrDefault(item =>
                   string.Equals(item.InternalName, name, StringComparison.OrdinalIgnoreCase));
    }

    private static CharacterVendorResetStatus BuildResetStatus(
        CharacterBundle character,
        DateTimeOffset now)
    {
        var vendors = new List<(long Spent, DateTimeOffset? ResetAt)>();
        var npcByKey = character.Character.Npcs;

        foreach (var pair in npcByKey)
        {
            var favor = pair.Value;
            var spent = favor.EffectiveCouncilsSpent;
            var resetAt = TimeParsing.ParseUtc(favor.VendorResetTime);
            if (!resetAt.HasValue &&
                spent > 0 &&
                character.Character.TimestampUtc > DateTimeOffset.MinValue)
            {
                resetAt = character.Character.TimestampUtc + VendorResetDuration;
            }

            if (spent <= 0 && !resetAt.HasValue)
            {
                continue;
            }

            vendors.Add((spent, resetAt));
        }

        var active = vendors
            .Where(value => value.Spent > 0 || value.ResetAt.HasValue)
            .Where(value => !value.ResetAt.HasValue || value.ResetAt.Value > now)
            .ToList();
        var nextReset = active
            .Where(value => value.ResetAt.HasValue)
            .Select(value => value.ResetAt)
            .OrderBy(value => value)
            .FirstOrDefault();

        var allReset = active.Count == 0;
        var summary = allReset
            ? vendors.Count == 0
                ? "No vendor spending recorded"
                : $"All {vendors.Count} vendor timers are reset"
            : $"{active.Count} vendor timer{(active.Count == 1 ? string.Empty : "s")} still running";
        if (!allReset && nextReset.HasValue)
        {
            summary += $" · next reset in {FormatRemaining(nextReset.Value - now)}";
        }

        return new CharacterVendorResetStatus
        {
            CharacterName = character.CharacterName,
            ServerName = character.ServerName,
            VendorsWithActivity = vendors.Count,
            ActiveTimers = active.Count,
            AllReset = allReset,
            NextResetUtc = nextReset,
            Summary = summary
        };
    }

    private static NpcFavor? FindFavor(CharacterExport character, NpcRecord npc)
    {
        if (character.Npcs.TryGetValue(npc.Key, out var favor))
        {
            return favor;
        }

        var insensitive = character.Npcs.FirstOrDefault(pair =>
            string.Equals(pair.Key, npc.Key, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(insensitive.Key))
        {
            return insensitive.Value;
        }

        var byName = character.Npcs.FirstOrDefault(pair =>
            string.Equals(pair.Key, npc.Name, StringComparison.OrdinalIgnoreCase));

        return string.IsNullOrWhiteSpace(byName.Key) ? null : byName.Value;
    }

    private static string ResolveAreaName(GameDataSnapshot data, NpcRecord npc)
    {
        var area = data.FindArea(npc.AreaName);
        return area?.DisplayName ??
               (!string.IsNullOrWhiteSpace(npc.AreaFriendlyName)
                   ? npc.AreaFriendlyName
                   : npc.AreaName ?? "Unknown area");
    }
}
