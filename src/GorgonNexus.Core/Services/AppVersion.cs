using System.Text.RegularExpressions;

namespace GorgonNexus.Core.Services;

public static class AppVersion
{
    public static string Normalize(string? version) =>
        (version ?? string.Empty).Trim().TrimStart('v', 'V');

    public static int Compare(string? left, string? right)
    {
        var a = Parse(Normalize(left));
        var b = Parse(Normalize(right));
        var length = Math.Max(a.Length, b.Length);

        for (var index = 0; index < length; index++)
        {
            var av = index < a.Length ? a[index] : 0;
            var bv = index < b.Length ? b[index] : 0;
            if (av != bv)
            {
                return av.CompareTo(bv);
            }
        }

        return 0;
    }

    private static int[] Parse(string value) =>
        value.Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var number) ? number : 0)
            .ToArray();
}
