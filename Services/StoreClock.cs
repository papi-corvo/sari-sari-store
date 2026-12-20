namespace SariSariStore.Services;

/// <summary>
/// The store's wall clock. Sales and utang are recorded in store-local time so
/// "today's sales" means today at the store, not UTC.
/// </summary>
public sealed class StoreClock
{
    private readonly TimeZoneInfo _zone;

    public StoreClock()
    {
        _zone = ResolveZone();
    }

    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _zone);

    public DateTime Today => Now.Date;

    public static string TimeZoneLabel => "Asia/Manila";

    private static TimeZoneInfo ResolveZone()
    {
        var candidates = new[]
        {
            "Asia/Manila",            // IANA, works on Linux/macOS and .NET on Windows with ICU
            "Singapore Standard Time" // Windows fallback (same UTC+8, no DST)
        };

        foreach (var id in candidates)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                // try the next id
            }
            catch (InvalidTimeZoneException)
            {
                // try the next id
            }
        }

        return TimeZoneInfo.Utc;
    }
}
