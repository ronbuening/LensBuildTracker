using System.Text.RegularExpressions;

namespace LensTracker.Core.Scanning;

public static class LensKeyNormalizer
{
    private static readonly Regex MarkIiPattern = new(@"\b(?:mk|mark)\s*ii\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex AperturePattern = new(@"\bf\s*[/\-_ ]?\s*(\d+)[.\-_ ]?(\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex PunctuationPattern = new(@"[^a-z0-9]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string NormalizeFileName(string fileName)
    {
        var candidate = GetLensNameCandidate(fileName).ToLowerInvariant();
        candidate = MarkIiPattern.Replace(candidate, "ii");
        candidate = AperturePattern.Replace(candidate, "f$1$2");

        return PunctuationPattern.Replace(candidate, string.Empty);
    }

    public static string GetLensNameCandidate(string fileName)
    {
        var candidate = fileName;

        if (candidate.EndsWith(".analysis.md", StringComparison.OrdinalIgnoreCase))
        {
            return candidate[..^".analysis.md".Length];
        }

        if (candidate.EndsWith(".data.ts", StringComparison.OrdinalIgnoreCase))
        {
            return candidate[..^".data.ts".Length];
        }

        return candidate;
    }
}
