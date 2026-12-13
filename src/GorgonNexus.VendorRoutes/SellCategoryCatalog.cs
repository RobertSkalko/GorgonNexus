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
            VendorTypeKeywords = new[]
            {
                "Book", "Document", "Textbook", "TextbookSkill_IceMagic",
                "TextbookSkill_FireMagic", "Recipe", "Scroll"
            }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Parchments,
            Name = "Parchments",
            Description = "Blank parchment and writing supplies, separate from books",
            VendorTypeKeywords = new[] { "Parchment" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Gear,
            Name = "Equipment",
            Description = "Weapons, armor, shields, and clothing, but not jewelry",
            VendorTypeKeywords = new[]
            {
                "Equipment", "Armor", "ArmorOrShield", "Weapon", "Shield",
                "ClothArmor", "LeatherArmor", "MetalArmor", "Clothing"
            }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Jewelry,
            Name = "Jewelry",
            Description = "Rings, amulets, necklaces, and other wearable jewelry",
            VendorTypeKeywords = new[]
            {
                "Equipment", "Jewelry", "Amulet", "Ring", "Necklace"
            }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Gems,
            Name = "Gems",
            Description = "Gems, crystals, and raw jewelry materials",
            VendorTypeKeywords = new[] { "Gem", "Crystal", "MassiveCrystal" }
        },
        new VendorCategoryProfile
        {
            Category = SellCategory.Skins,
            Name = "Skins",
            Description = "Skins, hides, fur, and corpse trophies",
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

    public static bool IsSelected(VendorCategoryProfile profile, IEnumerable<SellCategory> categories) =>
        categories.Contains(profile.Category);
}
