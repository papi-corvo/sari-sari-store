using System.Globalization;
using System.Text;

namespace SariSariStore.Services;

/// <summary>What kind of text a field accepts, so each field allows only the characters it needs.</summary>
public enum TextKind
{
    PersonName,
    ProductName,
    StoreName,
    Unit,
    Phone,
    Note,
    ProductSearch,
    CustomerSearch
}

/// <summary>
/// Text inputs are cleaned before they reach the database: runs of spaces and
/// control characters become one space, the ends are trimmed, and the length is capped.
/// </summary>
public static class InputText
{
    public static string? SingleLine(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var builder = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var c in value)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        if (builder.Length == 0)
        {
            return null;
        }

        var cleaned = builder.ToString();
        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength].TrimEnd();
    }

    /// <summary>True when every character in the value is allowed for this kind of text.</summary>
    public static bool IsAllowed(string? value, TextKind kind)
    {
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        foreach (var c in value)
        {
            if (!IsAllowedChar(c, kind))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Strips characters a field does not allow. Used for GET search boxes.</summary>
    public static string? CleanAllowed(string? value, int maxLength, TextKind kind)
    {
        var single = SingleLine(value, maxLength);
        if (single is null)
        {
            return null;
        }

        var builder = new StringBuilder(single.Length);
        foreach (var c in single)
        {
            if (IsAllowedChar(c, kind))
            {
                builder.Append(c);
            }
        }

        return SingleLine(builder.ToString(), maxLength);
    }

    public static string AllowedError(TextKind kind) => kind switch
    {
        TextKind.PersonName => "Use letters, spaces, and . ' - only.",
        TextKind.ProductName => "Use letters, numbers, spaces, and . ' ( ) - / & only.",
        TextKind.StoreName => "Use letters, numbers, spaces, and . ' - & only.",
        TextKind.Unit => "Use letters, numbers, and spaces only.",
        TextKind.Phone => "Use digits, spaces, and + only.",
        TextKind.Note => "Use letters, numbers, spaces, and . , ' ( ) - / & only.",
        _ => "That text has characters that are not allowed."
    };

    private static bool IsAllowedChar(char c, TextKind kind)
    {
        if (c == ' ')
        {
            return true;
        }

        if (kind == TextKind.Phone)
        {
            return c is (>= '0' and <= '9') or '+';
        }

        if (char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        {
            return true;
        }

        return kind switch
        {
            TextKind.PersonName => c is '.' or '\'' or '-',
            TextKind.ProductName or TextKind.ProductSearch => c is '.' or '\'' or '(' or ')' or '-' or '/' or '&',
            TextKind.StoreName => c is '.' or '\'' or '-' or '&',
            TextKind.Note => c is '.' or ',' or '\'' or '(' or ')' or '-' or '/' or '&',
            TextKind.CustomerSearch => c is '.' or '\'' or '-' or '+',
            _ => false
        };
    }
}
