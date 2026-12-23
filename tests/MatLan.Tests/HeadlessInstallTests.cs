using MatLan.Data;
using MatLan.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MatLan.Tests;

/// <summary>A headless install (<c>MATLAN_ADMIN_PASSWORD</c>, as Mattiverse sets it): the first administrator is seeded, nobody has to register.</summary>
public sealed class HeadlessInstallTests
{
    private const string Password = "Generated-0123456789";

    [DbFact]
    public async Task The_administrator_is_seeded_once_while_there_is_no_user()
    {
        await using var database = await TestDatabase.CreateAsync();
        var accounts = new AccountService(database.Db, new PasswordService());

        // Without the variable nothing happens, and a password the app would refuse creates nobody.
        Assert.False(await Database.SeedAdminAsync(accounts, null, NullLogger.Instance));
        Assert.False(await Database.SeedAdminAsync(accounts, "short", NullLogger.Instance));
        Assert.False(await accounts.AnyUserAsync());

        Assert.True(await Database.SeedAdminAsync(accounts, Password, NullLogger.Instance));
        var admin = await database.Db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(Database.SeededAdminEmail, admin.Email);
        Assert.Equal(UserRole.Admin, admin.Role);

        // The seeded administrator is not a person: the first one who comes through MatIdentity is still the administrator.
        Assert.True(await accounts.AnyUserAsync());
        Assert.False(await accounts.AnyPersonAsync());

        // With a user there, another value changes nothing.
        Assert.False(await Database.SeedAdminAsync(accounts, "Another-Passw0rd-42", NullLogger.Instance));
        Assert.Equal(1, await database.Db.Users.CountAsync());
    }
}
