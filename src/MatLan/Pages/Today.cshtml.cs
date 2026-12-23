using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Ai;
using MatLan.Services.Learning;

namespace MatLan.Pages;

/// <summary>The start of every day: one button, how much is done, the streak, what comes next.</summary>
public sealed class TodayModel(AppDbContext db) : LearnerPageModel(db)
{
    public StudyDay Day { get; private set; } = null!;

    public IReadOnlyList<DeckRow> Next { get; private set; } = [];

    public bool Ai { get; private set; }

    /// <summary>The share of the goal in percent, at most 100.</summary>
    public int Percent => Math.Min(100, Day.Goal == 0 ? 100 : Day.Done * 100 / Day.Goal);

    public string Headline => Day switch
    {
        { Reached: true } => Text.T("Today.Reached"),
        { HasWords: false } => Text.T("Today.Empty"),
        { Done: 0 } => Text.T("Today.Start"),
        _ => Text.T("Today.Left", Day.Open),
    };

    /// <summary>"12 to repeat, 8 new", or what to do when nothing waits.</summary>
    public string Detail => Day switch
    {
        { Due: > 0, NewLeft: > 0 } => Text.T("Today.DueAndNew", Day.Due, Day.NewLeft),
        { Due: > 0 } => Text.T("Today.Due", Day.Due),
        { NewLeft: > 0 } => Text.T("Today.New", Day.NewLeft),
        _ => Text.T(Next.Count > 0 ? "Today.Done.Hint" : "Today.Empty.Hint"),
    };

    public async Task OnGetAsync()
    {
        Day = await StudyService.DayAsync(Db, Learner, Today, Ct);
        Next = await DeckService.NextAsync(Db, Learner, 3, Ct);
        Ai = await AiService.IsAvailableAsync(Db, HttpContext.RequestServices, Ct);
    }
}
