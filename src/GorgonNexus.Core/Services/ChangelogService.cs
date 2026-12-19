using System.Text;
using System.Text.RegularExpressions;
using GorgonNexus.Core.Models;

namespace GorgonNexus.Core.Services;

public static class ChangelogService
{
    private const string ResourceName = "GorgonNexus.Core.Changelog.md";

    private static readonly Lazy<ChangelogDocument> BundledDocument = new(LoadBundled);
    private static readonly Regex ReleaseHeading = new(
        @"^##\s+\[?v?(?<version>\d+\.\d+\.\d+)\]?(?:\s*[-–—]\s*(?<date>\d{4}-\d{2}-\d{2}))?",
        RegexOptions.Compiled);
    private static readonly Regex SectionHeading = new(
        @"^###\s+(?<title>.+?)\s*$",
        RegexOptions.Compiled);
    private static readonly Regex BulletLine = new(
        @"^\s*[-*]\s+(?<text>.+?)\s*$",
        RegexOptions.Compiled);
    private static readonly Regex MarkdownLink = new(
        @"\[(?<text>[^\]]+)\]\((?<url>[^)]+)\)",
        RegexOptions.Compiled,
        TimeSpan.FromSeconds(1));

    public static ChangelogDocument Bundled => BundledDocument.Value;

    public static ChangelogDocument Parse(string? markdown)
    {
        var entries = new List<ChangelogEntry>();
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new ChangelogDocument(entries);
        }

        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var sections = new List<ChangelogSection>();
        var items = new List<string>();
        string? version = null;
        string? date = null;
        string? sectionTitle = null;
        var lastItemIndex = -1;

        void FlushSection()
        {
            if (sectionTitle is not null || items.Count > 0)
            {
                var title = string.IsNullOrWhiteSpace(sectionTitle) ? "Notes" : sectionTitle;
                sections.Add(new ChangelogSection
                {
                    Title = title,
                    Items = items.ToArray()
                });
            }

            items = new List<string>();
            sectionTitle = null;
            lastItemIndex = -1;
        }

        void FlushEntry()
        {
            FlushSection();
            if (version is not null)
            {
                entries.Add(new ChangelogEntry
                {
                    Version = version,
                    Date = date,
                    Sections = sections.ToArray()
                });
            }

            sections = new List<ChangelogSection>();
            version = null;
            date = null;
        }

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
            {
                lastItemIndex = -1;
                continue;
            }

            var releaseMatch = ReleaseHeading.Match(line);
            if (releaseMatch.Success)
            {
                FlushEntry();
                version = releaseMatch.Groups["version"].Value;
                date = releaseMatch.Groups["date"].Success ? releaseMatch.Groups["date"].Value : null;
                continue;
            }

            if (line.StartsWith("# ", StringComparison.Ordinal) || line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (version is not null)
                {
                    FlushEntry();
                }

                continue;
            }

            if (version is null)
            {
                continue;
            }

            var sectionMatch = SectionHeading.Match(line);
            if (sectionMatch.Success)
            {
                FlushSection();
                sectionTitle = CleanInline(sectionMatch.Groups["title"].Value);
                continue;
            }

            var bulletMatch = BulletLine.Match(line);
            if (bulletMatch.Success)
            {
                items.Add(CleanInline(bulletMatch.Groups["text"].Value));
                lastItemIndex = items.Count - 1;
                continue;
            }

            if (char.IsWhiteSpace(rawLine, 0) && lastItemIndex >= 0)
            {
                items[lastItemIndex] = $"{items[lastItemIndex]} {CleanInline(line)}".Trim();
                continue;
            }

            sectionTitle ??= "Notes";
            items.Add(CleanInline(line));
            lastItemIndex = items.Count - 1;
        }

        FlushEntry();
        return new ChangelogDocument(entries);
    }

    public static IReadOnlyList<ChangelogEntry> GetEntriesSince(
        ChangelogDocument document,
        string? previousVersion,
        string currentVersion)
    {
        var previous = AppVersion.Normalize(previousVersion);
        var current = AppVersion.Normalize(currentVersion);
        var entries = document.Entries
            .Where(entry => AppVersion.Compare(entry.Version, current) <= 0)
            .Where(entry => previous.Length == 0
                ? AppVersion.Compare(entry.Version, current) == 0
                : AppVersion.Compare(entry.Version, previous) > 0)
            .OrderByDescending(entry => entry.Version, VersionComparer.Instance)
            .ToList();

        if (entries.Count == 0 && AppVersion.Compare(current, previous) > 0)
        {
            var currentEntry = document.Find(current);
            if (currentEntry is not null)
            {
                entries.Add(currentEntry);
            }
        }

        return entries;
    }

    public static IReadOnlyList<ChangelogEntry> GetCurrentEntries(
        ChangelogDocument document,
        string currentVersion)
    {
        var entries = GetEntriesSince(document, null, currentVersion);
        if (entries.Count > 0)
        {
            return entries;
        }

        var current = document.Find(currentVersion);
        if (current is not null)
        {
            return new[] { current };
        }

        return document.Entries.Count > 0
            ? new[] { document.Entries[0] }
            : Array.Empty<ChangelogEntry>();
    }

    private static ChangelogDocument LoadBundled()
    {
        try
        {
            using var stream = typeof(ChangelogService).Assembly.GetManifestResourceStream(ResourceName);
            if (stream is null)
            {
                return new ChangelogDocument(Array.Empty<ChangelogEntry>());
            }

            using var reader = new StreamReader(stream, Encoding.UTF8);
            return Parse(reader.ReadToEnd());
        }
        catch
        {
            return new ChangelogDocument(Array.Empty<ChangelogEntry>());
        }
    }

    private static string CleanInline(string text)
    {
        var value = MarkdownLink.Replace(text, match => match.Groups["text"].Value);
        return value
            .Replace("**", string.Empty, StringComparison.Ordinal)
            .Replace("__", string.Empty, StringComparison.Ordinal)
            .Replace("`", string.Empty, StringComparison.Ordinal)
            .Trim();
    }

    private sealed class VersionComparer : IComparer<string>
    {
        public static readonly VersionComparer Instance = new();

        public int Compare(string? x, string? y) => AppVersion.Compare(x, y);
    }
}
