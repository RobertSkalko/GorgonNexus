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
            Description = "Books, documents, textbooks, and lore pages",
            VendorTypeKeywords = new[] { "Book", "Document", "Textbook", "Parchment" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Gear,
            Name = "Gear",
            Description = "Armor, weapons, shields, and wearable equipment",
            VendorTypeKeywords = new[]
            {
                "Equipment", "Armor", "Weapon", "Shield", "ClothArmor",
                "LeatherArmor", "MetalArmor", "Clothing"
            }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Jewelry,
            Name = "Jewelry",
            Description = "Rings, amulets, necklaces, and gems",
            VendorTypeKeywords = new[] { "Jewelry", "Ring", "Amulet", "Necklace", "Gem" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Skins,
            Name = "Skins",
            Description = "Skins, hides, and skinning trophies",
            VendorTypeKeywords = new[] { "Skin", "Skinning", "Fur", "CorpseTrophy" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Skulls,
            Name = "Skulls",
            Description = "Skulls and bone trophies",
            VendorTypeKeywords = new[] { "Skull", "CorpseTrophy" }
        }
    };

    public static IReadOnlyList<VendorCategoryProfile> All => Profiles;

    public static VendorCategoryProfile Get(SellCategory category) =>
        Profiles.First(profile => profile.Category == category);

    public static IReadOnlyList<VendorCategoryProfile> MatchVendorTypes(IEnumerable<string> vendorTypes)
    {
        var types = vendorTypes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Profiles
            .Where(profile => profile.VendorTypeKeywords.Any(types.Contains))
            .ToList();
    }

    public static bool IsVendorTypeMapped(string vendorType) =>
        Profiles.Any(profile => profile.VendorTypeKeywords.Contains(
            vendorType,
            StringComparer.OrdinalIgnoreCase));

    public static bool IsSelected(VendorCategoryProfile profile, IEnumerable<SellCategory> categories) =>
        categories.Contains(profile.Category);
}
