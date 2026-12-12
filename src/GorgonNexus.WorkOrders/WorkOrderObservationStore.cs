using GorgonNexus.Core.Services;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.WorkOrders;

public sealed class WorkOrderObservationStore
{
    private readonly object _sync = new();
    private readonly string _path;
    private readonly Dictionary<string, WorkOrderObservation> _entries =
        new(StringComparer.OrdinalIgnoreCase);

    public WorkOrderObservationStore(string path)
    {
        _path = path;
    }

    public bool IsDirty { get; private set; }

    public void Load()
    {
        var file = JsonFile.Read<WorkOrderObservationFile>(_path) ?? new WorkOrderObservationFile();
        lock (_sync)
        {
            _entries.Clear();
            foreach (var entry in file.Entries)
            {
                _entries[Key(entry.CharacterName, entry.ServerName, entry.QuestKey)] = entry;
            }
        }
    }

    public WorkOrderObservation? Get(string character, string server, string questKey)
    {
        lock (_sync)
        {
            return _entries.TryGetValue(Key(character, server, questKey), out var entry)
                ? entry
                : null;
        }
    }

    public void Upsert(WorkOrderObservation observation)
    {
        lock (_sync)
        {
            _entries[Key(observation.CharacterName, observation.ServerName, observation.QuestKey)] =
                observation;
            IsDirty = true;
        }
    }

    public void Remove(string character, string server, string questKey)
    {
        lock (_sync)
        {
            if (_entries.Remove(Key(character, server, questKey)))
            {
                IsDirty = true;
            }
        }
    }

    public void RemoveCharacter(string character, string server)
    {
        lock (_sync)
        {
            var keys = _entries.Keys
                .Where(key => key.StartsWith($"{character}\u001f{server}\u001f", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var key in keys)
            {
                _entries.Remove(key);
                IsDirty = true;
            }
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        WorkOrderObservationFile file;
        lock (_sync)
        {
            file = new WorkOrderObservationFile
            {
                Entries = _entries.Values
                    .OrderBy(value => value.CharacterName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(value => value.ServerName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(value => value.QuestKey, StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };
            IsDirty = false;
        }

        await JsonFile.WriteAsync(_path, file, cancellationToken);
    }

    private static string Key(string character, string server, string questKey) =>
        $"{character}\u001f{server}\u001f{questKey}";
}
