using System.Text.Json;
using System.Text.Json.Serialization;
using MatLan.Data;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Auth;

/// <summary>
/// The data of a person under the GDPR: the export of everything that is about them (Art. 15 and 20, a JSON file), and the erasure of the account (Art. 17).
/// <para>
/// The export holds the account and its settings, the languages the person learns with the progress of every word and every answer, the own lists with their words, the
/// conversations with the AI, the runs of the AI (their numbers) and the sessions (and whether the account is linked with a person of MatIdentity). No secret: no password
/// hash, no token of a session or of a link, no ID token.
/// </para>
/// <para>
/// The erasure deletes for good (the account is not just hidden): the own lists, the progress, the conversations and the sessions; the log of the AI keeps its runs without
/// the person (the token budgets of the installation still count them).
/// </para>
/// </summary>
public sealed class AccountDataService(AppDbContext db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 1024,
    };

    /// <summary>The export as JSON (UTF-8).</summary>
    public async Task<byte[]> ExportAsync(long userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var learners = await db.Learners.AsNoTracking().Where(l => l.UserId == userId).OrderBy(l => l.Id).ToListAsync(ct);
        var learnerIds = learners.Select(l => l.Id).ToList();
        var cards = await db.Cards.AsNoTracking().IgnoreQueryFilters().Where(c => learnerIds.Contains(c.LearnerId)).OrderBy(c => c.Id)
            .Select(c => new { c.LearnerId, c.Word!.Term, c.Word.Meaning, c.Stability, c.Difficulty, c.DueDate, c.LastReviewDate, c.Reviews, c.Lapses, c.IsFavorite, c.IsKnown }).ToListAsync(ct);
        var reviews = await db.Reviews.AsNoTracking().IgnoreQueryFilters().Where(r => learnerIds.Contains(r.LearnerId)).OrderBy(r => r.Id)
            .Select(r => new { r.LearnerId, r.Word!.Term, r.OccurredDate, r.Rating, r.IsNew, r.Milliseconds }).ToListAsync(ct);
        var dialogues = await db.Dialogues.AsNoTracking().IgnoreQueryFilters().Where(d => learnerIds.Contains(d.LearnerId)).OrderBy(d => d.Id).ToListAsync(ct);
        var decks = await db.Decks.AsNoTracking().IgnoreQueryFilters().Include(d => d.Words).Where(d => d.OwnerId == userId).OrderBy(d => d.Id).ToListAsync(ct);
        var runs = await db.AiRuns.AsNoTracking().Where(r => r.UserId == userId).OrderBy(r => r.Id)
            .Select(r => new { r.Action, r.Status, r.ProfileName, r.Model, r.PromptTokens, r.CompletionTokens, r.StartDate }).ToListAsync(ct);

        var export = new
        {
            Format = "MatLan export 1",
            ExportedAt = DateTime.UtcNow,
            Account = new
            {
                user.Email,
                user.DisplayName,
                user.Role,
                user.TimeZone,
                user.Language,
                user.Theme,
                user.Scheme,
                user.CreateDate,
                user.LastLoginDate,
                LinkedWithMatIdentity = user.ExternalSubject != null,
            },
            Languages = learners.Select(l => new
            {
                l.Language,
                l.NativeLanguage,
                l.Level,
                l.DailyGoal,
                l.Mode,
                l.Sound,
                l.CreateDate,
                Words = cards.Where(c => c.LearnerId == l.Id).Select(c => new { c.Term, c.Meaning, c.Stability, c.Difficulty, c.DueDate, c.LastReviewDate, c.Reviews, c.Lapses, c.IsFavorite, c.IsKnown }).ToList(),
                Answers = reviews.Where(r => r.LearnerId == l.Id).Select(r => new { r.Term, r.OccurredDate, r.Rating, r.IsNew, r.Milliseconds }).ToList(),
                Conversations = dialogues.Where(d => d.LearnerId == l.Id).Select(d => new { d.Title, d.CreateDate, Messages = JsonDocument.Parse(d.Messages).RootElement, Deleted = d.UpdateState == SoftEntity.Deleted ? true : (bool?)null }).ToList(),
            }).ToList(),
            Lists = decks.Select(d => new
            {
                d.Name,
                d.Description,
                d.Language,
                d.NativeLanguage,
                LinkOn = d.ShareOn,
                d.CreateDate,
                d.UpdateDate,
                Deleted = d.UpdateState == SoftEntity.Deleted ? true : (bool?)null,
                Words = d.Words.OrderBy(w => w.Position).Select(w => new { w.Term, w.Meaning, w.Example, w.ExampleMeaning, w.Note }).ToList(),
            }).ToList(),
            AiRuns = runs,
            Sessions = await db.Sessions.AsNoTracking().Where(s => s.UserId == userId)
                .Select(s => new { s.CreateDate, s.LastSeenDate, s.ExpiresDate, s.IsRevoked, s.UserAgent, s.IpAddress }).ToListAsync(ct),
        };

        return JsonSerializer.SerializeToUtf8Bytes(export, Json);
    }

    /// <summary>Erases the account for good (see the class). The caller checks the password and that it is not the last administrator.</summary>
    public async Task EraseAsync(long userId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // the account: the database deletes its sessions, languages (progress, conversations) and lists with it; its AI runs keep
        // only their numbers (tokens, status, times), without name, request, steps or answer
        await db.AiRunSteps.Where(s => s.AiRun!.UserId == userId).ExecuteDeleteAsync(ct);
        await db.AiRuns.Where(r => r.UserId == userId).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.UserId, (long?)null)
            .SetProperty(r => r.Prompt, (string?)null)
            .SetProperty(r => r.ResultJson, "{}")
            .SetProperty(r => r.Error, (string?)null), ct);
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Is the person the last active administrator (who must not go, or nobody can run the installation)?</summary>
    public async Task<bool> IsLastAdminAsync(long userId)
        => await db.Users.AnyAsync(u => u.Id == userId && u.Role == UserRole.Admin && u.IsActive)
           && !await db.Users.AnyAsync(u => u.Id != userId && u.Role == UserRole.Admin && u.IsActive);
}
