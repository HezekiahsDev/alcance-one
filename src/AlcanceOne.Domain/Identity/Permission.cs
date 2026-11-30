using System.Text.RegularExpressions;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Domain.Identity;

public sealed class Permission : BaseEntity<Guid>
{
    private static readonly Regex KeyPattern = new(
        "^[a-z0-9]+(?:[.-][a-z0-9]+)*$",
        RegexOptions.Compiled);

    private Permission()
    {
    }

    public string Key { get; private set; } = default!;

    public PermissionScope Scope { get; private set; }

    public string? Description { get; private set; }

    public static Permission Create(string key, PermissionScope scope, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Permission key cannot be empty.", nameof(key));
        }

        var normalizedKey = key.Trim().ToLowerInvariant();

        if (!KeyPattern.IsMatch(normalizedKey))
        {
            throw new ArgumentException("Permission key has an invalid format.", nameof(key));
        }

        return new Permission
        {
            Id = Guid.NewGuid(),
            Key = normalizedKey,
            Scope = scope,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };
    }
}
