using System.Text.Json;
using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Ai;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Decks;

/// <summary>
/// Many words at once for an own list: a pasted list or a file, and with an AI a photo, a text or a topic. The source becomes a proposal (<c>/live/words/propose</c>);
/// the person ticks what they want, and only that is stored.
/// </summary>
public sealed class AddModel(AppDbContext db) : LearnerPageModel(db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [BindProperty(SupportsGet = true)] public long Deck { get; set; }

    [BindProperty] public string Words { get; set; } = string.Empty;

    public string DeckName { get; private set; } = string.Empty;

    public bool Ai { get; private set; }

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

    public async Task<IActionResult> OnGetAsync() => await LoadAsync() ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync())
        {
            return NotFound();
        }

        List<WordInput>? words;
        try
        {
            words = JsonSerializer.Deserialize<List<WordInput>>(Words, Json);
        }
        catch (JsonException)
        {
            words = null;
        }

        if (words is not { Count: > 0 })
        {
            ModelState.AddModelError(string.Empty, Text.T("Add.Nothing"));
            return Page();
        }

        var added = await DeckService.AddWordsAsync(Db, UserId, Deck, [.. words.Take(DeckService.MaxWords)], Ct);
        if (!added.Ok)
        {
            return NotFound();
        }

        Flash(added.Value == 1 ? Text.T("Add.Done.One") : Text.T("Add.Done", added.Value));
        return LocalRedirect($"/Decks/{Deck}");
    }
}
