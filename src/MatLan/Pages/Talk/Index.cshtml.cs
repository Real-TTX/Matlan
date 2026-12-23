using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Ai;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Talk;

/// <summary>Conversations with the AI: the scenes to start one, and the ones of before.</summary>
public sealed class IndexModel(AppDbContext db) : LearnerPageModel(db)
{
    public bool Ai { get; private set; }

    public IReadOnlyList<Dialogue> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Ai = await AiService.IsAvailableAsync(Db, HttpContext.RequestServices, Ct);
        Items = await TalkService.ListAsync(Db, Learner, Ct);
    }

    public async Task<IActionResult> OnPostAsync(string scene)
    {
        var (dialogue, failure) = await TalkService.StartAsync(Db, HttpContext.RequestServices, Learner, scene, HttpContext.Connection.RemoteIpAddress?.ToString(), Ct);
        if (dialogue is not null)
        {
            return LocalRedirect($"/Talk/{dialogue.Id}");
        }

        FlashError(failure?.Message ?? Text.T("Ai.NoAnswer"));
        return LocalRedirect("/Talk");
    }
}
