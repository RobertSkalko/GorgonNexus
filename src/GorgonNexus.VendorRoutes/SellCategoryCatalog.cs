using GorgonNexus.Core.Models;
using GorgonNexus.VendorRoutes.Models;

namespace GorgonNexus.VendorRoutes;

public static class SellCategoryCatalog
{
    private static readonly IReadOnlyList<VendorCategoryProfile> Profiles = new[]
    {
        new VendorCategoryProfile
        {
            Category = SellCategory.Books,
            Name = "Books",
            Description = "Books, documents, recipes, textbooks, and scrolls",
            ItemKeywords = new[]
            {
                "Book", "Document", "Textbook", "TextbookSkill_IceMagic",
                "TextbookSkill_FireMagic", "Recipe", "Scroll"
            }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Gear,
            Name = "Equipment",
            Description = "Weapons, armor, shields, and clothing, but not jewelry",
            ItemKeywords = new[]
            {
                "Equipment", "Armor", "ArmorOrShield", "Weapon", "Shield",
                "ClothArmor", "LeatherArmor", "MetalArmor", "Clothing"
            },
            ExcludedItemKeywords = new[] { "Jewelry", "Amulet", "Ring", "Necklace" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Jewelry,
            Name = "Jewelry",
            Description = "Rings, amulets, necklaces, and other wearable jewelry",
            ItemKeywords = new[] { "Jewelry", "Amulet", "Ring", "Necklace" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Potions,
            Name = "Potions",
            Description = "Potions, elixirs, and other consumable brews",
            ItemKeywords = new[] { "Potion" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Skins,
            Name = "Skins",
            Description = "Skins, hides, leather rolls, and fur",
            ItemKeywords = new[] { "Skin", "Skinning", "Fur" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Skulls,
            Name = "Skulls",
            Description = "Skulls, which also count as corpse trophies and alchemy ingredients",
            ItemKeywords = new[] { "Skull", "CorpseTrophy" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Custom,
            Name = "Specific item",
            Description = "Find vendors that buy one exact item"
        }
    };

    public static IReadOnlyList<VendorCategoryProfile> All => Profiles;

    public static VendorCategoryProfile Get(SellCategory category) =>
        Profiles.First(profile => profile.Category == category);

    private const double SharedKeywordCoverage = 0.25;

    public static IReadOnlyDictionary<SellCategory, HashSet<string>> BuildSignatures(
        IEnumerable<ItemRecord> items,
        IEnumerable<string> vendorTypes,
        ItemRecord? customItem = null)
    {
        var knownTypes = vendorTypes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var itemList = items as IReadOnlyCollection<ItemRecord> ?? items.ToList();
        var result = new Dictionary<SellCategory, HashSet<string>>();

        foreach (var profile in Profiles)
        {
            var signature = new HashSet<string>(
                profile.ItemKeywords.Where(knownTypes.Contains),
                StringComparer.OrdinalIgnoreCase);

            if (profile.Category == SellCategory.Custom)
            {
                if (customItem is not null)
                {
                    foreach (var keyword in BaseKeywords(customItem))
                    {
                        if (knownTypes.Contains(keyword))
                        {
                            signature.Add(keyword);
                        }
                    }
                }

                result[profile.Category] = signature;
                continue;
            }

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var matches = 0;

            foreach (var item in itemList)
            {
                var keywords = BaseKeywords(item).ToList();
                if (!profile.MatchesItem(keywords))
                {
                    continue;
                }

                matches++;
                foreach (var keyword in keywords.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    counts[keyword] = counts.GetValueOrDefault(keyword) + 1;
                }
            }

            if (matches > 0)
            {
                var threshold = matches * SharedKeywordCoverage;
                foreach (var pair in counts)
                {
                    if (pair.Value >= threshold && knownTypes.Contains(pair.Key))
                    {
                        signature.Add(pair.Key);
                    }
                }
            }

            result[profile.Category] = signature;
        }

        return result;
    }

    public static IReadOnlyList<VendorCategoryProfile> MatchVendorTypes(
        IEnumerable<string> vendorTypes,
        IReadOnlyDictionary<SellCategory, HashSet<string>> signatures)
    {
        var types = vendorTypes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Profiles
            .Where(profile => signatures[profile.Category].Overlaps(types))
            .ToList();
    }

    public static bool IsSelected(VendorCategoryProfile profile, IEnumerable<SellCategory> categories) =>
        categories.Contains(profile.Category);

    public static IEnumerable<string> BaseKeywords(ItemRecord item) =>
        item.Keywords.Select(BaseKeyword);

    private static string BaseKeyword(string keyword)
    {
        var separator = keyword.IndexOf('=');
        return separator < 0 ? keyword : keyword[..separator];
    }
}
