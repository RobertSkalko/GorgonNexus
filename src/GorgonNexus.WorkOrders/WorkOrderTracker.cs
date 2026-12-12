using GorgonNexus.Core.Models;
using GorgonNexus.Core.Services;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.WorkOrders;

public sealed class WorkOrderTracker
{
    private readonly WorkOrderCatalog _catalog;
    private readonly WorkOrderObservationStore _store;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Dictionary<string, bool> _qualifiedCharacters =
        new(StringComparer.OrdinalIgnoreCase);

    public WorkOrderTracker(
        WorkOrderCatalog catalog,
        WorkOrderObservationStore? store = null,
        Func<DateTimeOffset>? clock = null)
    {
        _catalog = catalog;
        _store = store ?? new WorkOrderObservationStore(AppPaths.WorkOrderStateFile);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public WorkOrderCatalog Catalog => _catalog;

    public IReadOnlyList<WorkOrderDefinition> TrackedDefinitions(IEnumerable<string> trackedKeys) =>
        _catalog.ResolveTracked(trackedKeys);

    public IReadOnlyList<WorkOrderDefinition> BuildItemNeeds(IEnumerable<string> trackedKeys)
    {
        return TrackedDefinitions(trackedKeys);
    }

    public IReadOnlyList<WorkOrderItemNeed> BuildItemSummary(IEnumerable<string> trackedKeys)
    {
        return TrackedDefinitions(trackedKeys)
            .Where(definition => !string.IsNullOrWhiteSpace(definition.ItemName))
            .GroupBy(definition => definition.ItemName, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var definitions = group.ToList();
                var item = _catalog.GameData.FindItemByInternalName(definitions[0].ItemInternalName);
                return new WorkOrderItemNeed
                {
                    ItemName = group.Key,
                    ItemInternalName = definitions[0].ItemInternalName,
                    Quantity = definitions.Sum(definition => definition.Quantity),
                    WorkOrderCount = definitions.Count,
                    MinIndustryLevel = definitions.Min(definition => definition.IndustryLevel),
                    MaxIndustryLevel = definitions.Max(definition => definition.IndustryLevel),
                    WorkOrderNames = definitions.Select(definition => definition.Name).ToList(),
                    CraftSkills = definitions
                        .Select(definition => definition.CraftSkill)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                    BoardNames = definitions
                        .Select(definition => definition.BoardAreaName)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
                        .ToList(),
                    ItemValue = item?.Value ?? 0
                };
            })
            .OrderByDescending(need => need.Quantity)
            .ThenBy(need => need.ItemName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<WorkOrderEvaluation> EvaluateAsync(
        IEnumerable<CharacterBundle> characters,
        IEnumerable<string> trackedKeys,
        CancellationToken cancellationToken = default)
    {
        var now = _clock();
        var definitions = TrackedDefinitions(trackedKeys);
        var charactersList = characters.ToList();
        var statuses = new List<CharacterWorkOrderStatus>();
        var alerts = new List<WorkOrderAlert>();

        _store.Load();

        foreach (var character in charactersList)
        {
            var statusesForCharacter = definitions
                .Select(definition => Evaluate(character, definition, now))
                .ToList();

            var eligible = statusesForCharacter
                .Where(status => status.Availability is not WorkOrderAvailability.Ineligible &&
                                 status.Availability is not WorkOrderAvailability.Missing)
                .ToList();
            var available = eligible
                .Where(status => status.Availability == WorkOrderAvailability.Available)
                .ToList();
            var hasEligible = eligible.Count > 0;
            var allAvailable = hasEligible && available.Count == eligible.Count;
            var identity = $"{character.CharacterName}\u001f{character.ServerName}";
            _qualifiedCharacters.TryGetValue(identity, out var wasQualified);

            if (allAvailable && !wasQualified)
            {
                alerts.Add(new WorkOrderAlert
                {
                    CharacterName = character.CharacterName,
                    ServerName = character.ServerName,
                    Message = $"{character.CharacterName} has every eligible tracked work order available.",
                    WorkOrderNames = available
                        .Select(status => status.Definition.Name)
                        .ToList(),
                    DetectedAt = now
                });
            }

            _qualifiedCharacters[identity] = allAvailable;

            statuses.Add(new CharacterWorkOrderStatus
            {
                CharacterName = character.CharacterName,
                ServerName = character.ServerName,
                IndustryLevel = character.IndustryLevel,
                LastExportUtc = character.Character.TimestampUtc,
                AreaName = _catalog.GameData.AreaName(character.Character.MostRecentArea),
                Statuses = statusesForCharacter,
                EligibleCount = eligible.Count,
                AvailableCount = available.Count,
                HasEligible = hasEligible,
                AllEligibleAvailable = allAvailable,
                Summary = !hasEligible
                    ? "No tracked work orders are eligible"
                    : allAvailable
                        ? $"All {available.Count} eligible work orders available"
                        : $"{available.Count} of {eligible.Count} eligible work orders available"
            });
        }

        if (_store.IsDirty)
        {
            await _store.SaveAsync(cancellationToken);
        }

        return new WorkOrderEvaluation
        {
            GeneratedAt = now,
            TrackedDefinitions = definitions,
            Characters = statuses
                .OrderByDescending(status => status.AllEligibleAvailable)
                .ThenByDescending(status => status.AvailableCount)
                .ThenBy(status => status.CharacterName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            NewAlerts = alerts
        };
    }

    private WorkOrderStatus Evaluate(
        CharacterBundle character,
        WorkOrderDefinition definition,
        DateTimeOffset now)
    {
        if (character.IndustryLevel < definition.IndustryLevel)
        {
            return new WorkOrderStatus
            {
                Definition = definition,
                Availability = WorkOrderAvailability.Ineligible,
                Reason = $"Requires Industry {definition.IndustryLevel}"
            };
        }

        if (character.Character.ActiveWorkOrders.Contains(
                definition.Key,
                StringComparer.OrdinalIgnoreCase) ||
            MatchesInternalName(character.Character.ActiveWorkOrders, definition))
        {
            _store.Remove(character.CharacterName, character.ServerName, definition.Key);
            return new WorkOrderStatus
            {
                Definition = definition,
                Availability = WorkOrderAvailability.Active,
                Reason = "Accepted and in progress"
            };
        }

        if (!character.Character.CompletedWorkOrders.Contains(
                definition.Key,
                StringComparer.OrdinalIgnoreCase) &&
            !MatchesInternalName(character.Character.CompletedWorkOrders, definition))
        {
            _store.Remove(character.CharacterName, character.ServerName, definition.Key);
            return new WorkOrderStatus
            {
                Definition = definition,
                Availability = WorkOrderAvailability.Available,
                Reason = "Available now"
            };
        }

        var observation = _store.Get(character.CharacterName, character.ServerName, definition.Key);
        if (observation is null)
        {
            var firstSeen = character.Character.TimestampUtc;
            if (firstSeen <= DateTimeOffset.MinValue || firstSeen > now)
            {
                firstSeen = now;
            }

            observation = new WorkOrderObservation
            {
                CharacterName = character.CharacterName,
                ServerName = character.ServerName,
                QuestKey = definition.Key,
                FirstSeenCompletedUtc = firstSeen,
                CooldownUntilUtc = firstSeen.AddDays(definition.ReuseDays),
                ReuseDays = definition.ReuseDays
            };
            _store.Upsert(observation);
        }

        if (observation.CooldownUntilUtc > now)
        {
            return new WorkOrderStatus
            {
                Definition = definition,
                Availability = WorkOrderAvailability.Cooldown,
                CooldownUntilUtc = observation.CooldownUntilUtc,
                FirstSeenCompletedUtc = observation.FirstSeenCompletedUtc,
                Reason = $"Cooldown until {observation.CooldownUntilUtc.ToLocalTime():g}"
            };
        }

        return new WorkOrderStatus
        {
            Definition = definition,
            Availability = WorkOrderAvailability.Available,
            CooldownUntilUtc = observation.CooldownUntilUtc,
            FirstSeenCompletedUtc = observation.FirstSeenCompletedUtc,
            Reason = "Cooldown has elapsed"
        };
    }

    private static bool MatchesInternalName(
        IEnumerable<string> entries,
        WorkOrderDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.InternalName))
        {
            return false;
        }

        return entries.Contains(definition.InternalName, StringComparer.OrdinalIgnoreCase);
    }
}
