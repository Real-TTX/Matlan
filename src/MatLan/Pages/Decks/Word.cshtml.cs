using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Ai;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Decks;

/// <summary>One word of an own list. With an AI, one side is enough: it fills in the rest.</summary>
public sealed class WordModel(AppDbContext db) : LearnerPageModel(db)
{
    [BindProperty(SupportsGet = true)] public long Deck { get; set; }

    [BindProperty(SupportsGet = true)] public long? Id { get; set; }

    [BindProperty] public string Term { get; set; } = string.Empty;

    [BindProperty] public string Meaning { get; set; } = string.Empty;

    [BindProperty] public string Example { get; set; } = string.Empty;

    [BindProperty] public string ExampleMeaning { get; set; } = string.Empty;

    [BindProperty] public string Note { get; set; } = string.Empty;

    [BindProperty] public string Pos { get; set; } = string.Empty;

    public string DeckName { get; private set; } = string.Empty;

    public bool Ai { get; private set; }

    public bool IsNew => Id is null;

    private async Task<bool> LoadAsync()
    {
        if (await DeckService.OwnedAsync(Db, UserId, Deck, Ct) is not { } deck)
        {
            return false;
        }

        DeckName = deck.Name;
        Ai = await AiService.IsAvailableAsync(Db, HttpContext.RequestServices, Ct);
        return true;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync())
        {
            return NotFound();
        }

        if (Id is { } id)
        {
            if (await DeckService.OwnedWordAsync(Db, UserId, id, Ct) is not { } word || word.DeckId != Deck)
            {
                return NotFound();
            }

            (Term, Meaning, Example, ExampleMeaning, Note, Pos) = (word.Term, word.Meaning, word.Example, word.ExampleMeaning, word.Note, word.PartOfSpeech);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? next)
    {
        if (!await LoadAsync())
        {
            return NotFound();
        }

        var saved = await DeckService.SaveWordAsync(Db, UserId, Deck, Id, new WordInput(Term, Meaning, Example, ExampleMeaning, Note, Pos), Ct);
        if (saved.Status == OutcomeStatus.Denied)
        {
            return NotFound();
        }

        if (!saved.Ok)
        {
            ModelState.AddModelError(saved.Field ?? string.Empty, saved.Error!);
            return Page();
        }

        Flash(Text.T("Common.SavedNamed", saved.Value!.Term));
        return LocalRedirect(next is not null ? $"/Decks/{Deck}/Word" : IsNew ? $"/Decks/{Deck}" : $"/Words/{Id}");
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (Id is not { } id || await DeckService.DeleteWordAsync(Db, UserId, id, Ct) is not { } deckId)
        {
            return NotFound();
        }

        Flash(Text.T("Words.Deleted"));
        return LocalRedirect($"/Decks/{deckId}");
    }
}
