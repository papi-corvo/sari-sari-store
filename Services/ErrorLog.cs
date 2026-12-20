namespace SariSariStore.Services;

/// <summary>
/// Unhandled errors go to a daily text file in App_Data/logs so problems can be
/// checked later without showing technical details on screen.
/// </summary>
public static class ErrorLog
{
    private static readonly object Gate = new();

    public static void Write(Exception exception, HttpContext context, string contentRoot)
    {
        try
        {
            var folder = Path.Combine(contentRoot, "App_Data", "logs");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, $"errors-{DateTime.Now:yyyy-MM-dd}.log");
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context.Request.Method} {context.Request.Path}{context.Request.QueryString}\n{exception}\n\n";

            lock (Gate)
            {
                File.AppendAllText(file, line);
            }
        }
        catch
        {
            // Logging must never break the app.
        }
    }
}
