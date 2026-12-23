using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages;

/// <summary>The trainer. The page is only its frame: the words come as a package (<c>/live/learn/package</c>) that the browser also keeps for learning offline.</summary>
public sealed class LearnModel(AppDbContext db) : LearnerPageModel(db)
{
    [BindProperty(SupportsGet = true)] public string Source { get; set; } = "today";

    [BindProperty(SupportsGet = true)] public long? Deck { get; set; }

    /// <summary>Where the person goes when they close the trainer.</summary>
    public string Home => Deck is { } id ? $"/Decks/{id}" : "/Today";

    public string Name { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        Source = Enum.TryParse<StudySource>(Source, ignoreCase: true, out var s) ? s.ToString().ToLowerInvariant() : "today";
        if (Deck is { } id)
        {
            if (await DeckService.RowAsync(Db, Learner, id, Ct) is not { } row)
            {
                return NotFound();
            }

            (Source, Name) = ("deck", row.Name);
        }
        else
        {
            Source = Source == "deck" ? "today" : Source;
            Name = Source switch { "hard" => Text.T("Today.Hard"), "favorites" => Text.T("Today.Favorites"), _ => Language.Name };
        }

        return Page();
    }
}
