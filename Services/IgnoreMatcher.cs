using System.Text.RegularExpressions;

namespace FileWatcher.Services;

public sealed class IgnoreMatcher
{
    private readonly List<IgnoreRule> _rules;

    public IgnoreMatcher(IEnumerable<string> patterns)
    {
        _rules = patterns.Select(static pattern => new IgnoreRule(pattern)).ToList();
    }

    public bool IsIgnored(string relativePath)
    {
        var normalized = NormalizeRelativePath(relativePath);
        return _rules.Any(rule => rule.IsMatch(normalized));
    }

    public static string NormalizeRelativePath(string relativePath)
    {
        return relativePath.Replace('\\', '/').TrimStart('/');
    }

    private sealed class IgnoreRule
    {
        private readonly string _normalizedPattern;
        private readonly Regex? _regex;
        private readonly bool _isDirectoryPrefix;

        public IgnoreRule(string pattern)
        {
            _normalizedPattern = NormalizeRelativePath(pattern.Trim());
            _isDirectoryPrefix = _normalizedPattern.EndsWith('/');

            if (ContainsWildcards(_normalizedPattern))
            {
                _regex = BuildRegex(_normalizedPattern);
            }
        }

        public bool IsMatch(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(_normalizedPattern))
            {
                return false;
            }

            if (_regex is not null)
            {
                return _regex.IsMatch(relativePath);
            }

            if (_isDirectoryPrefix)
            {
                return relativePath.StartsWith(_normalizedPattern, StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(relativePath, _normalizedPattern, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsWildcards(string value) => value.Contains('*') || value.Contains('?');

        private static Regex BuildRegex(string pattern)
        {
            var regexPattern = "^" + Regex.Escape(pattern)
                .Replace(@"\*", ".*")
                .Replace(@"\?", ".") + "$";

            return new Regex(regexPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}
