using MatLan.Data;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Learning;

/// <summary>The progress of a learner over time.</summary>
public sealed record Progress(
    IReadOnlyDictionary<DateOnly, int> Days,
    int Words,
    int Fresh,
    int Growing,
    int Strong,
    int Reviews30,
    int Right30,
    int Minutes30,
    int BestStreak,
    int DaysLearned,
    IReadOnlyList<(DateOnly Day, int Count)> Forecast);

/// <summary>The numbers of the page Progress.</summary>
public static class StatsService
{
    public static async Task<Progress> LoadAsync(AppDbContext db, Learner learner, DateOnly today, string zone, CancellationToken ct = default)
    {
        var from = today.AddDays(-370);
        var days = await db.Reviews.Where(r => r.LearnerId == learner.Id && r.Day >= from).GroupBy(r => r.Day).Select(g => new { g.Key, Count = g.Select(r => r.WordId).Distinct().Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var month = today.AddDays(-29);
        var recent = await db.Reviews.Where(r => r.LearnerId == learner.Id && r.Day >= month).GroupBy(r => 1)
            .Select(g => new { Count = g.Count(r => !r.IsNew), Right = g.Count(r => !r.IsNew && r.Rating > 1), Time = g.Sum(r => (long)r.Milliseconds) }).SingleOrDefaultAsync(ct);
        var cards = await db.Cards.Where(c => c.LearnerId == learner.Id && c.Stability > 0 && !c.IsKnown && c.Word!.UpdateState != SoftEntity.Deleted && c.Word.Deck!.UpdateState != SoftEntity.Deleted)
            .Select(c => new { c.Stability, c.DueDate }).ToListAsync(ct);
        var due = cards.Where(c => c.DueDate is not null).Select(c => DateOnly.FromDateTime(Dates.Local(c.DueDate!.Value, zone))).Select(d => d < today ? today : d).GroupBy(d => d).ToDictionary(g => g.Key, g => g.Count());
        return new Progress(
            days,
            cards.Count,
            cards.Count(c => Strengths.Of(c.Stability) == Strength.Fresh),
            cards.Count(c => Strengths.Of(c.Stability) == Strength.Growing),
            cards.Count(c => Strengths.Of(c.Stability) == Strength.Strong),
            recent?.Count ?? 0,
            recent?.Right ?? 0,
            (int)((recent?.Time ?? 0) / 60_000),
            Best([.. days.Keys.Order()]),
            days.Count,
            [.. Enumerable.Range(0, 7).Select(i => today.AddDays(i)).Select(d => (d, due.GetValueOrDefault(d)))]);
    }

    /// <summary>The longest row of days (oldest first).</summary>
    public static int Best(IReadOnlyList<DateOnly> days)
    {
        var best = 0;
        var row = 0;
        for (var i = 0; i < days.Count; i++)
        {
            row = i > 0 && days[i] == days[i - 1].AddDays(1) ? row + 1 : 1;
            best = Math.Max(best, row);
        }

        return best;
    }
}
