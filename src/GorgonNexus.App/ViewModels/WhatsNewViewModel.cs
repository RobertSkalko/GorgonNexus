using System.Diagnostics;
using System.Globalization;
using System.Windows.Input;
using GorgonNexus.Core.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class WhatsNewViewModel
{
    public WhatsNewViewModel(
        IReadOnlyList<ChangelogEntry> entries,
        string? previousVersion,
        string currentVersion,
        string? releaseUrl,
        bool isUpdate)
    {
        Entries = entries
            .Select(entry => new WhatsNewReleaseViewModel
            {
                VersionLabel = $"Version {entry.Version}",
                DateLabel = FormatDate(entry.Date),
                Sections = entry.Sections
                    .Select(section => new WhatsNewSectionViewModel
                    {
                        Title = section.Title,
                        Items = section.Items
                    })
                    .ToList()
            })
            .ToList();

        Title = isUpdate
            ? $"Updated to Gorgon Nexus {currentVersion}"
            : $"What's new in Gorgon Nexus {currentVersion}";

        if (isUpdate && !string.IsNullOrWhiteSpace(previousVersion))
        {
            Subtitle = entries.Count > 1
                ? $"Here's everything that changed since Gorgon Nexus {previousVersion}."
                : $"Here's what changed since Gorgon Nexus {previousVersion}.";
        }
        else if (isUpdate)
        {
            Subtitle = "Here's what changed in this release.";
        }
        else
        {
            Subtitle = "Here's what changed in the version you're running.";
        }

        HasEntries = Entries.Count > 0;
        ReleaseUrl = releaseUrl;
        OpenReleaseCommand = new RelayCommand(OpenRelease, () => !string.IsNullOrWhiteSpace(ReleaseUrl));
    }

    public string Title { get; }
    public string Subtitle { get; }
    public IReadOnlyList<WhatsNewReleaseViewModel> Entries { get; }
    public bool HasEntries { get; }
    public string? ReleaseUrl { get; }
    public ICommand OpenReleaseCommand { get; }

    private void OpenRelease()
    {
        if (string.IsNullOrWhiteSpace(ReleaseUrl) ||
            !Uri.TryCreate(ReleaseUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri.AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private static string FormatDate(string? date)
    {
        if (string.IsNullOrWhiteSpace(date))
        {
            return string.Empty;
        }

        return DateTime.TryParseExact(
            date,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed)
            ? parsed.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)
            : date;
    }
}

public sealed class WhatsNewReleaseViewModel
{
    public string VersionLabel { get; init; } = string.Empty;
    public string DateLabel { get; init; } = string.Empty;
    public IReadOnlyList<WhatsNewSectionViewModel> Sections { get; init; } = Array.Empty<WhatsNewSectionViewModel>();
}

public sealed class WhatsNewSectionViewModel
{
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();
}
