using GorgonNexus.Core.Services;
using Xunit;

namespace GorgonNexus.Tests;

public sealed class ReleaseChecksumTests
{
    private const string HashA = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string HashB = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    [Fact]
    public void Find_MatchesCommonChecksumFileFormats()
    {
        var content =
            $"\uFEFF# release checksums\r\n" +
            $"  {HashA.ToUpperInvariant()}  GorgonNexus-framework.exe\r\n" +
            $"{HashB} *GorgonNexus.exe\r\n" +
            $"{HashA}  ./GorgonNexus-0.4.1-win-x64.zip\r\n";

        Assert.Equal(HashA, ReleaseChecksums.Find(content, "GorgonNexus-framework.exe"));
        Assert.Equal(HashB, ReleaseChecksums.Find(content, "GorgonNexus.exe"));
        Assert.Equal(HashA, ReleaseChecksums.Find(content, "GorgonNexus-0.4.1-win-x64.zip"));
        Assert.Null(ReleaseChecksums.Find(content, "GorgonNexusSetup-0.4.1.exe"));
    }

    [Fact]
    public void Find_IgnoresMalformedLines()
    {
        var content =
            $"{HashA}\r\n" +
            $"not-a-hash  GorgonNexus.exe\r\n" +
            $"// {HashB}  GorgonNexus.exe\r\n" +
            $"{HashA}  GorgonNexus-framework.exe\r\n";

        Assert.Equal(HashA, ReleaseChecksums.Find(content, "GorgonNexus-framework.exe"));
        Assert.Null(ReleaseChecksums.Find(content, "GorgonNexus.exe"));
    }

    [Fact]
    public void Find_WithoutContentOrFileName_ReturnsNull()
    {
        Assert.Null(ReleaseChecksums.Find(null, "GorgonNexus.exe"));
        Assert.Null(ReleaseChecksums.Find(string.Empty, "GorgonNexus.exe"));
        Assert.Null(ReleaseChecksums.Find($"{HashA}  GorgonNexus.exe", string.Empty));
    }

    [Theory]
    [InlineData("sha256:" + HashA, HashA)]
    [InlineData("SHA256:" + HashA, HashA)]
    [InlineData("0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF", HashA)]
    [InlineData(" " + HashA + " ", HashA)]
    public void Normalize_AcceptsDigestFormats(string value, string expected)
    {
        Assert.Equal(expected, ReleaseChecksums.Normalize(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sha256:")]
    [InlineData("sha512:" + HashA)]
    [InlineData("0123456789abcdef")]
    [InlineData("zz23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public void Normalize_RejectsInvalidValues(string? value)
    {
        Assert.Null(ReleaseChecksums.Normalize(value));
    }

    [Fact]
    public void Matches_ComparesHashesRegardlessOfCaseAndPrefix()
    {
        Assert.True(ReleaseChecksums.Matches(HashA, HashA));
        Assert.True(ReleaseChecksums.Matches("sha256:" + HashA.ToUpperInvariant(), HashA));
        Assert.False(ReleaseChecksums.Matches(HashA, HashB));
        Assert.False(ReleaseChecksums.Matches(HashA, null));
        Assert.False(ReleaseChecksums.Matches("invalid", HashA));
    }

    [Fact]
    public async Task ComputeFileSha256Async_MatchesKnownHash()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gorgon-checksum-{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(path, "abc");

            var hash = await ReleaseChecksums.ComputeFileSha256Async(path);

            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
