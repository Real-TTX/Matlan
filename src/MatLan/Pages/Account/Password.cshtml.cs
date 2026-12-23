using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Account;

/// <summary>A new password: the current one first. Every other session of the person ends.</summary>
public sealed class PasswordModel(AppDbContext db, PasswordService passwords, SessionService sessions) : AppPageModel
{
    [BindProperty] public string Current { get; set; } = string.Empty;

    [BindProperty] public string New { get; set; } = string.Empty;

    [BindProperty] public string Repeat { get; set; } = string.Empty;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (await Profiles.ChangePasswordAsync(db, passwords, UserId, Current, New, Repeat, HttpContext.RequestAborted) is { } error)
        {
            ModelState.AddModelError(error.Field, error.Message);
            return Page();
        }

        await sessions.RevokeAllAsync(UserId, SessionService.CurrentSessionId(HttpContext));
        Flash(Text.T("Password.Changed"));
        return LocalRedirect("/Account/Password");
    }
}
