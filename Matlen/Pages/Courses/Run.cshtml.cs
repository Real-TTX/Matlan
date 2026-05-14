using System.Text;
using Matlen.Extensions;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Pages.Courses;

public sealed class RunModel(ITrainingService trainingService, MatlenDbContext dbContext) : PageModel
{
    public LearningCourse? Course { get; private set; }
    public CourseWord? CurrentCourseWord { get; private set; }
    public WordEntry? CurrentWord { get; private set; }
    public DictionaryDefinition? Dictionary { get; private set; }
    public UserWordProgress? CurrentProgress { get; private set; }
    public bool Completed => Course?.CompletedAtUtc is not null;
    public int CompletedCount => Course?.Words.Count(x => x.Result.HasValue) ?? 0;
    public int TotalCount => Course?.Words.Count ?? 0;
    public bool ShowResult { get; private set; }
    public bool LastAnswerWasCorrect { get; private set; }
    public string SubmittedAnswer { get; private set; } = string.Empty;

    [BindProperty]
    public CourseAnswer Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        await LoadAsync(id);
        return Course is null ? RedirectToPage("/Index") : Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, string operation, bool markUnknown = false, Guid? dictionaryId = null, Guid? wordId = null)
    {
        switch (operation)
        {
            case "toggleFavorite":
                if (dictionaryId.HasValue && wordId.HasValue)
                {
                    await trainingService.ToggleFavoriteAsync(User.GetRequiredUserId(), dictionaryId.Value, wordId.Value);
                }

                return RedirectToPage(new { id });

            case "next":
                if (Input.CourseId == Guid.Empty)
                {
                    return RedirectToPage(new { id });
                }

                await trainingService.SubmitAnswerAsync(User.GetRequiredUserId(), Input);
                return RedirectToPage(new { id = Input.CourseId });

            case "check":
            default:
                await LoadAsync(Input.CourseId == Guid.Empty ? id : Input.CourseId);
                if (Course is null || CurrentWord is null)
                {
                    return RedirectToPage("/Index");
                }

                Input.UserAnswer ??= string.Empty;
                SubmittedAnswer = markUnknown ? "I don't know" : Input.UserAnswer;
                LastAnswerWasCorrect = !markUnknown && AreEquivalent(Input.UserAnswer, CurrentWord.Translation);
                Input.Rating = LastAnswerWasCorrect ? 2 : -2;
                ShowResult = true;
                return Page();
        }
    }

    private async Task LoadAsync(Guid id)
    {
        var userId = User.GetRequiredUserId();
        Course = await trainingService.GetCourseAsync(id, userId);
        if (Course is null)
        {
            return;
        }

        Dictionary = await dbContext.Dictionaries.AsNoTracking().FirstAsync(x => x.Id == Course.DictionaryId);
        var nextWord = Course.Words.FirstOrDefault(x => !x.Result.HasValue);
        CurrentCourseWord = nextWord;
        CurrentWord = nextWord is null ? null : await dbContext.Words.AsNoTracking().FirstOrDefaultAsync(x => x.Id == nextWord.WordId);
        CurrentProgress = CurrentWord is null
            ? null
            : await dbContext.Progress.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId && x.DictionaryId == Dictionary.Id && x.WordId == CurrentWord.Id);
        if (CurrentWord is not null)
        {
            Input.CourseId = Course.Id;
            Input.CourseWordId = nextWord!.Id;
            Input.WordId = CurrentWord.Id;
        }
    }

    public string GetLastSeenLabel()
    {
        if (CurrentProgress?.LastReviewedAtUtc is null)
        {
            return "never seen";
        }

        var delta = DateTimeOffset.UtcNow - CurrentProgress.LastReviewedAtUtc.Value;
        if (delta.TotalMinutes < 1)
        {
            return "seen just now";
        }

        if (delta.TotalHours < 1)
        {
            return $"{(int)delta.TotalMinutes} min ago";
        }

        if (delta.TotalDays < 1)
        {
            return $"{(int)delta.TotalHours} h ago";
        }

        return $"{Math.Max(1, (int)delta.TotalDays)} days ago";
    }

    private static bool AreEquivalent(string? left, string? right)
    {
        return Normalize(left) == Normalize(right);
    }

    private static string Normalize(string? value)
    {
        value ??= string.Empty;
        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character) || char.IsWhiteSpace(character))
            {
                builder.Append(character);
            }
        }

        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
