using GorgonNexus.Core.Services;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class ChangelogTests
{
    private const string Sample = """
        # Changelog

        Intro text.

        ## [1.2.0] - 2026-12-19

        ### Added
        - New **feature** with `code` and a [link](https://example.com).
        - Another feature that wraps
          onto a second line.

        ### Fixed
        - Fixed a bug.

        ## [1.1.0] - 2026-12-10

        ### Changed
        - Changed something.

        ## [1.0.0] - 2026-12-01

        ### Added
        - First release.
        """;

    [Fact]
    public void Parse_ReadsReleasesSectionsAndItems()
    {
        var document = ChangelogService.Parse(Sample);

        Assert.Equal(3, document.Entries.Count);
        Assert.Equal("1.2.0", document.Entries[0].Version);
        Assert.Equal("2026-12-19", document.Entries[0].Date);
        Assert.Equal(2, document.Entries[0].Sections.Count);
        Assert.Equal("Added", document.Entries[0].Sections[0].Title);
        Assert.Equal(
            new[]
            {
                "New feature with code and a link.",
                "Another feature that wraps onto a second line."
            },
            document.Entries[0].Sections[0].Items);
        Assert.Equal("Fixed", document.Entries[0].Sections[1].Title);
        Assert.Equal(new[] { "Fixed a bug." }, document.Entries[0].Sections[1].Items);
    }

    [Fact]
    public void GetEntriesSince_ReturnsNewerVersionsUpToCurrent()
    {
        var document = ChangelogService.Parse(Sample);

        var entries = ChangelogService.GetEntriesSince(document, "1.0.0", "1.2.0");

        Assert.Equal(new[] { "1.2.0", "1.1.0" }, entries.Select(entry => entry.Version));
    }

    [Fact]
    public void GetEntriesSince_WithoutPreviousVersion_ReturnsOnlyCurrent()
    {
        var document = ChangelogService.Parse(Sample);

        var entries = ChangelogService.GetEntriesSince(document, string.Empty, "1.2.0");

        Assert.Equal(new[] { "1.2.0" }, entries.Select(entry => entry.Version));
    }

    [Fact]
    public void GetEntriesSince_DoesNotLeakFutureVersions()
    {
        var document = ChangelogService.Parse(Sample);

        var entries = ChangelogService.GetEntriesSince(document, "1.0.0", "1.1.0");

        Assert.Equal(new[] { "1.1.0" }, entries.Select(entry => entry.Version));
    }

    [Fact]
    public void Parse_WithoutMarkdown_ReturnsEmptyDocument()
    {
        var document = ChangelogService.Parse(string.Empty);

        Assert.Empty(document.Entries);
    }

    [Fact]
    public void BundledChangelog_HasEntryForCurrentVersion()
    {
        var version = typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? string.Empty;

        Assert.NotNull(ChangelogService.Bundled.Find(version));
    }

    [Theory]
    [InlineData("0.4.0", "0.3.9", 1)]
    [InlineData("0.3.0", "0.3.0", 0)]
    [InlineData("0.2.4", "0.3.0", -1)]
    [InlineData("v0.3.0", "0.3.0", 0)]
    [InlineData("0.10.0", "0.9.9", 1)]
    public void AppVersion_ComparesNumericSegments(string left, string right, int expectedSign)
    {
        Assert.Equal(expectedSign, Math.Sign(AppVersion.Compare(left, right)));
    }
}
