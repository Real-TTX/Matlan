using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Learning;

/// <summary>Starting a language: which one, from which, the level and how much a day.</summary>
public sealed class NewModel(AppDbContext db) : AppPageModel
{
    [BindProperty] public string Language { get; set; } = string.Empty;

    [BindProperty] public string Native { get; set; } = string.Empty;

    [BindProperty] public string Level { get; set; } = "A1";

    [BindProperty] public int Goal { get; set; } = 20;

    public bool First { get; private set; }

    private IReadOnlyList<string> _learned = [];

    /// <summary>The languages with a vocabulary, then the others (own lists and the AI), without the ones the person learns already.</summary>
    public IEnumerable<LearnLanguage> BuiltIn => LearnLanguages.All.Where(l => LearnLanguages.BuiltIn.Contains(l.Code) && !_learned.Contains(l.Code));

    public IEnumerable<LearnLanguage> Others => LearnLanguages.All.Where(l => !LearnLanguages.BuiltIn.Contains(l.Code) && !_learned.Contains(l.Code)).OrderBy(l => l.Name, StringComparer.CurrentCulture);

    public IEnumerable<Controls.Choice> NativeChoices => LearnLanguages.All.OrderByDescending(l => LearnLanguages.BuiltIn.Contains(l.Code)).ThenBy(l => l.Name, StringComparer.CurrentCulture).Select(l => new Controls.Choice(l.Code, l.Name));

    public IEnumerable<Controls.Choice> LevelChoices => LearnerService.Levels.Select(l => new Controls.Choice(l, Text.T("Languages.Level." + l), l));

    public IEnumerable<Controls.Choice> GoalChoices => Goals;

    /// <summary>The goals of a day, with the time they take.</summary>
    public static IEnumerable<Controls.Choice> Goals => LearnerService.Goals.Select(g => new Controls.Choice(g.ToString(System.Globalization.CultureInfo.InvariantCulture), Text.T("Languages.Goal.Words", g), Text.T("Languages.Goal.Minutes", g / 4)));

    private async Task LoadAsync()
    {
        _learned = [.. (await LearnerService.ListAsync(db, UserId, HttpContext.RequestAborted)).Select(l => l.Language)];
        First = _learned.Count == 0;
    }

    public async Task OnGetAsync()
    {
        await LoadAsync();
        Native = MatLan.Localization.Languages.IsGerman ? "de" : "en";
        Language = BuiltIn.FirstOrDefault(l => l.Code != Native)?.Code ?? string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadAsync();
        var started = await LearnerService.StartAsync(db, UserId, Language, Native, Level, Goal, HttpContext.RequestAborted);
        if (!started.Ok)
        {
            ModelState.AddModelError(started.Field ?? string.Empty, started.Error!);
            return Page();
        }

        return LocalRedirect("/Today");
    }
}
