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

        var route = Assert.Single(result.Zones.SelectMany(zone => zone.Routes));
        Assert.Equal("Elune", route.NpcName);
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
}
