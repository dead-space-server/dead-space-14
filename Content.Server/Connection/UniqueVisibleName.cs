using System;
using System.Linq;

namespace Content.Server.Connection;

internal static class UniqueVisibleName
{
    public const int MaxLength = 32;

    public static string WithSuffix(string baseName, int suffix)
    {
        if (suffix <= 1)
            return Truncate(baseName, MaxLength);

        var suffixText = "_" + suffix;
        var maxBase = Math.Max(1, MaxLength - suffixText.Length);
        return Truncate(baseName, maxBase) + suffixText;
    }

    public static bool IsPinnedVariant(string requested, string candidate)
    {
        if (string.Equals(candidate, requested, StringComparison.Ordinal))
            return true;

        var prefix = requested + "_";
        if (!candidate.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var rest = candidate[prefix.Length..];
        return rest.Length > 0 && rest[0] != '0' && rest.All(char.IsDigit);
    }

    public static string RetiredMigratedName(Guid userId)
    {
        return "migrated-" + userId.ToString("N");
    }

    public static bool IsRetiredMigratedName(string name)
    {
        return name.StartsWith("migrated-", StringComparison.Ordinal);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
            return value;

        return value[..maxLength];
    }
}
