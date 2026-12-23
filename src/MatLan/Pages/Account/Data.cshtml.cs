using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Accounts;
using MatLan.Services.Auth;
using MatPlatform;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Account;

/// <summary>The data of the person (GDPR): download everything as JSON (Art. 15/20), and delete the account for good (Art. 17) after the password.</summary>
public sealed class DataModel(AppDbContext db, AccountDataService data, PasswordService passwords, SessionService sessions, MatPlatformSettings platform) : AppPageModel
{
    [BindProperty] public string Password { get; set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public async Task OnGetAsync() => Email = (await Profiles.GetAsync(db, UserId, HttpContext.RequestAborted))?.Email ?? string.Empty;

    /// <summary>The export: a file to keep or to take to another app.</summary>
    public async Task<IActionResult> OnGetExportAsync()
    {
        var json = await data.ExportAsync(UserId, HttpContext.RequestAborted);
        return File(json, "application/json", $"matlan-{Dates.Iso(Today)}.json");
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (await Profiles.CheckPasswordAsync(db, passwords, UserId, Password, HttpContext.RequestAborted) is not { } check)
        {
            return NotFound();
        }

        Email = check.Email;
        if (!check.Correct)
        {
            ModelState.AddModelError(nameof(Password), Text.T("Data.Delete.WrongPassword"));
            return Page();
        }

        if (await data.IsLastAdminAsync(UserId))
        {
            ModelState.AddModelError(string.Empty, Text.T("Data.Delete.LastAdmin"));
            return Page();
        }

        var id = UserId;
        await sessions.SignOutAsync(HttpContext);
        await data.EraseAsync(id);
        TempData["Flash"] = Text.T("Data.Delete.Done");
        // the next page clears what this device kept of the account (pwa.js: the pages and documents of the service worker, the offline copies of the editor)
        TempData["ClearDevice"] = "1";
        // with MatIdentity the sign-in page would sign in again at once (as after signing out)
        return LocalRedirect(platform.IdentityEnabled ? "/Account/Login?signedOut=1" : "/Account/Login");
    }
}
