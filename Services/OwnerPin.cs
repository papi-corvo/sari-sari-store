using System.Security.Cryptography;
using System.Text;

namespace SariSariStore.Services;

/// <summary>
/// One owner PIN protects sensitive actions. Only a salted PBKDF2 hash is stored,
/// never the PIN itself.
/// </summary>
public static class OwnerSession
{
    private const string Key = "OwnerUnlocked";

    public static bool IsUnlocked(HttpContext context)
        => context.Session.GetString(Key) == "1";

    public static void Unlock(HttpContext context)
        => context.Session.SetString(Key, "1");

    public static void Lock(HttpContext context)
        => context.Session.Remove(Key);
}

public static class OwnerPin
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static bool IsValidFormat(string? pin)
        => pin is { Length: >= 4 and <= 8 } && pin.All(char.IsAsciiDigit);

    public static string Hash(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(pin),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return $"pbkdf2:{Iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string? stored, string? pin)
    {
        if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(pin))
        {
            return false;
        }

        var parts = stored.Split(':');
        if (parts.Length != 4 || parts[0] != "pbkdf2" || !int.TryParse(parts[1], out var iterations))
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(pin),
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expected.Length);

            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
