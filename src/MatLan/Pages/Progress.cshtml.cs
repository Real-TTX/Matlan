using MatLan.Data;
using MatLan.Services.Learning;

namespace MatLan.Pages;

/// <summary>What the learner has done: the year, the words and how well they sit, what comes in the next days.</summary>
public sealed class ProgressModel(AppDbContext db) : LearnerPageModel(db)
{
    public Progress Data { get; private set; } = null!;

    public int Streak { get; private set; }

    /// <summary>The first day of the year's picture: a Monday, 52 weeks ago.</summary>
    public DateOnly From { get; private set; }

    public int Right => Data.Reviews30 == 0 ? 0 : (int)Math.Round(100.0 * Data.Right30 / Data.Reviews30);

    /// <summary>0 = nothing, 4 = the goal twice over.</summary>
    public int Heat(int count) => count == 0 ? 0 : count < Learner.DailyGoal / 2 ? 1 : count < Learner.DailyGoal ? 2 : count < Learner.DailyGoal * 2 ? 3 : 4;

    public async Task OnGetAsync()
    {
        Data = await StatsService.LoadAsync(Db, Learner, Today, Zone, Ct);
        Streak = await StudyService.StreakAsync(Db, UserId, Today, Ct);
        From = Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7) - 52 * 7);
    }
}
