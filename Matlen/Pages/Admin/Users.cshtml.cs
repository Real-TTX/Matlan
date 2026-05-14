using System.ComponentModel.DataAnnotations;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Pages.Admin;

[Authorize(Policy = "AdminOnly")]
public sealed class UsersModel(MatlenDbContext dbContext, IPasswordService passwordService, DataSnapshotService snapshotService) : PageModel
{
    public List<AppUser> Users { get; private set; } = [];

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task OnGetAsync()
    {
        Users = await dbContext.Users.OrderBy(x => x.UserName).ToListAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await OnGetAsync();
            return Page();
        }

        var normalizedUserName = Input.UserName.Trim().ToLower();
        if (await dbContext.Users.AnyAsync(x => x.UserName.ToLower() == normalizedUserName))
        {
            ModelState.AddModelError(string.Empty, "That username already exists.");
            await OnGetAsync();
            return Page();
        }

        var user = new AppUser
        {
            UserName = Input.UserName.Trim(),
            Role = Input.Role,
            NativeLanguage = Input.NativeLanguage.Trim(),
            LearningLanguage = Input.LearningLanguage.Trim()
        };

        user.PasswordHash = passwordService.HashPassword(user, Input.Password);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        await snapshotService.SyncUserSettingsAsync(user.Id);
        await snapshotService.SyncGlobalConfigAsync();
        return RedirectToPage();
    }

    public sealed class InputModel
    {
        [Required]
        public string UserName { get; set; } = string.Empty;

        [Required]
        [StringLength(64, MinimumLength = 6)]
        public string Password { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = AppRoles.User;

        [Required]
        public string NativeLanguage { get; set; } = "German";

        [Required]
        public string LearningLanguage { get; set; } = "English";
    }
}
