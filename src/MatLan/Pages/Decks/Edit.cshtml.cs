using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Decks;

/// <summary>The name of an own list. A new one leads on to adding its words.</summary>
public sealed class EditModel(AppDbContext db) : LearnerPageModel(db)
{
    [BindProperty(SupportsGet = true)] public long? Id { get; set; }

    [BindProperty] public string Name { get; set; } = string.Empty;

    [BindProperty] public string Description { get; set; } = string.Empty;

    public bool IsNew => Id is null;

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id is { } id)
        {
            if (await DeckService.OwnedAsync(Db, UserId, id, Ct) is not { } deck)
            {
                return NotFound();
            }

            (Name, Description) = (deck.Name, deck.Description);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var saved = await DeckService.SaveAsync(Db, Learner, Id, Name, Description, Ct);
        if (saved.Status == Services.OutcomeStatus.Denied)
        {
            return NotFound();
        }

        if (!saved.Ok)
        {
            ModelState.AddModelError(saved.Field ?? string.Empty, saved.Error!);
            return Page();
        }

        if (IsNew)
        {
            return LocalRedirect($"/Decks/{saved.Value!.Id}/Add");
        }

        Flash(Text.T("Common.SavedNamed", saved.Value!.Name));
        return LocalRedirect($"/Decks/{Id}");
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (Id is not { } id || await DeckService.OwnedAsync(Db, UserId, id, Ct) is not { } deck || !await DeckService.DeleteAsync(Db, UserId, id, Ct))
        {
            return NotFound();
        }

        Flash(Text.T("Common.DeletedNamed", deck.Name));
        return LocalRedirect("/Decks");
    }
}
