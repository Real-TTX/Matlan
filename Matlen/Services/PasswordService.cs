using Matlen.Models;
using Microsoft.AspNetCore.Identity;

namespace Matlen.Services;

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<AppUser> _hasher = new();

    public string HashPassword(AppUser user, string password) => _hasher.HashPassword(user, password);

    public bool VerifyPassword(AppUser user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
