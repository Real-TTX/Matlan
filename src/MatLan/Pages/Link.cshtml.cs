using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MatLan.Pages;

/// <summary>The list behind a link, for anybody who has it; a signed-in person can take a copy.</summary>
public sealed class LinkModel(AppDbContext db, CurrentUser me) : PageModel
{
    public const int Shown = 200;

    [BindProperty(SupportsGet = true)] public Guid Token { get; set; }

    public Deck? Deck { get; private set; }

    public bool SignedIn => me.IsAuthenticated;

    public async Task OnGetAsync()
    {
        Deck = await DeckService.SharedAsync(db, Token, HttpContext.RequestAborted);
        if (Deck is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!me.IsAuthenticated)
        {
            return LocalRedirect("/Account/Login?returnUrl=" + Uri.EscapeDataString($"/d/{Token}"));
        }

        var copy = await DeckService.CopyAsync(db, me.RequiredId, Token, HttpContext.RequestAborted);
        if (copy.Status == OutcomeStatus.Denied)
        {
            return NotFound();
        }

        if (!copy.Ok)
        {
            TempData["FlashError"] = copy.Error;
            return LocalRedirect($"/d/{Token}");
        }

        TempData["Flash"] = Text.T("Shared.Copied");
        return LocalRedirect($"/Decks/{copy.Value}");
    }
}
