using MatLan.Data;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Learning;

/// <summary>Where the words of a session come from.</summary>
public enum StudySource
{
    /// <summary>What is due today and the new words of the day.</summary>
    Today,

    /// <summary>More new words after the goal of the day.</summary>
    More,

    /// <summary>One list.</summary>
    Deck,

    /// <summary>The words with a star.</summary>
    Favorites,

    /// <summary>The words forgotten most often.</summary>
    Hard,
}

/// <summary>One word of a session as the browser gets it.</summary>
public sealed record StudyWord(long Id, string Term, string Meaning, string Pos, string Example, string ExampleMeaning, string Note, int Strength, bool Favorite, long Deck);

/// <summary>A word that may be a wrong answer.</summary>
public sealed record PoolWord(long Id, string Term, string Meaning, string Pos, long Deck);

public sealed record StudyPackage(IReadOnlyList<StudyWord> Words, IReadOnlyList<PoolWord> Pool);

/// <summary>What the browser reports about one word: a token of its own, how many mistakes, whether it was only almost right, or the grade the person gave a flash card.</summary>
public sealed record StudyResult(Guid Token, long WordId, int Mistakes, bool Almost, int? Self, int Milliseconds, DateTime At);

/// <summary>The day of a learner: what is done, the goal of this day (the own goal, or all there is when that is less), what waits, the streak and the last seven days.</summary>
public sealed record StudyDay(int Done, int Goal, int Due, int NewToday, int NewLeft, int Streak, IReadOnlyList<(DateOnly Day, int Count)> Week, int Fresh, int Growing, int Strong, int Hard, int Favorites)
{
    public int Open => Math.Max(0, Goal - Done);

    public bool Reached => Done >= Goal;

    public int Learned => Fresh + Growing + Strong;

    /// <summary>Is there anything the button Learn would ask?</summary>
    public bool HasWords => Due > 0 || NewLeft > 0;
}

/// <summary>
/// Learning itself: which words a session asks, what an answer changes, and the state of the day. The rules of the day:
/// the goal counts words (new ones and repetitions); at most two fifths of it are new words, and only a few while more repetitions wait than the goal has.
/// </summary>
public static class StudyService
{
    public const int PackageSize = 60;
    private const int PoolPerDeck = 40;

    /// <summary>How many new words belong to a day: fewer when there is much to repeat (<paramref name="repeats"/>: what waits and what was repeated today).</summary>
    public static int NewPerDay(int goal, int repeats) => repeats >= goal ? Math.Max(2, goal / 10) : Math.Max(3, goal * 2 / 5);

    // ---- the day ------------------------------------------------------------------------------------------------------------

    public static async Task<StudyDay> DayAsync(AppDbContext db, Learner learner, DateOnly today, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var from = today.AddDays(-6);
        var week = await db.Reviews.Where(r => r.LearnerId == learner.Id && r.Day >= from).GroupBy(r => r.Day)
            .Select(g => new { g.Key, Words = g.Select(r => r.WordId).Distinct().Count(), New = g.Count(r => r.IsNew) }).ToListAsync(ct);
        var cards = await db.Cards.Where(c => c.LearnerId == learner.Id && !c.IsKnown && c.Word!.UpdateState != SoftEntity.Deleted && c.Word.Deck!.UpdateState != SoftEntity.Deleted)
            .GroupBy(c => c.LearnerId)
            .Select(g => new
            {
                Due = g.Count(c => c.DueDate != null && c.DueDate <= now),
                Fresh = g.Count(c => c.Stability > 0 && c.Stability < Strengths.GrowingDays),
                Growing = g.Count(c => c.Stability >= Strengths.GrowingDays && c.Stability < Strengths.StrongDays),
                Strong = g.Count(c => c.Stability >= Strengths.StrongDays),
                Hard = g.Count(c => c.Lapses > 0),
                Favorites = g.Count(c => c.IsFavorite),
            }).SingleOrDefaultAsync(ct);
        var done = week.FirstOrDefault(d => d.Key == today);
        var due = cards?.Due ?? 0;
        var newToday = done?.New ?? 0;
        var words = done?.Words ?? 0;
        var newLeft = Math.Max(0, NewPerDay(learner.DailyGoal, due + words - newToday) - newToday);
        if (newLeft > 0)
        {
            newLeft = await NewWords(db, learner).Take(newLeft).CountAsync(ct);
        }

        // on the first days there is less to do than the goal: then all of it is the goal of the day
        var goal = Math.Clamp(words + due + newLeft, 1, learner.DailyGoal);
        return new StudyDay(words, goal, due, newToday, newLeft, await StreakAsync(db, learner.UserId, today, ct),
            [.. Enumerable.Range(0, 7).Select(i => from.AddDays(i)).Select(d => (d, week.FirstOrDefault(w => w.Key == d)?.Words ?? 0))],
            cards?.Fresh ?? 0, cards?.Growing ?? 0, cards?.Strong ?? 0, cards?.Hard ?? 0, cards?.Favorites ?? 0);
    }

    /// <summary>How many words wait right now.</summary>
    public static Task<int> DueAsync(AppDbContext db, Learner learner, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return db.Cards.CountAsync(c => c.LearnerId == learner.Id && !c.IsKnown && c.DueDate != null && c.DueDate <= now && c.Word!.UpdateState != SoftEntity.Deleted && c.Word.Deck!.UpdateState != SoftEntity.Deleted, ct);
    }

    /// <summary>The days in a row on which the person learned (any language); today counts when something was done, otherwise the row up to yesterday stands.</summary>
    public static async Task<int> StreakAsync(AppDbContext db, long userId, DateOnly today, CancellationToken ct = default)
    {
        var days = await db.Reviews.Where(r => r.Learner!.UserId == userId && r.Day <= today).Select(r => r.Day).Distinct().OrderByDescending(d => d).Take(1000).ToListAsync(ct);
        return Streak(days, today);
    }

    /// <summary>The length of the row of days (newest first) that ends today or yesterday.</summary>
    public static int Streak(IReadOnlyList<DateOnly> days, DateOnly today)
    {
        if (days.Count == 0 || days[0] < today.AddDays(-1))
        {
            return 0;
        }

        var length = 1;
        while (length < days.Count && days[length] == days[length - 1].AddDays(-1))
        {
            length++;
        }

        return length;
    }

    // ---- the words of a session -----------------------------------------------------------------------------------------------

    /// <summary>The words that wait, as one package: the browser cuts sessions out of it and keeps it for learning offline.</summary>
    public static async Task<StudyPackage?> PackageAsync(AppDbContext db, Learner learner, StudySource source, long? deckId, DateOnly today, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var cards = db.Cards.AsNoTracking().Where(c => c.LearnerId == learner.Id && !c.IsKnown && c.Word!.UpdateState != SoftEntity.Deleted && c.Word.Deck!.UpdateState != SoftEntity.Deleted);
        List<Word> words = [];
        async Task Add(IQueryable<Word> query, int limit)
        {
            var have = words.Select(w => w.Id).ToHashSet();
            words.AddRange((await query.Take(limit).ToListAsync(ct)).Where(w => !have.Contains(w.Id)));
        }

        switch (source)
        {
            case StudySource.Today or StudySource.More:
                var due = cards.Where(c => c.DueDate != null && c.DueDate <= now).OrderBy(c => c.Stability).ThenBy(c => c.DueDate);
                var dueCount = await due.CountAsync(ct);
                await Add(due.Select(c => c.Word!), PackageSize - 10);
                var newToday = await db.Reviews.CountAsync(r => r.LearnerId == learner.Id && r.Day == today && r.IsNew, ct);
                var wordsToday = await db.Reviews.Where(r => r.LearnerId == learner.Id && r.Day == today).Select(r => r.WordId).Distinct().CountAsync(ct);
                var left = source == StudySource.More ? 6 : NewPerDay(learner.DailyGoal, dueCount + wordsToday - newToday) - newToday;
                await Add(NewWords(db, learner), Math.Clamp(left, 0, 20));
                break;

            case StudySource.Deck:
                if (deckId is not { } id || !await DeckService.Readable(db, learner).AnyAsync(d => d.Id == id, ct))
                {
                    return null;
                }

                await Add(cards.Where(c => c.Word!.DeckId == id && c.DueDate != null && c.DueDate <= now).OrderBy(c => c.Stability).Select(c => c.Word!), PackageSize);
                await Add(db.Words.AsNoTracking().Where(w => w.DeckId == id && !db.Cards.Any(c => c.LearnerId == learner.Id && c.WordId == w.Id && (c.Stability > 0 || c.IsKnown))).OrderBy(w => w.Position), 12);
                if (words.Count == 0)
                {
                    // everything is learned and nothing is due: practise the weakest ones
                    await Add(cards.Where(c => c.Word!.DeckId == id && c.Stability > 0).OrderBy(c => c.Stability).Select(c => c.Word!), 12);
                }

                break;

            case StudySource.Favorites:
                await Add(cards.Where(c => c.IsFavorite).OrderBy(c => c.Stability).Select(c => c.Word!), 24);
                break;

            case StudySource.Hard:
                await Add(cards.Where(c => c.Lapses > 0).OrderByDescending(c => c.Lapses).ThenBy(c => c.Stability).Select(c => c.Word!), 24);
                break;
        }

        var ids = words.Select(w => w.Id).ToList();
        var known = await db.Cards.AsNoTracking().Where(c => c.LearnerId == learner.Id && ids.Contains(c.WordId)).ToDictionaryAsync(c => c.WordId, ct);
        var deckIds = words.Select(w => w.DeckId).Distinct().ToList();
        var pool = new List<PoolWord>();
        foreach (var d in deckIds)
        {
            pool.AddRange(await db.Words.AsNoTracking().Where(w => w.DeckId == d).OrderBy(w => w.Position).Take(PoolPerDeck)
                .Select(w => new PoolWord(w.Id, w.Term, w.Meaning, w.PartOfSpeech, w.DeckId)).ToListAsync(ct));
        }

        return new StudyPackage(
            [.. words.Select(w =>
            {
                var card = known.GetValueOrDefault(w.Id);
                return new StudyWord(w.Id, w.Term, w.Meaning, w.PartOfSpeech, w.Example, w.ExampleMeaning, w.Note, (int)Strengths.Of(card?.Stability ?? 0), card?.IsFavorite ?? false, w.DeckId);
            })],
            pool);
    }

    /// <summary>The words never learned, from the lists the learner takes new words from, in their order.</summary>
    private static IQueryable<Word> NewWords(AppDbContext db, Learner learner)
        => from entry in db.LearnerDecks.AsNoTracking()
           where entry.LearnerId == learner.Id && entry.IsActive && entry.Deck!.UpdateState != SoftEntity.Deleted
           join word in db.Words.AsNoTracking() on entry.DeckId equals word.DeckId
           where !db.Cards.Any(c => c.LearnerId == learner.Id && c.WordId == word.Id && (c.Stability > 0 || c.IsKnown))
           orderby entry.Position, word.Position, word.Id
           select word;

    // ---- the answers ----------------------------------------------------------------------------------------------------------

    /// <summary>The grade of a word: a repetition that went wrong was forgotten; a new word may miss once.</summary>
    public static Grade GradeOf(StudyResult result, bool isNew) => result switch
    {
        { Self: >= 1 and <= 4 } => (Grade)result.Self.Value,
        { Mistakes: 0, Almost: false } => Grade.Good,
        { Mistakes: 0 } => Grade.Hard,
        { Mistakes: 1 } when isNew => Grade.Hard,
        _ => Grade.Again,
    };

    /// <summary>
    /// Stores what was learned (also hours later, after being offline): every token once, every word only from a list the person may read. Answers how many were new to the server.
    /// </summary>
    public static async Task<int> RecordAsync(AppDbContext db, Learner learner, IReadOnlyList<StudyResult> results, string zone, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var tokens = results.Select(r => r.Token).ToList();
        var seen = (await db.Reviews.Where(r => r.LearnerId == learner.Id && tokens.Contains(r.ClientToken)).Select(r => r.ClientToken).ToListAsync(ct)).ToHashSet();
        var fresh = results.Where(r => seen.Add(r.Token)).OrderBy(r => r.At).ToList();
        var ids = fresh.Select(r => r.WordId).Distinct().ToList();
        var allowed = (await db.Words.Where(w => ids.Contains(w.Id) && DeckService.Readable(db, learner).Any(d => d.Id == w.DeckId)).Select(w => w.Id).ToListAsync(ct)).ToHashSet();
        var cards = await db.Cards.Where(c => c.LearnerId == learner.Id && ids.Contains(c.WordId)).ToDictionaryAsync(c => c.WordId, ct);
        var stored = 0;
        foreach (var result in fresh.Where(r => allowed.Contains(r.WordId)))
        {
            // a clock that runs ahead, or an answer older than a month, counts as now
            var at = result.At.Kind == DateTimeKind.Utc ? result.At : result.At.ToUniversalTime();
            at = at > now || at < now.AddDays(-30) ? now : at;
            var day = DateOnly.FromDateTime(Dates.Local(at, zone));
            if (!cards.TryGetValue(result.WordId, out var card))
            {
                card = new Card { LearnerId = learner.Id, WordId = result.WordId };
                db.Cards.Add(card);
                cards[result.WordId] = card;
            }

            var isNew = card.Stability <= 0;
            var grade = GradeOf(result, isNew);
            var days = card.LastReviewDate is { } last ? day.DayNumber - DateOnly.FromDateTime(Dates.Local(last, zone)).DayNumber : 0;
            var memory = isNew ? Scheduler.First(grade) : Scheduler.Next(new Memory(card.Stability, card.Difficulty), grade, days);
            card.Stability = memory.Stability;
            card.Difficulty = memory.Difficulty;
            card.LastReviewDate = at;
            card.DueDate = Dates.ToUtc(day.AddDays((int)Scheduler.Interval(memory)), TimeOnly.MinValue, zone);
            card.Reviews++;
            card.Lapses += !isNew && grade == Grade.Again ? 1 : 0;
            db.Reviews.Add(new Review
            {
                LearnerId = learner.Id,
                WordId = result.WordId,
                ClientToken = result.Token,
                OccurredDate = at,
                Day = day,
                Rating = (int)grade,
                IsNew = isNew,
                Milliseconds = Math.Clamp(result.Milliseconds, 0, 600_000),
            });
            stored++;
        }

        await db.SaveChangesAsync(ct);
        return stored;
    }

    /// <summary>The star of a word, or "I know this" (it is never asked then). Null: not a word of the person.</summary>
    public static async Task<Card?> MarkAsync(AppDbContext db, Learner learner, long wordId, bool? favorite, bool? known, CancellationToken ct = default)
    {
        if (!await db.Words.AnyAsync(w => w.Id == wordId && DeckService.Readable(db, learner).Any(d => d.Id == w.DeckId), ct))
        {
            return null;
        }

        var card = await db.Cards.FirstOrDefaultAsync(c => c.LearnerId == learner.Id && c.WordId == wordId, ct);
        if (card is null)
        {
            card = new Card { LearnerId = learner.Id, WordId = wordId };
            db.Cards.Add(card);
        }

        card.IsFavorite = favorite ?? card.IsFavorite;
        card.IsKnown = known ?? card.IsKnown;
        await db.SaveChangesAsync(ct);
        return card;
    }
}
