using MatLan.Data;
using MatLan.Localization;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Learning;

/// <summary>The languages a person learns: start one, switch between them, the settings of one, give one up.</summary>
public static class LearnerService
{
    public static readonly IReadOnlyList<int> Goals = [10, 20, 30, 50];
    public static readonly IReadOnlyList<string> Levels = ["A1", "A2", "B1"];

    /// <summary>The language the person is learning now; null when they have not started one.</summary>
    public static async Task<Learner?> CurrentAsync(AppDbContext db, long userId, CancellationToken ct = default)
        => await db.Learners.Where(l => l.UserId == userId).OrderByDescending(l => l.IsCurrent).ThenByDescending(l => l.UpdateDate).FirstOrDefaultAsync(ct);

    public static async Task<IReadOnlyList<Learner>> ListAsync(AppDbContext db, long userId, CancellationToken ct = default)
        => await db.Learners.AsNoTracking().Where(l => l.UserId == userId).OrderBy(l => l.Id).ToListAsync(ct);

    /// <summary>Starts a language: the built-in lists from the chosen level on are ready to give new words.</summary>
    public static async Task<Outcome<Learner>> StartAsync(AppDbContext db, long userId, string language, string native, string level, int goal, CancellationToken ct = default)
    {
        if (LearnLanguages.Find(language) is not { } l)
        {
            return Outcome<Learner>.Fail(Text.T("Languages.Choose"), "Language");
        }

        if (LearnLanguages.Find(native) is not { } n || n.Code == l.Code)
        {
            return Outcome<Learner>.Fail(Text.T("Languages.Native.Invalid"), "Native");
        }

        var learner = await db.Learners.FirstOrDefaultAsync(x => x.UserId == userId && x.Language == l.Code, ct);
        if (learner is not null)
        {
            await SelectAsync(db, userId, learner.Id, ct);
            return Outcome<Learner>.Success(learner);
        }

        learner = new Learner
        {
            UserId = userId,
            Language = l.Code,
            NativeLanguage = n.Code,
            Level = Levels.Contains(level) ? level : Levels[0],
            DailyGoal = Goals.Contains(goal) ? goal : 20,
        };
        db.Learners.Add(learner);
        await db.SaveChangesAsync(ct);
        var start = Levels.ToList().IndexOf(learner.Level);
        var decks = await BuiltInVocabulary.EnsureAsync(db, l.Code, n.Code, ct);
        var levels = await db.Decks.Where(d => decks.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Level, ct);
        var position = 0;
        foreach (var id in decks)
        {
            db.LearnerDecks.Add(new LearnerDeck { LearnerId = learner.Id, DeckId = id, Position = ++position, IsActive = Levels.ToList().IndexOf(levels[id]) >= start });
        }

        await db.SaveChangesAsync(ct);
        await SelectAsync(db, userId, learner.Id, ct);
        return Outcome<Learner>.Success(learner);
    }

    public static async Task<bool> SelectAsync(AppDbContext db, long userId, long learnerId, CancellationToken ct = default)
    {
        if (!await db.Learners.AnyAsync(l => l.Id == learnerId && l.UserId == userId, ct))
        {
            return false;
        }

        await db.Learners.Where(l => l.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(l => l.IsCurrent, l => l.Id == learnerId), ct);
        return true;
    }

    public static async Task<Outcome<Learner>> SaveAsync(AppDbContext db, long userId, long learnerId, int goal, PracticeMode mode, bool sound, CancellationToken ct = default)
    {
        var learner = await db.Learners.FirstOrDefaultAsync(l => l.Id == learnerId && l.UserId == userId, ct);
        if (learner is null)
        {
            return Outcome<Learner>.Denied();
        }

        learner.DailyGoal = Goals.Contains(goal) ? goal : learner.DailyGoal;
        learner.Mode = Enum.IsDefined(mode) ? mode : PracticeMode.Mixed;
        learner.Sound = sound;
        await db.SaveChangesAsync(ct);
        return Outcome<Learner>.Success(learner);
    }

    /// <summary>Gives a language up: its progress and conversations are gone for good; the own lists stay.</summary>
    public static async Task<bool> DeleteAsync(AppDbContext db, long userId, long learnerId, CancellationToken ct = default)
        => await db.Learners.Where(l => l.Id == learnerId && l.UserId == userId).ExecuteDeleteAsync(ct) > 0;
}
