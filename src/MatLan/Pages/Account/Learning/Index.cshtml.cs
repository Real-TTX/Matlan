using MatLan.Data;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Account.Learning;

/// <summary>The languages the person learns; choosing one makes it the current one.</summary>
public sealed class IndexModel(AppDbContext db) : AppPageModel
{
    public IReadOnlyList<Learner> Items { get; private set; } = [];

    public async Task OnGetAsync() => Items = await LearnerService.ListAsync(db, UserId, HttpContext.RequestAborted);

    public async Task<IActionResult> OnPostSelectAsync(long id)
        => await LearnerService.SelectAsync(db, UserId, id, HttpContext.RequestAborted) ? LocalRedirect("/Today") : NotFound();
}
