using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Talk;

/// <summary>One conversation. It belongs to the language it was started in, whatever the person learns now.</summary>
public sealed class DialogueModel(AppDbContext db) : AppPageModel
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }

    public Dialogue Dialogue { get; private set; } = null!;

    public LearnLanguage Language { get; private set; } = null!;

    public LearnLanguage Native { get; private set; } = null!;

    public IReadOnlyList<TalkMessage> Messages { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (await TalkService.GetAsync(db, UserId, Id, HttpContext.RequestAborted) is not { } dialogue)
        {
            return NotFound();
        }

        Dialogue = dialogue;
        Language = LearnLanguages.Get(dialogue.Learner!.Language);
        Native = LearnLanguages.Get(dialogue.Learner.NativeLanguage);
        Messages = TalkService.Messages(dialogue);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (!await TalkService.DeleteAsync(db, UserId, Id, HttpContext.RequestAborted))
        {
            return NotFound();
        }

        Flash(Text.T("Talk.Deleted"));
        return LocalRedirect("/Talk");
    }
}
