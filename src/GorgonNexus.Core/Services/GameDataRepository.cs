using System.Text.Json;
using GorgonNexus.Core.Models;

namespace GorgonNexus.Core.Services;

public sealed class GameDataRepository
{
    public async Task<int?> ReadLocalVersionAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(AppPaths.GameDataVersionFile))
        {
            var text = await File.ReadAllTextAsync(AppPaths.GameDataVersionFile, cancellationToken);
            if (int.TryParse(text.Trim(), out var version))
            {
                return version;
            }
        }

        return FindNewestVersionFolder();
    }

    public async Task<GameDataSnapshot?> LoadCurrentAsync(CancellationToken cancellationToken = default)
    {
        var version = await ReadLocalVersionAsync(cancellationToken);
        if (!version.HasValue)
        {
            return null;
        }

        var directory = AppPaths.GetGameDataVersionFolder(version.Value);
        if (!Directory.Exists(directory))
        {
            version = FindNewestVersionFolder();
            if (!version.HasValue)
            {
                return null;
            }

            directory = AppPaths.GetGameDataVersionFolder(version.Value);
        }

        return await LoadVersionAsync(version.Value, directory, cancellationToken);
    }

    public async Task<GameDataSnapshot> LoadVersionAsync(
        int version,
        string directory,
        CancellationToken cancellationToken = default)
    {
        var items = await ReadDictionaryAsync<ItemRecord>(directory, "items", cancellationToken);
        var npcs = await ReadDictionaryAsync<NpcRecord>(directory, "npcs", cancellationToken);
        var quests = await ReadDictionaryAsync<QuestRecord>(directory, "quests", cancellationToken);
        var skills = await ReadDictionaryAsync<SkillRecord>(directory, "skills", cancellationToken);
        var areas = await ReadDictionaryAsync<AreaRecord>(directory, "areas", cancellationToken);
        var vaults = await ReadDictionaryAsync<StorageVaultRecord>(directory, "storagevaults", cancellationToken);

        var itemsByTypeId = new Dictionary<int, ItemRecord>();
        var itemsByInternalName = new Dictionary<string, ItemRecord>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in items)
        {
            var item = pair.Value;
            item.Key = pair.Key;
            item.Keywords ??= new List<string>();

            if (!string.IsNullOrWhiteSpace(item.InternalName))
            {
                itemsByInternalName[item.InternalName] = item;
            }

            item.TypeId = ParseTypeId(pair.Key);
            if (item.TypeId > 0)
            {
                itemsByTypeId[item.TypeId] = item;
            }
        }

        foreach (var pair in npcs)
        {
            pair.Value.Key = pair.Key;
            pair.Value.Services ??= new List<NpcService>();
            foreach (var service in pair.Value.Services)
            {
                service.ItemTypes ??= new List<string>();
                service.CapIncreases ??= new List<string>();
                service.Unlocks ??= new List<string>();
                service.Skills ??= new List<string>();
                service.LevelRange ??= new List<string>();
            }
        }

        foreach (var pair in quests)
        {
            pair.Value.Key = pair.Key;
            pair.Value.Keywords ??= new List<string>();
            pair.Value.Objectives ??= new List<QuestObjective>();
            pair.Value.Requirements ??= new List<QuestRequirement>();
            pair.Value.Rewards ??= new List<QuestReward>();
        }

        foreach (var pair in skills)
        {
            pair.Value.Key = pair.Key;
            if (string.IsNullOrWhiteSpace(pair.Value.Name))
            {
                pair.Value.Name = pair.Key;
            }
        }

        foreach (var pair in areas)
        {
            pair.Value.Key = pair.Key;
            pair.Value.AdjacentAreas ??= new List<string>();
        }

        foreach (var pair in vaults)
        {
            pair.Value.Key = pair.Key;
        }

        return new GameDataSnapshot
        {
            Version = version,
            DataDirectory = directory,
            Items = items,
            ItemsByTypeId = itemsByTypeId,
            ItemsByInternalName = itemsByInternalName,
            Npcs = npcs,
            Quests = quests,
            Skills = skills,
            Areas = areas,
            Vaults = vaults
        };
    }

    public async Task<string?> ReadRawFileAsync(
        int version,
        string name,
        CancellationToken cancellationToken = default)
    {
        var path = AppPaths.GetGameDataFile(version, name);
        return File.Exists(path)
            ? await File.ReadAllTextAsync(path, cancellationToken)
            : null;
    }

    private static async Task<Dictionary<string, T>> ReadDictionaryAsync<T>(
        string directory,
        string name,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(directory, $"{name}.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Game data file is missing: {path}", path);
        }

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var result = JsonSerializer.Deserialize<Dictionary<string, T>>(bytes, JsonFile.Options);

        return result ?? new Dictionary<string, T>();
    }

    private static int ParseTypeId(string key)
    {
        if (!key.StartsWith("item_", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        return int.TryParse(key[5..], out var value) ? value : 0;
    }

    private static int? FindNewestVersionFolder()
    {
        if (!Directory.Exists(AppPaths.GameDataRoot))
        {
            return null;
        }

        var versions = Directory
            .EnumerateDirectories(AppPaths.GameDataRoot, "v*")
            .Select(path => int.TryParse(Path.GetFileName(path)[1..], out var value) ? value : 0)
            .Where(value => value > 0)
            .OrderByDescending(value => value)
            .ToList();

        return versions.Count > 0 ? versions[0] : null;
    }
}
