using Matlen.Models;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Services;

public sealed class SetupService(MatlenDbContext dbContext, IPasswordService passwordService, DataSnapshotService snapshotService) : ISetupService
{
    public async Task<bool> NeedsSetupAsync()
    {
        return !await dbContext.Users.AnyAsync();
    }

    public async Task<AppUser> CreateFirstAdminAsync(SetupRequest request)
    {
        if (await dbContext.Users.AnyAsync())
        {
            throw new InvalidOperationException("Setup has already been completed.");
        }

        var user = new AppUser
        {
            UserName = request.UserName.Trim(),
            Role = AppRoles.Admin,
            NativeLanguage = "Deutsch",
            LearningLanguage = "Englisch"
        };

        user.PasswordHash = passwordService.HashPassword(user, request.Password);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        await snapshotService.SyncUserSettingsAsync(user.Id);
        await snapshotService.SyncGlobalConfigAsync();
        return user;
    }
}
