using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Ai;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Words;

/// <summary>Everything about one word: how it sounds, a sentence, how well it sits, when it comes back.</summary>
public sealed class WordModel(AppDbContext db) : LearnerPageModel(db)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }

    public Word Word { get; private set; } = null!;

    public Deck Deck { get; private set; } = null!;

    public Card? Card { get; private set; }

    public bool Ai { get; private set; }

    public Strength Strength => Strengths.Of(Card?.Stability ?? 0);

    /// <summary>When it is asked again, in words.</summary>
    public string NextTime => Card switch
    {
        { IsKnown: true } => Text.T("Words.Next.Known"),
        { DueDate: { } due } => due <= DateTime.UtcNow ? Text.T("Common.Date.Today") : Dates.Relative(DateOnly.FromDateTime(Dates.Local(due, Zone)), Today),
        _ => Text.T("Words.Next.New"),
    };

    public async Task<IActionResult> OnGetAsync()
    {
        if (await DeckService.DetailAsync(Db, Learner, Id, Ct) is not { } found)
        {
            return NotFound();
        }

        (Word, Deck, Card) = found;
        Ai = await AiService.IsAvailableAsync(Db, HttpContext.RequestServices, Ct);
        return Page();
    }
}
