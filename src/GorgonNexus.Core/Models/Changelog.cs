namespace GorgonNexus.Core.Models;

public sealed class ChangelogDocument
{
    public ChangelogDocument(IReadOnlyList<ChangelogEntry> entries)
    {
        Entries = entries;
    }

    public IReadOnlyList<ChangelogEntry> Entries { get; }

    public ChangelogEntry? Find(string? version)
    {
        var normalized = Services.AppVersion.Normalize(version);
        return Entries.FirstOrDefault(entry =>
            string.Equals(entry.Version, normalized, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class ChangelogEntry
{
    public string Version { get; init; } = string.Empty;
    public string? Date { get; init; }
    public IReadOnlyList<ChangelogSection> Sections { get; init; } = Array.Empty<ChangelogSection>();
}

public sealed class ChangelogSection
{
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();
}
