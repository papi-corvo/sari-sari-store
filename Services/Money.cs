using System.Globalization;

namespace SariSariStore.Services;

/// <summary>
/// All money in this app is integer centavos. This is the only place it becomes
/// text, so pesos never drift through floating point.
/// </summary>
public static class Money
{
    public static string Peso(long centavos)
        => "₱" + (centavos / 100m).ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>Compact amount for tight table columns, e.g. 1,234.50</summary>
    public static string Amount(long centavos)
        => (centavos / 100m).ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>For form inputs: plain "12.50" with no symbol or separators.</summary>
    public static string Input(long centavos)
        => (centavos / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    public static bool TryParse(string? input, out long centavos)
    {
        centavos = 0;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var cleaned = input
            .Replace("₱", "")
            .Replace(",", "")
            .Replace(" ", "")
            .Trim();

        if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        centavos = (long)Math.Round(value * 100m, MidpointRounding.AwayFromZero);
        return true;
    }
}
