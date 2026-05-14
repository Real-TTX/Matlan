using Matlen.Services;
using Microsoft.EntityFrameworkCore;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: Matlen.AdminReset <userName> <password> [dataPath] [--verify-only]");
    return 1;
}

var userName = args[0].Trim();
var password = args[1];
var dataPath = args.Length >= 3 && !string.Equals(args[2], "--verify-only", StringComparison.OrdinalIgnoreCase)
    ? Path.GetFullPath(args[2])
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "data"));
var verifyOnly = args.Any(arg => string.Equals(arg, "--verify-only", StringComparison.OrdinalIgnoreCase));
var databasePath = Path.Combine(dataPath, "matlen.db");

if (!File.Exists(databasePath))
{
    Console.Error.WriteLine($"Database not found: {databasePath}");
    return 2;
}

var options = new DbContextOptionsBuilder<MatlenDbContext>()
    .UseSqlite($"Data Source={databasePath}")
    .Options;

await using var dbContext = new MatlenDbContext(options);
var passwordService = new PasswordService();

var normalizedUserName = userName.ToLowerInvariant();
var user = await dbContext.Users.FirstOrDefaultAsync(x => x.UserName.ToLower() == normalizedUserName);
if (user is null)
{
    Console.Error.WriteLine($"User not found: {userName}");
    return 3;
}

if (verifyOnly)
{
    var verified = passwordService.VerifyPassword(user, password);
    Console.WriteLine(verified ? "Password verification succeeded." : "Password verification failed.");
    return verified ? 0 : 4;
}

user.PasswordHash = passwordService.HashPassword(user, password);
await dbContext.SaveChangesAsync();

Console.WriteLine($"Password updated for user '{user.UserName}'.");
return 0;
