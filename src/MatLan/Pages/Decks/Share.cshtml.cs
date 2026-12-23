using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Decks;

/// <summary>The link of an own list: whoever has it sees the words and can take a copy.</summary>
public sealed class ShareModel(AppDbContext db, InstanceService instance) : LearnerPageModel(db)
{
    [BindProperty(SupportsGet = true)] public long DeckId { get; set; }

    public Deck Deck { get; private set; } = null!;

    public string Link { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        if (await DeckService.OwnedAsync(Db, UserId, DeckId, Ct) is not { } deck)
        {
            return NotFound();
        }

        Deck = deck;
        Link = await Links.DeckAsync(instance, Request, deck.Token);
        return Page();
    }

    public Task<IActionResult> OnPostOnAsync() => ChangeAsync(true, false, null);

    public Task<IActionResult> OnPostOffAsync() => ChangeAsync(false, false, "Share.Off.Done");

    public Task<IActionResult> OnPostRenewAsync() => ChangeAsync(true, true, "Share.Renew.Done");

    private async Task<IActionResult> ChangeAsync(bool on, bool renew, string? message)
    {
        if (await DeckService.ShareAsync(Db, UserId, DeckId, on, renew, Ct) is null)
        {
            return NotFound();
        }

        if (message is not null)
        {
            Flash(Text.T(message));
        }

        return LocalRedirect($"/Decks/{DeckId}/Share");
    }
}
