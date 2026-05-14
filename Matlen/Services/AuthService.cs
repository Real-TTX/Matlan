using System.Security.Claims;
using Matlen.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Services;

public sealed class AuthService(MatlenDbContext dbContext, IPasswordService passwordService) : IAuthService
{
    public async Task<AppUser?> AuthenticateAsync(LoginRequest request)
    {
        var normalizedUserName = request.UserName.Trim().ToLower();
        var user = await dbContext.Users.FirstOrDefaultAsync(x => x.UserName.ToLower() == normalizedUserName);
        if (user is null)
        {
            return null;
        }

        return passwordService.VerifyPassword(user, request.Password) ? user : null;
    }

    public ClaimsPrincipal CreatePrincipal(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
