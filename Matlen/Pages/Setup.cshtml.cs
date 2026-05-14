using System.ComponentModel.DataAnnotations;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Matlen.Pages;

public sealed class SetupModel(ISetupService setupService, IAuthService authService) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool NeedsSetup { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        NeedsSetup = await setupService.NeedsSetupAsync();
        return NeedsSetup ? Page() : RedirectToPage("/Account/Login");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        NeedsSetup = await setupService.NeedsSetupAsync();
        if (!NeedsSetup)
        {
            return RedirectToPage("/Account/Login");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await setupService.CreateFirstAdminAsync(new SetupRequest
        {
            UserName = Input.UserName,
            Password = Input.Password
        });

        await HttpContext.SignInAsync(authService.CreatePrincipal(user));
        return RedirectToPage("/Index");
    }

    public sealed class InputModel
    {
        [Required]
        [StringLength(32, MinimumLength = 3)]
        public string UserName { get; set; } = string.Empty;

        [Required]
        [StringLength(64, MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
