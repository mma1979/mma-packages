using System.Collections.Concurrent;

namespace Mma.Common.Helpers;

public static class WildcardHelper
{
    private const int MaxCachedPatterns = 2048;
    private static readonly ConcurrentDictionary<string, Regex> PatternCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// ReDoS-safe, case-insensitive wildcard match using .NET NonBacktracking regex engine.
    /// </summary>
    public static bool IsMatch(string pattern, string input)
    {
        if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        var trimmedPattern = pattern.Trim();
        var trimmedInput = input.Trim();

        if (trimmedPattern == "*")
        {
            return true;
        }

        if (!trimmedPattern.Contains('*') && !trimmedPattern.Contains('?'))
        {
            return string.Equals(trimmedPattern, trimmedInput, StringComparison.OrdinalIgnoreCase);
        }

        if (PatternCache.Count >= MaxCachedPatterns)
        {
            PatternCache.Clear();
        }

        var regex = PatternCache.GetOrAdd(trimmedPattern, static p =>
        {
            var regexPattern = "^" + Regex.Escape(p)
                .Replace("\\*", ".*")
                .Replace("\\?", ".") + "$";
            return new Regex(regexPattern, RegexOptions.IgnoreCase | RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
        });

        return regex.IsMatch(trimmedInput);
    }

    /// <summary>
    /// Matches a resource pattern (e.g. "roles/*" or "roles") against a resource key (e.g. "roles" or "roles/getall").
    /// </summary>
    public static bool IsResourceMatch(string pattern, string resource)
    {
        if (string.IsNullOrWhiteSpace(pattern) || string.IsNullOrWhiteSpace(resource))
        {
            return false;
        }

        if (IsMatch(pattern, resource))
        {
            return true;
        }

        // Normalize "roles/*" to also match bare resource key "roles"
        var trimmed = pattern.Trim();
        if (trimmed.EndsWith("/*", StringComparison.Ordinal))
        {
            var basePattern = trimmed[..^2];
            return IsMatch(basePattern, resource);
        }

        return false;
    }
}
