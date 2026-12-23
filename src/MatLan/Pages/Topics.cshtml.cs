using MatLan.Data;
using MatLan.Services.Learning;

namespace MatLan.Pages;

/// <summary>The built-in topics, by level.</summary>
public sealed class TopicsModel(AppDbContext db) : LearnerPageModel(db)
{
    public IReadOnlyList<IGrouping<string, DeckRow>> Levels { get; private set; } = [];

    public async Task OnGetAsync() => Levels = [.. (await DeckService.TopicsAsync(Db, Learner, Ct)).GroupBy(d => d.Level)];
}
