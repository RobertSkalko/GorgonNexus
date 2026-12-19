using System.Security.Cryptography;

namespace GorgonNexus.Core.Services;

public static class ReleaseChecksums
{
    public const string FileName = "SHA256SUMS.txt";

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        if (text.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            text = text["sha256:".Length..];
        }

        if (text.Length != 64)
        {
            return null;
        }

        foreach (var character in text)
        {
            if (!Uri.IsHexDigit(character))
            {
                return null;
            }
        }

        return text.ToLowerInvariant();
    }

    public static string? Find(string? content, string? fileName)
    {
        if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        var target = Path.GetFileName(fileName.Trim());
        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.Trim().Trim('\uFEFF');
            if (line.Length == 0 ||
                line.StartsWith('#') ||
                line.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            var hash = Normalize(parts[0]);
            if (hash is null)
            {
                continue;
            }

            var name = parts[1].TrimStart('*');
            if (name.StartsWith("./", StringComparison.Ordinal))
            {
                name = name[2..];
            }

            if (string.Equals(Path.GetFileName(name), target, StringComparison.OrdinalIgnoreCase))
            {
                return hash;
            }
        }

        return null;
    }

    public static bool Matches(string? expected, string? actual)
    {
        var left = Normalize(expected);
        var right = Normalize(actual);
        if (left is null || right is null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(left),
            Convert.FromHexString(right));
    }

    public static async Task<string> ComputeFileSha256Async(
        string path,
        CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
