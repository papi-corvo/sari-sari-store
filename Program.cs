using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromHours(8);
});
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

// Forms and checkouts are tiny; refuse oversized uploads.
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 256 * 1024;
});

// One SQLite file on disk: no server to install, backup = copy one file.
var connectionString = builder.Configuration.GetConnectionString("Default")
                       ?? "Data Source=App_Data/sari-sari.db";
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

builder.Services.AddSingleton<StoreClock>();
builder.Services.AddScoped<SaleService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<CreditService>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddHostedService<BackupWorker>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ProductImages>();

var app = builder.Build();

// Create/upgrade the database and seed a starter catalogue on first run.
using (var scope = app.Services.CreateScope())
{
    var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (connectionString.Contains("Data Source="))
    {
        var dbPath = connectionString.Split("Data Source=")[1].Split(';')[0];
        var dir = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(env.ContentRootPath, dbPath)));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    if (db.Database.GetMigrations().Any())
    {
        db.Database.Migrate();
    }
    else
    {
        db.Database.EnsureCreated();
    }

    DbSeeder.Seed(db);
}

// Simple response safeguards for a store-local app.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    headers["Content-Security-Policy"] =
        "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; " +
        "script-src 'self' 'unsafe-inline'; font-src 'self'; connect-src 'self' ws://localhost:*; object-src 'none'; " +
        "frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await next();
});

// Unhandled errors: write details to the log file, show the friendly error page.
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        ErrorLog.Write(ex, context, app.Environment.ContentRootPath);
        if (!context.Response.HasStarted)
        {
            context.Response.Clear();
            context.Response.Redirect("/Error");
        }
    }
});

// Owner login state lives in a server-side session (cookie ends when the browser closes).
app.UseSession();

// Login gate: everything needs the Owner PIN first. Only the login page, error page
// and local assets (CSS, JS, fonts, images) are served without logging in.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var isOpen = path.StartsWithSegments("/Login")
                 || path.StartsWithSegments("/Error")
                 || path.StartsWithSegments("/css")
                 || path.StartsWithSegments("/js")
                 || path.StartsWithSegments("/fonts")
                 || path.StartsWithSegments("/img")
                 || path.StartsWithSegments("/_framework")
                 || path.StartsWithSegments("/favicon");

    if (isOpen || OwnerSession.IsUnlocked(context))
    {
        await next();
        return;
    }

    if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
    {
        var target = context.Request.Path + context.Request.QueryString;
        context.Response.Redirect("/Login?returnUrl=" + Uri.EscapeDataString(target));
    }
    else
    {
        context.Response.Redirect("/Login");
    }
});

// No UseHttpsRedirection: the app only listens on localhost over plain HTTP.

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
