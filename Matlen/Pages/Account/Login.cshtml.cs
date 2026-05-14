using System.ComponentModel.DataAnnotations;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Matlen.Pages.Account;

public sealed class LoginModel(IAuthService authService, ISetupService setupService) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (await setupService.NeedsSetupAsync())
        {
            return RedirectToPage("/Setup");
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await authService.AuthenticateAsync(new LoginRequest
        {
            UserName = Input.UserName,
            Password = Input.Password
        });

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Login was not successful.");
            return Page();
        }

        await HttpContext.SignInAsync(authService.CreatePrincipal(user));
        return RedirectToPage("/Index");
    }

    public sealed class InputModel
    {
        [Required]
        public string UserName { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
