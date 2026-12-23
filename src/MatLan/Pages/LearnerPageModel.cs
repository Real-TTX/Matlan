using MatLan.Data;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MatLan.Pages;

/// <summary>A page about the language the person is learning now. Without one, every such page leads to choosing the first language.</summary>
public abstract class LearnerPageModel(AppDbContext db) : AppPageModel
{
    protected AppDbContext Db { get; } = db;

    protected CancellationToken Ct => HttpContext.RequestAborted;

    public Learner Learner { get; private set; } = null!;

    public LearnLanguage Language => LearnLanguages.Get(Learner.Language);

    public LearnLanguage Native => LearnLanguages.Get(Learner.NativeLanguage);

    public string Zone => Me.TimeZone;

    public bool IsAdmin => Me.IsAdmin;

    public override async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        if (await LearnerService.CurrentAsync(Db, UserId, Ct) is not { } learner)
        {
            context.Result = new LocalRedirectResult("/Languages/New");
            return;
        }

        Learner = learner;
        await next();
    }
}
