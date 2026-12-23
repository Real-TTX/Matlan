using MatLan.Data;
using MatLan.Services;

namespace MatLan.Pages.Words;

/// <summary>Every word the learner can read: of the built-in topics and of the own lists.</summary>
public sealed class IndexModel(AppDbContext db) : LearnerPageModel(db)
{
    public WordView Words { get; private set; } = null!;

    public async Task OnGetAsync() => Words = await WordView.LoadAsync(Db, Learner, Request, "/Words", null, Ct);
}
