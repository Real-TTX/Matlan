using MatLan.Data;
using MatLan.Localization;
using MatPlatform;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services;

/// <summary>The numbers of the installation (the platform tiles, the admin page System). Nothing here says who learns what: only how many.</summary>
public sealed record InstanceSnapshot(
    int Users,
    int Admins,
    int ActiveLast7Days,
    int Languages,
    int Lists,
    int WordsLearned,
    int ReviewsLast7Days,
    int AiRunsThisMonth,
    DateTime? LastActivityUtc);

/// <summary>What the housekeeping removed.</summary>
public sealed record CleanUpResult(int Sessions, int Decks, int Words, int Dialogues, int AiRuns);

/// <summary>
/// The installation as a whole: its numbers, the few settings of the system (registration, public address), the state of the database and the housekeeping.
/// The admin page System, the platform contract (<c>Platform/MatLanPlatform</c>) and the background housekeeping go through it, so none of them needs the database itself.
/// A broker such as Mattiverse may set the public address (<c>MAT_PUBLIC_URL</c>): then it wins and the stored value stays as it is (it comes back when the variable goes).
/// </summary>
public sealed class InstanceService(AppDbContext db, AccountService accounts, MatPlatformSettings platform)
{
    /// <summary>Does <c>MAT_PUBLIC_URL</c> set the public address (then it cannot be changed on the admin page or through the platform API)?</summary>
    public bool PublicUrlFixed => platform.AppPublicUrl is not null;

    /// <summary>Can the database be reached (the health check)?</summary>
    public async Task<bool> CanConnectAsync(CancellationToken ct = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>The numbers of the installation.</summary>
    public async Task<InstanceSnapshot> SnapshotAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var weekAgo = now.AddDays(-7);
        return new InstanceSnapshot(
            Users: await db.Users.CountAsync(u => u.IsActive, ct),
            Admins: await db.Users.CountAsync(u => u.IsActive && u.Role == UserRole.Admin, ct),
            ActiveLast7Days: await db.Reviews.Where(r => r.OccurredDate >= weekAgo).Select(r => r.Learner!.UserId).Distinct().CountAsync(ct),
            Languages: await db.Learners.Select(l => l.Language).Distinct().CountAsync(ct),
            Lists: await db.Decks.CountAsync(d => d.OwnerId != null, ct),
            WordsLearned: await db.Cards.CountAsync(c => c.Stability > 0, ct),
            ReviewsLast7Days: await db.Reviews.CountAsync(r => r.OccurredDate >= weekAgo, ct),
            AiRunsThisMonth: await db.AiRuns.CountAsync(r => r.StartDate >= new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc), ct),
            LastActivityUtc: await db.Reviews.MaxAsync(r => (DateTime?)r.OccurredDate, ct));
    }

    /// <summary>Has anybody registered yet?</summary>
    public Task<bool> AnyUserAsync() => accounts.AnyUserAsync();

    /// <summary>Where the data is: <c>PostgreSQL host:port/database</c> (for the admin page; never in the platform API).</summary>
    public string DatabaseName()
    {
        var cs = new Npgsql.NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        return $"PostgreSQL {cs.Host}:{cs.Port}/{cs.Database}";
    }

    /// <summary>Whether sign-up is open and the public address in force: <c>MAT_PUBLIC_URL</c>, else the stored one; null = the address of the request.</summary>
    public async Task<(bool RegistrationOpen, string? PublicUrl)> SettingsAsync()
    {
        var s = await accounts.SettingsAsync();
        return (s.RegistrationOpen, platform.AppPublicUrl ?? NormalizePublicUrl(s.PublicUrl));
    }

    /// <summary>
    /// Saves the settings of the system; a <c>null</c> leaves a value as it is, an empty address clears it. A public address that <c>MAT_PUBLIC_URL</c> sets is left
    /// as it is. Answers the message for a public address that is not an absolute http(s) address (nothing is saved then), else <c>null</c>.
    /// </summary>
    public async Task<string?> SaveSettingsAsync(bool? registrationOpen, string? publicUrl)
    {
        publicUrl = PublicUrlFixed ? null : publicUrl;
        string? url = null;
        if (publicUrl is not null)
        {
            url = NormalizePublicUrl(publicUrl);
            if (url is not null && !IsPublicUrl(url))
            {
                return Text.T("System.PublicUrl.Invalid");
            }
        }

        var s = await accounts.SettingsAsync();
        if (registrationOpen is { } open)
        {
            s.RegistrationOpen = open;
        }

        if (publicUrl is not null)
        {
            s.PublicUrl = url;
        }

        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>The address without spaces and the last slash; <c>null</c> when empty.</summary>
    public static string? NormalizePublicUrl(string? url)
    {
        var trimmed = (url ?? string.Empty).Trim().TrimEnd('/');
        return trimmed.Length == 0 ? null : trimmed;
    }

    public static bool IsPublicUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    /// <summary>
    /// The housekeeping: ended and old sessions go; a list, a word or a conversation that was deleted more than 30 days ago is removed for good, and the log of the AI keeps 180 days.
    /// </summary>
    public async Task<CleanUpResult> CleanUpAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var limit = now.AddDays(-30);
        var sessions = await db.Sessions.Where(s => s.IsRevoked || s.ExpiresDate < now.AddDays(-1)).ExecuteDeleteAsync(ct);
        var decks = await db.Decks.IgnoreQueryFilters().Where(d => d.OwnerId != null && d.UpdateState == SoftEntity.Deleted && d.UpdateDate < limit).ExecuteDeleteAsync(ct);
        var words = await db.Words.IgnoreQueryFilters().Where(w => w.Key == null && w.UpdateState == SoftEntity.Deleted && w.UpdateDate < limit).ExecuteDeleteAsync(ct);
        var dialogues = await db.Dialogues.IgnoreQueryFilters().Where(d => d.UpdateState == SoftEntity.Deleted && d.UpdateDate < limit).ExecuteDeleteAsync(ct);
        var runs = await db.AiRuns.Where(r => r.StartDate < now.AddDays(-180)).ExecuteDeleteAsync(ct);
        return new CleanUpResult(sessions, decks, words, dialogues, runs);
    }
}
