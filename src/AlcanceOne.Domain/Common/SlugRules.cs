using System.Text.RegularExpressions;

namespace AlcanceOne.Domain.Common;

public static partial class SlugRules
{
    public static string Normalize(string value, string paramName = "slug")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Slug cannot be empty.", paramName);
        }

        var normalized = value.Trim().ToLowerInvariant().Replace(' ', '-');

        if (!SlugPattern().IsMatch(normalized))
        {
            throw new ArgumentException(
                "Slug must contain only lowercase letters, numbers, and single hyphens, and must start and end with a letter or number.",
                paramName);
        }

        return normalized;
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}
