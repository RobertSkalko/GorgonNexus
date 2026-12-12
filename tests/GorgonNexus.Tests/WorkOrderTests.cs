using GorgonNexus.WorkOrders;
using GorgonNexus.WorkOrders.Models;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class WorkOrderTests
{
    [Fact]
    public void Catalog_BuildsDefinitionsFromGameData()
    {
        var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());

        Assert.Equal(2, catalog.Definitions.Count);

        var hellfreeze = catalog.Find("quest_50750");
        Assert.NotNull(hellfreeze);
        Assert.True(hellfreeze!.IsBuiltIn);
        Assert.Equal("Oak Plank", hellfreeze.ItemName);
        Assert.Equal(10, hellfreeze.IndustryLevel);
        Assert.Equal(10, hellfreeze.Quantity);
        Assert.Equal("Fitz the Boatman", hellfreeze.BoardNpc);
        Assert.Equal("Serbule", hellfreeze.BoardAreaName);
        Assert.Equal(30, hellfreeze.ReuseDays);
        Assert.Equal(500, hellfreeze.GoldReward);
        Assert.Equal(250, hellfreeze.IndustryXp);
    }

    [Fact]
    public void ResolveTracked_AlwaysIncludesHellfreeze()
    {
        var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());

        var tracked = catalog.ResolveTracked(new[] { "quest_60000" });

        Assert.Equal(2, tracked.Count);
        Assert.Contains(tracked, definition => definition.Key == "quest_50750");
        Assert.Contains(tracked, definition => definition.Key == "quest_60000");
    }

    [Fact]
    public async Task Tracker_ReportsAllEligibleAvailable()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gorgon-{Guid.NewGuid():N}.json");
        try
        {
            var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());
            var tracker = new WorkOrderTracker(
                catalog,
                new WorkOrderObservationStore(path),
                () => new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
            var character = TestData.BuildCharacter("Ana", 35);

            var evaluation = await tracker.EvaluateAsync(new[] { character }, new[] { "quest_60000" });

            var status = Assert.Single(evaluation.Characters);
            Assert.True(status.AllEligibleAvailable);
            Assert.Equal(2, status.EligibleCount);
            Assert.Equal(2, status.AvailableCount);
            Assert.Single(evaluation.NewAlerts);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Tracker_IgnoresOrdersAboveIndustryLevel()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gorgon-{Guid.NewGuid():N}.json");
        try
        {
            var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());
            var tracker = new WorkOrderTracker(
                catalog,
                new WorkOrderObservationStore(path),
                () => new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
            var character = TestData.BuildCharacter("Ana", 20);

            var evaluation = await tracker.EvaluateAsync(new[] { character }, new[] { "quest_60000" });

            var status = Assert.Single(evaluation.Characters);
            var ineligible = Assert.Single(
                status.Statuses,
                value => value.Definition.Key == "quest_60000");
            Assert.Equal(WorkOrderAvailability.Ineligible, ineligible.Availability);
            Assert.True(status.AllEligibleAvailable);
            Assert.Equal(1, status.EligibleCount);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Tracker_StartsCooldownWhenCompletionAppears()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gorgon-{Guid.NewGuid():N}.json");
        try
        {
            var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());
            var store = new WorkOrderObservationStore(path);
            var now = new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero);
            var tracker = new WorkOrderTracker(catalog, store, () => now);
            var character = TestData.BuildCharacter(
                "Ana",
                35,
                completedWorkOrders: new[] { "Carpentry_HellfreezePlanks" });

            var evaluation = await tracker.EvaluateAsync(new[] { character }, Array.Empty<string>());

            var status = Assert.Single(evaluation.Characters);
            var cooldown = Assert.Single(
                status.Statuses,
                value => value.Definition.Key == "quest_50750");
            Assert.Equal(WorkOrderAvailability.Cooldown, cooldown.Availability);
            Assert.Equal(
                new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(30),
                cooldown.CooldownUntilUtc);
            Assert.False(status.AllEligibleAvailable);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Tracker_TreatsExportedInternalNamesAsActive()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gorgon-{Guid.NewGuid():N}.json");
        try
        {
            var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());
            var tracker = new WorkOrderTracker(
                catalog,
                new WorkOrderObservationStore(path),
                () => new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
            var character = TestData.BuildCharacter(
                "Ana",
                35,
                activeWorkOrders: new[] { "Carpentry_HellfreezePlanks" });

            var evaluation = await tracker.EvaluateAsync(new[] { character }, Array.Empty<string>());

            var status = Assert.Single(evaluation.Characters);
            var active = Assert.Single(
                status.Statuses,
                value => value.Definition.Key == "quest_50750");
            Assert.Equal(WorkOrderAvailability.Active, active.Availability);
            Assert.False(status.AllEligibleAvailable);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Tracker_ReleasesCooldownAfterReusePeriod()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gorgon-{Guid.NewGuid():N}.json");
        try
        {
            var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());
            var store = new WorkOrderObservationStore(path);
            var now = new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero);
            store.Upsert(new WorkOrderObservation
            {
                CharacterName = "Ana",
                ServerName = "Test",
                QuestKey = "quest_50750",
                FirstSeenCompletedUtc = now.AddDays(-40),
                CooldownUntilUtc = now.AddDays(-10),
                ReuseDays = 30
            });
            await store.SaveAsync();

            var tracker = new WorkOrderTracker(
                catalog,
                new WorkOrderObservationStore(path),
                () => now);
            var character = TestData.BuildCharacter(
                "Ana",
                35,
                completedWorkOrders: new[] { "quest_50750" });

            var evaluation = await tracker.EvaluateAsync(new[] { character }, Array.Empty<string>());

            var status = Assert.Single(evaluation.Characters);
            var released = Assert.Single(
                status.Statuses,
                value => value.Definition.Key == "quest_50750");
            Assert.Equal(WorkOrderAvailability.Available, released.Availability);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ItemSummary_GroupsQuantities()
    {
        var catalog = new WorkOrderCatalog(TestData.BuildSnapshot());
        var tracker = new WorkOrderTracker(catalog);

        var summary = tracker.BuildItemSummary(new[] { "quest_60000" });

        Assert.Equal(2, summary.Count);
        var planks = Assert.Single(summary, value => value.ItemName == "Oak Plank");
        Assert.Equal(10, planks.Quantity);
        Assert.Contains("quest_50750", catalog.Definitions
            .Where(value => planks.WorkOrderNames.Contains(value.Name))
            .Select(value => value.Key));
    }
}
