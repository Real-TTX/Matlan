using Matlen.Extensions;
using Matlen.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Pages.Courses;

public sealed class StartModel(ITrainingService trainingService, MatlenDbContext dbContext) : PageModel
{
    public IActionResult OnGet()
    {
        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostAsync(Guid dictionaryId, bool favoritesOnly = false, string operation = "start", Guid? courseId = null)
    {
        var userId = User.GetRequiredUserId();
        if (string.Equals(operation, "cancel", StringComparison.OrdinalIgnoreCase))
        {
            await trainingService.CancelOpenCourseAsync(userId, courseId);
            return RedirectToPage("/Index");
        }

        var openCourseId = (await dbContext.Courses.AsNoTracking()
            .Where(x => x.UserId == userId && x.CompletedAtUtc == null)
            .ToListAsync())
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => x.Id)
            .FirstOrDefault();

        if (openCourseId != Guid.Empty)
        {
            return RedirectToPage("/Courses/Run", new { id = openCourseId });
        }

        if (dictionaryId == Guid.Empty)
        {
            dictionaryId = await dbContext.Dictionaries.Where(x => x.IsActive).Select(x => x.Id).FirstOrDefaultAsync();
        }

        if (dictionaryId == Guid.Empty)
        {
            return RedirectToPage("/Index");
        }

        var course = await trainingService.StartCourseAsync(userId, dictionaryId, favoritesOnly);
        return RedirectToPage("/Courses/Run", new { id = course.Id });
    }
}
