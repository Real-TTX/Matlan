using System.ComponentModel.DataAnnotations;
using Matlen.Extensions;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Pages.Profile;

public sealed class IndexModel(MatlenDbContext dbContext, DataSnapshotService snapshotService) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public async Task OnGetAsync()
    {
        var user = await dbContext.Users.FirstAsync(x => x.Id == User.GetRequiredUserId());
        Input = new InputModel
        {
            NativeLanguage = user.NativeLanguage,
            LearningLanguage = user.LearningLanguage,
            CourseSize = user.TrainerSettings.CourseSize,
            NewWordsPerCourse = user.TrainerSettings.NewWordsPerCourse,
            ReviewBoost = user.TrainerSettings.ReviewBoost,
            RepeatIncorrectWordsInCourse = user.TrainerSettings.RepeatIncorrectWordsInCourse
        };
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await dbContext.Users.FirstAsync(x => x.Id == User.GetRequiredUserId());
        user.NativeLanguage = Input.NativeLanguage;
        user.LearningLanguage = Input.LearningLanguage;
        user.TrainerSettings.CourseSize = Input.CourseSize;
        user.TrainerSettings.NewWordsPerCourse = Input.NewWordsPerCourse;
        user.TrainerSettings.ReviewBoost = Input.ReviewBoost;
        user.TrainerSettings.RepeatIncorrectWordsInCourse = Input.RepeatIncorrectWordsInCourse;
        await dbContext.SaveChangesAsync();
        await snapshotService.SyncUserSettingsAsync(user.Id);
        return RedirectToPage();
    }

    public sealed class InputModel
    {
        [Required]
        public string NativeLanguage { get; set; } = string.Empty;

        [Required]
        public string LearningLanguage { get; set; } = string.Empty;

        [Range(10, 100)]
        public int CourseSize { get; set; } = 20;

        [Range(1, 20)]
        public int NewWordsPerCourse { get; set; } = 6;

        [Range(1, 10)]
        public int ReviewBoost { get; set; } = 4;

        public bool RepeatIncorrectWordsInCourse { get; set; } = true;
    }
}
