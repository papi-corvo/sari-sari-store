using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Settings;

public class IndexModel(AppDbContext db, BackupService backups) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Store name is required."), StringLength(80)]
    public string StoreName { get; set; } = "";

    [BindProperty] public string? NewPin { get; set; }
    [BindProperty] public string? ConfirmPin { get; set; }
    [BindProperty] public string? BackupFile { get; set; }

    public string DatabaseFile { get; private set; } = "";
    public bool HasOwnerPin { get; private set; }
    public List<BackupInfo> Backups { get; private set; } = new();

    public void OnGet() => Load();

    public IActionResult OnPost()
    {
        if (DenyIfLocked() is { } denied)
        {
            return denied;
        }

        if (!ModelState.IsValid)
        {
            LoadLists();
            return Page();
        }

        var storeName = InputText.SingleLine(StoreName, 80);
        if (storeName is null)
        {
            ModelState.AddModelError(nameof(StoreName), "Store name is required.");
            LoadLists();
            return Page();
        }

        if (!InputText.IsAllowed(storeName, TextKind.StoreName))
        {
            ModelState.AddModelError(nameof(StoreName), InputText.AllowedError(TextKind.StoreName));
            LoadLists();
            return Page();
        }

        Set("StoreName", storeName);
        db.SaveChanges();

        TempData["Message"] = "Settings saved.";
        return RedirectToPage();
    }

    public IActionResult OnPostSignOutAsync()
    {
        OwnerSession.Lock(HttpContext);
        return RedirectToPage("/Login");
    }

    public IActionResult OnPostSetPinAsync()
    {
        var stored = Get("OwnerPin", "");
        var hasPin = !string.IsNullOrEmpty(stored);

        if (hasPin && !OwnerSession.IsUnlocked(HttpContext))
        {
            TempData["Error"] = "Log in with your Owner PIN first.";
            return RedirectToPage();
        }

        if (!OwnerPin.IsValidFormat(NewPin))
        {
            TempData["Error"] = "Use 4 to 8 digits for the PIN.";
            return RedirectToPage();
        }

        if (NewPin != ConfirmPin)
        {
            TempData["Error"] = "The two PIN entries do not match.";
            return RedirectToPage();
        }

        Set("OwnerPin", OwnerPin.Hash(NewPin!));
        db.SaveChanges();

        // The owner just proved they know the PIN, so keep the tools open.
        OwnerSession.Unlock(HttpContext);

        TempData["Message"] = hasPin ? "Owner PIN changed." : "Owner PIN set.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRestoreAsync()
    {
        var stored = Get("OwnerPin", "");
        if (string.IsNullOrEmpty(stored))
        {
            TempData["Error"] = "Set an Owner PIN first. Then you can restore backups.";
            return RedirectToPage();
        }

        if (!OwnerSession.IsUnlocked(HttpContext))
        {
            TempData["Error"] = "Log in with your Owner PIN first.";
            return RedirectToPage();
        }

        var error = await backups.RestoreAsync(BackupFile);
        if (error is not null)
        {
            TempData["Error"] = error;
            return RedirectToPage();
        }

        TempData["Message"] = "Backup restored. A safety copy of the previous data was saved.";
        return RedirectToPage();
    }

    /// <summary>Download a consistent copy of the SQLite file for a USB drive or phone.</summary>
    public async Task<IActionResult> OnGetBackupAsync()
    {
        if (DenyIfLocked() is { } denied)
        {
            return denied;
        }

        var source = db.Database.GetDbConnection().DataSource;
        if (string.IsNullOrWhiteSpace(source) || !System.IO.File.Exists(source))
        {
            TempData["Message"] = "Database file not found.";
            return RedirectToPage();
        }

        var temp = Path.Combine(Path.GetTempPath(), $"sari-sari-{Guid.NewGuid():N}.db");

        try
        {
            // VACUUM INTO writes a clean snapshot even while the app is running.
            var vacuumSql = $"VACUUM INTO '{temp.Replace("'", "''")}'";
            await db.Database.ExecuteSqlRawAsync(vacuumSql);
            var bytes = await System.IO.File.ReadAllBytesAsync(temp);
            var name = $"sari-sari-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.db";
            return File(bytes, "application/octet-stream", name);
        }
        catch (Exception)
        {
            // Fall back to a plain copy if the SQLite build disallows VACUUM INTO.
            var bytes = await System.IO.File.ReadAllBytesAsync(source);
            var name = $"sari-sari-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.db";
            return File(bytes, "application/octet-stream", name);
        }
        finally
        {
            if (System.IO.File.Exists(temp))
            {
                System.IO.File.Delete(temp);
            }
        }
    }

    /// <summary>When a PIN is set, owner tools need an unlocked session.</summary>
    private IActionResult? DenyIfLocked()
    {
        if (!string.IsNullOrEmpty(Get("OwnerPin", "")) && !OwnerSession.IsUnlocked(HttpContext))
        {
            TempData["Error"] = "Log in with your Owner PIN first.";
            return RedirectToPage();
        }

        return null;
    }

    private void Load()
    {
        StoreName = Get("StoreName", "Sari-Sari Store");
        LoadLists();
    }

    private void LoadLists()
    {
        DatabaseFile = db.Database.GetDbConnection().DataSource;
        HasOwnerPin = !string.IsNullOrEmpty(Get("OwnerPin", ""));
        Backups = backups.ListBackups();
    }

    private string Get(string key, string fallback)
        => db.Settings.Find(key)?.Value ?? fallback;

    private void Set(string key, string value)
    {
        var setting = db.Settings.Find(key);
        if (setting is null)
        {
            db.Settings.Add(new Setting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }
    }
}
