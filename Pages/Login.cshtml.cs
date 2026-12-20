using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages;

public class LoginModel(AppDbContext db) : PageModel
{
    [BindProperty] public string? LoginPin { get; set; }
    [BindProperty] public string? NewPin { get; set; }
    [BindProperty] public string? ConfirmPin { get; set; }
    [BindProperty] public string? ReturnUrl { get; set; }

    public string StoreName { get; private set; } = "Sari-Sari Store";
    public bool NeedsSetup { get; private set; }

    public IActionResult OnGet(string? returnUrl)
    {
        ReturnUrl = SafeLocal(returnUrl);
        Load();

        var stored = Get("OwnerPin", "");
        if (!string.IsNullOrEmpty(stored) && OwnerSession.IsUnlocked(HttpContext))
        {
            return Redirect(ReturnUrl ?? "/");
        }

        return Page();
    }

    public IActionResult OnPost([FromForm(Name = "ReturnUrl")] string? postedReturnUrl)
    {
        Load();
        ReturnUrl = SafeLocal(postedReturnUrl) ?? SafeLocal(ReturnUrl);
        var stored = Get("OwnerPin", "");

        if (string.IsNullOrEmpty(stored))
        {
            // First run: create the Owner PIN right here.
            if (!OwnerPin.IsValidFormat(NewPin))
            {
                ModelState.AddModelError(string.Empty, "Use 4 to 8 digits for the PIN.");
                return Page();
            }

            if (NewPin != ConfirmPin)
            {
                ModelState.AddModelError(string.Empty, "The two PIN entries do not match.");
                return Page();
            }

            Set("OwnerPin", OwnerPin.Hash(NewPin!));
            db.SaveChanges();
        }
        else
        {
            if (!OwnerPin.IsValidFormat(LoginPin) || !OwnerPin.Verify(stored, LoginPin))
            {
                OwnerSession.Lock(HttpContext);
                ModelState.AddModelError(string.Empty, "That PIN is wrong. Try again.");
                return Page();
            }
        }

        OwnerSession.Unlock(HttpContext);
        return Redirect(ReturnUrl ?? "/");
    }

    public IActionResult OnPostSignOutAsync()
    {
        OwnerSession.Lock(HttpContext);
        return RedirectToPage();
    }

    private void Load()
    {
        StoreName = Get("StoreName", "Sari-Sari Store");
        NeedsSetup = string.IsNullOrEmpty(Get("OwnerPin", ""));
    }

    /// <summary>Only allow redirects back into this app, never to another site.</summary>
    private string? SafeLocal(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Url.IsLocalUrl(url))
        {
            return null;
        }

        if (url.StartsWith("/Login", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("~/Login", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return url;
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
