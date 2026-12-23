using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Account.Learning;

/// <summary>How one language is learned: the goal of the day, the kind of exercises, the sound; and giving it up.</summary>
public sealed class EditModel(AppDbContext db) : AppPageModel
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }

    [BindProperty] public int Goal { get; set; }

    [BindProperty] public PracticeMode Mode { get; set; }

    [BindProperty] public bool Sound { get; set; }

    public string Name { get; private set; } = string.Empty;

    public IEnumerable<Controls.Choice> Modes =>
    [
        new(nameof(PracticeMode.Mixed), Text.T("Languages.Mode.Mixed"), Text.T("Languages.Mode.Mixed.Hint")),
        new(nameof(PracticeMode.Cards), Text.T("Languages.Mode.Cards"), Text.T("Languages.Mode.Cards.Hint")),
    ];

    private async Task<Learner?> LoadAsync()
    {
        var learner = (await LearnerService.ListAsync(db, UserId, HttpContext.RequestAborted)).FirstOrDefault(l => l.Id == Id);
        Name = learner is null ? string.Empty : LearnLanguages.Get(learner.Language).Name;
        return learner;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await LoadAsync() is not { } learner)
        {
            return NotFound();
        }

        (Goal, Mode, Sound) = (learner.DailyGoal, learner.Mode, learner.Sound);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!(await LearnerService.SaveAsync(db, UserId, Id, Goal, Mode, Sound, HttpContext.RequestAborted)).Ok)
        {
            return NotFound();
        }

        Flash(Text.T("Common.Saved"));
        return LocalRedirect("/Account/Languages");
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        await LoadAsync();
        if (!await LearnerService.DeleteAsync(db, UserId, Id, HttpContext.RequestAborted))
        {
            return NotFound();
        }

        Flash(Text.T("Common.DeletedNamed", Name));
        return LocalRedirect("/Account/Languages");
    }
}
