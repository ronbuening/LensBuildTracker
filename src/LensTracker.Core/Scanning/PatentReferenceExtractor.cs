using System.Text.RegularExpressions;
using LensTracker.Core.Domain;

namespace LensTracker.Core.Scanning;

public sealed class PatentReferenceExtractor
{
    private static readonly Regex PatentPattern = new(
        @"(?<![A-Za-z0-9])(?<jurisdiction>US|JP|WO|EP)[\s._/-]*(?<number>\d(?:[\d\s._/-]*\d){4,})(?:[\s._/-]*(?<kind>[A-Z]\d?))?(?![A-Za-z0-9])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public IReadOnlyList<PatentReference> Extract(string text, string sourceFile)
    {
        var references = new Dictionary<string, PatentReference>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in PatentPattern.Matches(text))
        {
            var jurisdiction = match.Groups["jurisdiction"].Value.ToUpperInvariant();
            var digits = Regex.Replace(match.Groups["number"].Value, @"\D", string.Empty);
            var kindCode = match.Groups["kind"].Success
                ? match.Groups["kind"].Value.ToUpperInvariant()
                : null;
            var normalizedValue = jurisdiction + digits + kindCode;

            references.TryAdd(
                normalizedValue,
                new PatentReference(
                    match.Value,
                    normalizedValue,
                    jurisdiction,
                    kindCode,
                    sourceFile,
                    0.95));
        }

        return references.Values
            .OrderBy(reference => reference.NormalizedValue, StringComparer.Ordinal)
            .ToList();
    }
}
