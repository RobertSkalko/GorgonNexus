using GorgonNexus.Core.Models;
using GorgonNexus.VendorRoutes;
using GorgonNexus.VendorRoutes.Models;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class VendorRouteTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void BooksQuery_FindsMatchingVendor()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor
                    {
                        FavorLevel = "Comfortable",
                        VendorResetTime = "2026-01-12T00:00:00Z"
                    })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 1500
            },
            Now);

        var route = Assert.Single(result.Zones.SelectMany(zone => zone.Routes));
        Assert.Equal("Fitz the Boatman", route.NpcName);
        Assert.Equal(2000, route.VendorMoneyCap);
        Assert.Equal(2000, route.VendorMoneyAvailable);
        Assert.Equal("Serbule", route.AreaName);
        Assert.Contains(route.Offers, offer => offer.Category == SellCategory.Books && offer.IsSelected);
        Assert.Equal(40, route.Offers.Single(offer => offer.Category == SellCategory.Books).MaxSaleValue);
        Assert.DoesNotContain(route.Offers, offer => offer.Category == SellCategory.Jewelry);
    }

    [Fact]
    public void MinimumCategoryValue_FiltersByPerItemPrice()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor { FavorLevel = "Comfortable" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var tooHigh = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0,
                MinimumCategoryValue = new Dictionary<SellCategory, int>
                {
                    [SellCategory.Books] = 41
                }
            },
            Now);

        var exact = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0,
                MinimumCategoryValue = new Dictionary<SellCategory, int>
                {
                    [SellCategory.Books] = 40
                }
            },
            Now);

        Assert.Empty(tooHigh.Zones);
        Assert.Single(exact.Zones.SelectMany(zone => zone.Routes));
    }

    [Fact]
    public void CharacterSummaries_ReflectPerCharacterRoutes()
    {
        var service = new VendorRouteService();
        var ana = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor { FavorLevel = "Comfortable" })
            });
        var bo = TestData.BuildCharacter("Bo", 35);
        var scan = new CharacterScanResult { Characters = new[] { ana, bo } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0
            },
            Now);

        Assert.Equal(2, result.Characters.Count);
        Assert.All(result.Characters, summary =>
        {
            var expected = result.Zones
                .SelectMany(zone => zone.Routes)
                .Count(route => route.CharacterName == summary.CharacterName);
            Assert.Equal(expected, summary.RouteCount);
        });
    }

    [Fact]
    public void MinimumMoney_FiltersOutLowCapacityVendors()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor { FavorLevel = "Neutral" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 3000
            },
            Now);

        Assert.Empty(result.Zones);
    }

    [Fact]
    public void FavorTier_RaisesVendorCap()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_elune",
                    new NpcFavor { FavorLevel = "Friends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Jewelry },
                MinimumVendorMoney = 4000
            },
            Now);

        var route = FindRoute(result, "Elune");
        Assert.Equal(4500, route.VendorMoneyAvailable);
        Assert.Equal("Casino", route.AreaName);
    }

    [Fact]
    public void SpentCouncils_ReduceAvailableMoney()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor
                    {
                        FavorLevel = "Comfortable",
                        CouncilsSpent = 500,
                        VendorResetTime = "2026-01-12T00:00:00Z"
                    })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0
            },
            Now);

        var route = Assert.Single(result.Zones.SelectMany(zone => zone.Routes));
        Assert.Equal(1500, route.VendorMoneyAvailable);
        Assert.False(route.ResetElapsed);
    }

    [Fact]
    public void ExpiredResetTimer_RestoresVendorCapacity()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor
                    {
                        FavorLevel = "Comfortable",
                        CouncilsSpent = 1500,
                        VendorResetTime = "2026-01-01T00:00:00Z"
                    })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0
            },
            Now);

        var route = Assert.Single(result.Zones.SelectMany(zone => zone.Routes));
        Assert.True(route.ResetElapsed);
        Assert.Equal(2000, route.VendorMoneyAvailable);

        var reset = Assert.Single(result.ResetStatuses);
        Assert.True(reset.AllReset);
    }

    [Fact]
    public void RunningResetTimer_MarksCharacterNotReset()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fitz",
                    new NpcFavor
                    {
                        FavorLevel = "Comfortable",
                        CouncilsSpent = 500,
                        VendorResetTime = "2026-01-12T00:00:00Z"
                    })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0
            },
            Now);

        var reset = Assert.Single(result.ResetStatuses);
        Assert.False(reset.AllReset);
        Assert.Equal(1, reset.ActiveTimers);
        Assert.Equal(new DateTimeOffset(2026, 1, 12, 0, 0, 0, TimeSpan.Zero), reset.NextResetUtc);
    }

    [Fact]
    public void EquipmentVendor_MatchesGearAndJewelry()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_roshun",
                    new NpcFavor { FavorLevel = "CloseFriends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory>
                {
                    SellCategory.Gear,
                    SellCategory.Jewelry
                },
                MinimumVendorMoney = 0
            },
            Now);

        var route = FindRoute(result, "Roshun the Traitor");
        Assert.Equal("Equipment", route.AcceptedTypesDisplay);
        Assert.Contains(route.Offers, offer =>
            offer.Category == SellCategory.Gear && offer.CategoryName == "Equipment" && offer.IsSelected);
        Assert.Contains(route.Offers, offer =>
            offer.Category == SellCategory.Jewelry && offer.IsSelected);
    }

    [Fact]
    public void ParchmentType_IsIgnored()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_sammie",
                    new NpcFavor { FavorLevel = "Friends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory>
                {
                    SellCategory.Books,
                    SellCategory.Gear,
                    SellCategory.Jewelry
                },
                MinimumVendorMoney = 0
            },
            Now);

        var route = FindRoute(result, "Sammie Grimspine");
        Assert.Contains("Parchment", route.AcceptedTypesDisplay);
        Assert.Contains(route.Offers, offer => offer.Category == SellCategory.Gear);
        Assert.Contains(route.Offers, offer => offer.Category == SellCategory.Jewelry);
        Assert.DoesNotContain(route.Offers, offer => offer.Category == SellCategory.Books);
        Assert.Equal(2, route.Offers.Count);
    }

    [Fact]
    public void GemBuyingVendor_DoesNotMatchJewelry()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fazzi",
                    new NpcFavor { FavorLevel = "Friends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory>
                {
                    SellCategory.Gear,
                    SellCategory.Jewelry
                },
                MinimumVendorMoney = 0
            },
            Now);

        Assert.DoesNotContain(result.Zones.SelectMany(zone => zone.Routes), route => route.NpcName == "Fazzi");
    }

    [Fact]
    public void PotionVendor_MatchesPotions()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_fazzi",
                    new NpcFavor { FavorLevel = "Friends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Potions },
                MinimumVendorMoney = 0
            },
            Now);

        var route = FindRoute(result, "Fazzi");
        Assert.Equal("Dye, Flower, Food, Gem, Potion", route.AcceptedTypesDisplay);
        Assert.Contains(route.Offers, offer =>
            offer.Category == SellCategory.Potions && offer.IsSelected);
        Assert.DoesNotContain(route.Offers, offer => offer.Category == SellCategory.Jewelry);
    }

    [Fact]
    public void SkullVendors_MatchThroughAlchemyIngredient()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter("Ana", 35);
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Skulls },
                MinimumVendorMoney = 0
            },
            Now);

        foreach (var name in new[] { "Amutasa", "Jesina", "Arlan" })
        {
            var route = FindRoute(result, name);
            Assert.Contains(route.Offers, offer =>
                offer.Category == SellCategory.Skulls && offer.IsSelected);
        }

        Assert.All(
            result.Zones.SelectMany(zone => zone.Routes),
            route => Assert.DoesNotContain(
                route.Offers,
                offer => offer.Category == SellCategory.Skins));
    }

    [Fact]
    public void CustomItem_FindsVendorsThatBuyIt()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter("Ana", 35);
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Custom },
                MinimumVendorMoney = 0,
                CustomItemName = "Human Skull"
            },
            Now);

        var route = FindRoute(result, "Amutasa");
        var offer = Assert.Single(route.Offers, value => value.Category == SellCategory.Custom);
        Assert.Equal("Human Skull", offer.CategoryName);
        Assert.True(offer.IsSelected);
    }

    [Fact]
    public void CustomItem_WithNoBuyer_ReturnsNoRoutes()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter("Ana", 35);
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Custom },
                MinimumVendorMoney = 0,
                CustomItemTypeId = 1
            },
            Now);

        Assert.Empty(result.Zones);
    }

    [Fact]
    public void MetalArmorVendor_ListsRestrictionsAndMatchesGearOnly()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_tadion",
                    new NpcFavor { FavorLevel = "Friends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory>
                {
                    SellCategory.Gear,
                    SellCategory.Jewelry
                },
                MinimumVendorMoney = 0
            },
            Now);

        var route = FindRoute(result, "Tadion");
        Assert.Equal("Armor (Metal only), Metal Slab", route.AcceptedTypesDisplay);
        Assert.Contains(route.Offers, offer =>
            offer.Category == SellCategory.Gear && offer.CategoryName == "Equipment (Metal only)");
        Assert.DoesNotContain(route.Offers, offer => offer.Category == SellCategory.Jewelry);
    }

    [Fact]
    public void ClothArmorVendor_ShowsArmorRestriction()
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(
                    "npc_weaver",
                    new NpcFavor { FavorLevel = "Friends" })
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Gear },
                MinimumVendorMoney = 0
            },
            Now);

        var route = FindRoute(result, "Weaver");
        Assert.Equal("Armor (Cloth only), Clothing", route.AcceptedTypesDisplay);
        Assert.Contains(route.Offers, offer =>
            offer.Category == SellCategory.Gear && offer.CategoryName == "Equipment (Cloth only)");
    }

    [Fact]
    public void Priority_HighWhenVendorHasNoSpending()
    {
        var route = BuildSingleRoute(
            "npc_fitz",
            new NpcFavor { FavorLevel = "Comfortable" });

        Assert.Equal(VendorPriority.High, route.Priority);
        Assert.Equal("No reset timer", route.ResetText);
    }

    [Fact]
    public void Priority_LowWhenLessThanTwentyPercentRemains()
    {
        var route = BuildSingleRoute(
            "npc_fitz",
            new NpcFavor
            {
                FavorLevel = "Comfortable",
                CouncilsSpent = 1800,
                VendorResetTime = "2026-01-12T00:00:00Z"
            });

        Assert.Equal(VendorPriority.Low, route.Priority);
        Assert.Equal(200, route.VendorMoneyAvailable);
    }

    [Fact]
    public void Priority_NormalWhenMoreThanTwentyPercentRemains()
    {
        var route = BuildSingleRoute(
            "npc_fitz",
            new NpcFavor
            {
                FavorLevel = "Comfortable",
                CouncilsSpent = 1500,
                VendorResetTime = "2026-01-12T00:00:00Z"
            });

        Assert.Equal(VendorPriority.Normal, route.Priority);
        Assert.Equal(500, route.VendorMoneyAvailable);
    }

    [Fact]
    public void Priority_HighWhenResetTimerElapsed()
    {
        var route = BuildSingleRoute(
            "npc_fitz",
            new NpcFavor
            {
                FavorLevel = "Comfortable",
                CouncilsSpent = 1800,
                VendorResetTime = "2026-01-01T00:00:00Z"
            });

        Assert.Equal(VendorPriority.High, route.Priority);
        Assert.Equal(2000, route.VendorMoneyAvailable);
    }

    [Fact]
    public void ResetText_UsesRelativeDuration()
    {
        var route = BuildSingleRoute(
            "npc_fitz",
            new NpcFavor
            {
                FavorLevel = "Comfortable",
                CouncilsSpent = 100,
                VendorResetTime = "2026-01-10T17:00:00Z"
            });

        Assert.Equal("Resets in 5h", route.ResetText);
    }

    private static VendorRoute BuildSingleRoute(string npcKey, NpcFavor favor)
    {
        var service = new VendorRouteService();
        var character = TestData.BuildCharacter(
            "Ana",
            35,
            npcs: new[]
            {
                new KeyValuePair<string, NpcFavor>(npcKey, favor)
            });
        var scan = new CharacterScanResult { Characters = new[] { character } };

        var result = service.Build(
            TestData.BuildSnapshot(),
            scan,
            new VendorRouteQuery
            {
                Categories = new HashSet<SellCategory> { SellCategory.Books },
                MinimumVendorMoney = 0
            },
            Now);

        return Assert.Single(result.Zones.SelectMany(zone => zone.Routes));
    }

    private static VendorRoute FindRoute(VendorRouteResult result, string npcName) =>
        result.Zones
            .SelectMany(zone => zone.Routes)
            .Single(route => route.NpcName == npcName);
}
