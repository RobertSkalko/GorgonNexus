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

        var rarity = BuildRarity(data);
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
                if (buyProfile.AcceptedTypes.Count == 0)
                {
                    continue;
                }

                var acceptedProfiles = SellCategoryCatalog
                    .MatchVendorTypes(buyProfile.AcceptedTypes)
                    .Where(profile => buyProfile.CapFor(profile.VendorTypeKeywords).HasValue)
                    .ToList();

                if (acceptedProfiles.Count == 0)
                {
                    continue;
                }

                var selectedProfiles = acceptedProfiles
                    .Where(profile => selectedCategories.Contains(profile.Category))
                    .Where(profile =>
                    {
                        var cap = buyProfile.CapFor(profile.VendorTypeKeywords) ?? 0;
                        var minimum = effectiveQuery.MinimumCategoryValue.GetValueOrDefault(profile.Category);
                        return cap >= minimum;
                    })
                    .ToList();

                if (selectedProfiles.Count == 0)
                {
                    continue;
                }

                var spent = favor?.EffectiveCouncilsSpent ?? 0;
                var resetAt = TimeParsing.ParseUtc(favor?.VendorResetTime);
                if (!resetAt.HasValue &&
                    spent > 0 &&
                    character.Character.TimestampUtc > DateTimeOffset.MinValue)
                {
                    resetAt = character.Character.TimestampUtc + VendorResetDuration;
                }

                var resetElapsed = resetAt.HasValue && resetAt.Value <= current;

                var selectedOffers = selectedProfiles
                    .Select(profile => BuildOffer(
                        profile,
                        buyProfile,
                        spent,
                        resetElapsed,
                        current,
                        rarity,
                        acceptedProfiles,
                        true))
                    .ToList();

                var bestOffer = selectedOffers
                    .OrderByDescending(offer => offer.Available)
                    .ThenByDescending(offer => offer.Score)
                    .First();

                if (bestOffer.Available < effectiveQuery.MinimumVendorMoney)
                {
                    continue;
                }

                var allOffers = acceptedProfiles
                    .Select(profile => selectedCategories.Contains(profile.Category)
                        ? selectedOffers.First(offer => offer.Category == profile.Category)
                        : BuildOffer(
                            profile,
                            buyProfile,
                            spent,
                            resetElapsed,
                            current,
                            rarity,
                            acceptedProfiles,
                            false))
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
                    VendorMoneyCap = bestOffer.VendorCap,
                    ResetAtUtc = resetAt,
                    ResetElapsed = resetElapsed,
                    Offers = allOffers,
                    OtherAcceptedTypes = buyProfile.AcceptedTypes
                        .Where(type => !SellCategoryCatalog.IsVendorTypeMapped(type))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                    SelectedCategoryNames = selectedProfiles
                        .Select(profile => profile.Name)
                        .ToList(),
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

        return new VendorRouteResult
        {
            GeneratedAt = current,
            Query = effectiveQuery,
            Zones = zones,
            ResetStatuses = resetStatuses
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
        long spent,
        bool resetElapsed,
        DateTimeOffset now,
        IReadOnlyDictionary<SellCategory, int> rarity,
        IReadOnlyList<VendorCategoryProfile> acceptedProfiles,
        bool isSelected)
    {
        var cap = buyProfile.CapFor(profile.VendorTypeKeywords) ?? 0;
        var available = CalculateAvailable(cap, spent, resetElapsed);
        var count = rarity.GetValueOrDefault(profile.Category);
        var score = ScoreCategory(profile, count, acceptedProfiles, rarity);
        var quality = QualityFor(score);
        var rarerAlternatives = acceptedProfiles
            .Where(other => other.Category != profile.Category)
            .Where(other => rarity.GetValueOrDefault(other.Category) < count)
            .Select(other => other.Name)
            .ToList();

        var reason = !isSelected
            ? "Not part of your current sell plan."
            : rarerAlternatives.Count > 0
                ? $"This vendor also buys rarer {string.Join(", ", rarerAlternatives)}. Selling {profile.Name.ToLowerInvariant()} here uses up capacity better spent on those."
                : count <= 2
                    ? $"Only {count} vendor{(count == 1 ? string.Empty : "s")} buy {profile.Name.ToLowerInvariant()}."
                    : score >= 0.7
                        ? $"Few vendors buy {profile.Name.ToLowerInvariant()}; this is a strong match."
                        : score >= 0.45
                            ? $"A reasonable place to sell {profile.Name.ToLowerInvariant()}."
                            : $"Common category; safe to sell here but easy to replace.";

        return new VendorOffer
        {
            Category = profile.Category,
            CategoryName = profile.Name,
            IsSelected = isSelected,
            VendorCap = cap,
            Available = available,
            Score = Math.Round(score, 3),
            Quality = quality,
            Reason = reason
        };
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
                Cap = cap,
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

    private static IReadOnlyDictionary<SellCategory, int> BuildRarity(GameDataSnapshot data)
    {
        var result = new Dictionary<SellCategory, int>();

        foreach (var profile in SellCategoryCatalog.All)
        {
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

                    return parts[2]
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Any(type => profile.VendorTypeKeywords.Contains(type, StringComparer.OrdinalIgnoreCase));
                })));

            result[profile.Category] = count;
        }

        return result;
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
            summary += $" · next reset {nextReset.Value.ToLocalTime():ddd HH:mm}";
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
