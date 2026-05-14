using Matlen.Models;
using Matlen.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Matlen.Services;

public sealed class TrainingService(
    MatlenDbContext dbContext,
    IOptions<StorageOptions> storageOptions) : ITrainingService
{
    private readonly string _globalSnapshotPath = Path.Combine(storageOptions.Value.DataPath, "config", "global.json");

    public async Task<DashboardStats> GetDashboardAsync(Guid userId)
    {
        var user = await dbContext.Users.AsNoTracking().FirstAsync(x => x.Id == userId);
        var dictionaries = await dbContext.Dictionaries.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
        var activeDictionary = dictionaries.FirstOrDefault();
        var activeDictionaryIds = dictionaries.Select(x => x.Id).ToList();
        var cachedWordCounts = await LoadCachedWordCountsAsync();
        var openCourse = (await dbContext.Courses.AsNoTracking()
            .Include(x => x.Words)
            .Where(x => x.UserId == userId && x.CompletedAtUtc == null)
            .ToListAsync())
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefault();
        var openCourseDictionaryName = string.Empty;
        if (openCourse is not null)
        {
            openCourseDictionaryName = await dbContext.Dictionaries.AsNoTracking()
                .Where(x => x.Id == openCourse.DictionaryId)
                .Select(x => x.Name)
                .FirstOrDefaultAsync() ?? string.Empty;
        }

        var completedCourses = await dbContext.Courses.AsNoTracking()
            .Where(x => x.UserId == userId && x.CompletedAtUtc != null)
            .Select(x => x.CompletedAtUtc!.Value)
            .ToListAsync();

        var progressQuery = dbContext.Progress.AsNoTracking().Where(x => x.UserId == userId);
        var repeatWords = await progressQuery.CountAsync(x => x.Score < user.TrainerSettings.ReviewBoost);
        var favoriteWords = await progressQuery.CountAsync(x => x.IsFavorite);
        var totalWords = activeDictionaryIds.Sum(id => cachedWordCounts.GetValueOrDefault(id));
        var knownWordCount = activeDictionaryIds.Count == 0
            ? 0
            : await progressQuery.Where(x => activeDictionaryIds.Contains(x.DictionaryId)).Select(x => x.WordId).Distinct().CountAsync();
        var activeDictionaryWordCount = activeDictionary is null
            ? 0
            : cachedWordCounts.GetValueOrDefault(activeDictionary.Id);

        var hardWords = activeDictionaryIds.Count == 0
            ? []
            : await (from item in progressQuery
                     where activeDictionaryIds.Contains(item.DictionaryId) && item.Score < user.TrainerSettings.ReviewBoost
                     join word in dbContext.Words.AsNoTracking()
                         on new { item.DictionaryId, WordId = item.WordId } equals new { word.DictionaryId, WordId = word.Id }
                     orderby item.Score, item.TimesSeen, word.Word
                     select new WordSnapshot
                     {
                         WordId = word.Id,
                         Prompt = word.Word,
                         Answer = word.Translation,
                         Score = item == null ? 0 : item.Score
                     })
                .Take(5)
                .ToListAsync();

        var favorites = activeDictionaryIds.Count == 0
            ? []
            : await (from item in progressQuery
                     where item.IsFavorite && activeDictionaryIds.Contains(item.DictionaryId)
                     join word in dbContext.Words.AsNoTracking()
                         on new { item.DictionaryId, WordId = item.WordId } equals new { word.DictionaryId, WordId = word.Id }
                     orderby item.Score, item.TimesSeen, word.Word
                     select new WordSnapshot
                     {
                         WordId = word.Id,
                         Prompt = word.Word,
                         Answer = word.Translation,
                         Score = item.Score
                     })
                .Take(8)
                .ToListAsync();

        return new DashboardStats
        {
            StreakDays = CalculateStreak(completedCourses),
            TotalCourses = completedCourses.Count,
            TotalWords = totalWords,
            RepeatWords = repeatWords,
            NewWordsReady = Math.Max(0, totalWords - knownWordCount),
            ActiveDictionaryId = activeDictionary?.Id,
            ActiveDictionaryName = activeDictionary?.Name ?? string.Empty,
            ActiveDictionaryWordCount = activeDictionaryWordCount,
            CourseSize = activeDictionary is null ? 0 : Math.Min(user.TrainerSettings.CourseSize, activeDictionaryWordCount),
            FavoriteWords = favoriteWords,
            OpenCourseId = openCourse?.Id,
            OpenCourseDictionaryName = openCourseDictionaryName,
            OpenCourseCompletedCount = openCourse?.Words.Count(x => x.Result.HasValue) ?? 0,
            OpenCourseTotalCount = openCourse?.Words.Count ?? 0,
            HardWords = hardWords,
            FavoriteItems = favorites,
            AvailableDictionaries = dictionaries
        };
    }

    public async Task<LearningCourse> StartCourseAsync(Guid userId, Guid dictionaryId, bool favoritesOnly = false)
    {
        var user = await dbContext.Users.FirstAsync(x => x.Id == userId);
        var dictionary = dictionaryId == Guid.Empty
            ? await dbContext.Dictionaries.FirstAsync(x => x.IsActive)
            : await dbContext.Dictionaries.FirstAsync(x => x.Id == dictionaryId);

        var progress = await dbContext.Progress
            .Where(x => x.UserId == userId && x.DictionaryId == dictionary.Id)
            .ToDictionaryAsync(x => x.WordId);

        var candidateCount = favoritesOnly
            ? await dbContext.Progress.Where(x => x.UserId == userId && x.DictionaryId == dictionary.Id && x.IsFavorite).CountAsync()
            : await dbContext.Words.Where(x => x.DictionaryId == dictionary.Id).CountAsync();

        if (favoritesOnly && candidateCount == 0)
        {
            throw new InvalidOperationException("No favorites are available for this user yet.");
        }

        var targetCourseSize = Math.Min(user.TrainerSettings.CourseSize, candidateCount);
        if (targetCourseSize == 0)
        {
            throw new InvalidOperationException("This dictionary does not contain any words yet.");
        }

        var desiredNewWords = favoritesOnly
            ? 0
            : progress.Count == 0
                ? targetCourseSize
                : Math.Min(user.TrainerSettings.NewWordsPerCourse, targetCourseSize);

        var reviewLimit = Math.Max(0, targetCourseSize - desiredNewWords);
        var reviewWords = favoritesOnly
            ? await (from word in dbContext.Words
                     join item in dbContext.Progress on new { DictionaryId = word.DictionaryId, WordId = word.Id }
                        equals new { item.DictionaryId, item.WordId }
                     where word.DictionaryId == dictionary.Id && item.UserId == userId && item.IsFavorite
                     orderby item.Score, item.TimesSeen, word.Word
                     select word.Id)
                .Take(targetCourseSize)
                .ToListAsync()
            : await (from word in dbContext.Words
                     join item in dbContext.Progress on new { DictionaryId = word.DictionaryId, WordId = word.Id }
                        equals new { item.DictionaryId, item.WordId }
                     where word.DictionaryId == dictionary.Id && item.UserId == userId
                     orderby item.Score, item.TimesSeen, word.Word
                     select word.Id)
                .Take(reviewLimit)
                .ToListAsync();

        var selectedIds = new HashSet<Guid>(reviewWords);

        if (!favoritesOnly)
        {
            var newWords = await (from word in dbContext.Words
                                  where word.DictionaryId == dictionary.Id && !selectedIds.Contains(word.Id)
                                  join item in dbContext.Progress.Where(x => x.UserId == userId && x.DictionaryId == dictionary.Id)
                                      on word.Id equals item.WordId into progressByWord
                                  from item in progressByWord.DefaultIfEmpty()
                                  where item == null
                                  select word.Id)
                .Take(desiredNewWords)
                .ToListAsync();

            foreach (var id in newWords)
            {
                selectedIds.Add(id);
            }
        }

        var remaining = targetCourseSize - selectedIds.Count;
        if (remaining > 0)
        {
            var fallbackIds = await (from word in dbContext.Words
                                     where word.DictionaryId == dictionary.Id && !selectedIds.Contains(word.Id)
                                     join item in dbContext.Progress.Where(x => x.UserId == userId && x.DictionaryId == dictionary.Id)
                                         on word.Id equals item.WordId into progressByWord
                                     from item in progressByWord.DefaultIfEmpty()
                                     orderby item == null ? int.MaxValue : item.Score, item == null ? 0 : item.TimesSeen, word.Word
                                     select word.Id)
                .Take(remaining)
                .ToListAsync();

            foreach (var id in fallbackIds)
            {
                selectedIds.Add(id);
            }
        }

        var openCourses = await dbContext.Courses.Include(x => x.Words)
            .Where(x => x.UserId == userId && x.CompletedAtUtc == null)
            .ToListAsync();
        if (openCourses.Count > 0)
        {
            dbContext.Courses.RemoveRange(openCourses);
        }

        var orderedWordIds = selectedIds.Take(targetCourseSize).ToList();
        var course = new LearningCourse
        {
            UserId = userId,
            DictionaryId = dictionary.Id,
            Words = orderedWordIds.Select((wordId, index) => new CourseWord
            {
                WordId = wordId,
                Order = index
            }).ToList()
        };

        dbContext.Courses.Add(course);
        await dbContext.SaveChangesAsync();
        return course;
    }

    public async Task<LearningCourse?> GetCourseAsync(Guid courseId, Guid userId)
    {
        var course = await dbContext.Courses
            .Include(x => x.Words)
            .FirstOrDefaultAsync(x => x.Id == courseId && x.UserId == userId);

        if (course is null)
        {
            return null;
        }

        course.Words = course.Words.OrderBy(x => x.Order).ToList();
        return course;
    }

    public async Task CancelOpenCourseAsync(Guid userId, Guid? courseId = null)
    {
        var query = dbContext.Courses
            .Include(x => x.Words)
            .Where(x => x.UserId == userId && x.CompletedAtUtc == null);

        if (courseId.HasValue && courseId.Value != Guid.Empty)
        {
            query = query.Where(x => x.Id == courseId.Value);
        }

        var openCourses = await query.ToListAsync();
        if (openCourses.Count == 0)
        {
            return;
        }

        dbContext.Courses.RemoveRange(openCourses);
        await dbContext.SaveChangesAsync();
    }

    public async Task SubmitAnswerAsync(Guid userId, CourseAnswer answer)
    {
        var course = await dbContext.Courses
            .Include(x => x.Words)
            .FirstOrDefaultAsync(x => x.Id == answer.CourseId && x.UserId == userId);

        if (course is null || course.CompletedAtUtc is not null)
        {
            return;
        }

        var courseWord = course.Words.FirstOrDefault(x => x.Id == answer.CourseWordId)
            ?? course.Words.First(x => x.WordId == answer.WordId && !x.Result.HasValue);
        courseWord.Result = answer.Rating;
        course.CurrentIndex = Math.Min(course.CurrentIndex + 1, course.Words.Count);

        var user = await dbContext.Users.FirstAsync(x => x.Id == userId);
        if (answer.Rating < 0 && user.TrainerSettings.RepeatIncorrectWordsInCourse && !courseWord.RepeatQueued)
        {
            var repeatWord = new CourseWord
            {
                CourseId = course.Id,
                WordId = courseWord.WordId,
                Order = course.Words.Count,
                IsRepeat = true
            };
            course.Words.Add(repeatWord);
            dbContext.CourseWords.Add(repeatWord);
            courseWord.RepeatQueued = true;
        }

        var progress = await dbContext.Progress.FindAsync(userId, course.DictionaryId, answer.WordId);
        if (progress is null)
        {
            progress = new UserWordProgress
            {
                UserId = userId,
                DictionaryId = course.DictionaryId,
                WordId = answer.WordId
            };
            dbContext.Progress.Add(progress);
        }

        progress.TimesSeen++;
        progress.LastReviewedAtUtc = DateTimeOffset.UtcNow;
        progress.Score = Math.Clamp(progress.Score + answer.Rating, 0, 12);
        if (answer.Rating > 0)
        {
            progress.TimesCorrect++;
        }

        if (course.Words.All(x => x.Result.HasValue))
        {
            course.CompletedAtUtc = DateTimeOffset.UtcNow;
            user.LastCourseCompletedAtUtc = course.CompletedAtUtc;
        }

        await dbContext.SaveChangesAsync();
    }

    public async Task<bool> ToggleFavoriteAsync(Guid userId, Guid dictionaryId, Guid wordId)
    {
        var progress = await dbContext.Progress.FindAsync(userId, dictionaryId, wordId);
        if (progress is null)
        {
            progress = new UserWordProgress
            {
                UserId = userId,
                DictionaryId = dictionaryId,
                WordId = wordId
            };
            dbContext.Progress.Add(progress);
        }

        progress.IsFavorite = !progress.IsFavorite;
        await dbContext.SaveChangesAsync();
        return progress.IsFavorite;
    }

    private static int CalculateStreak(List<DateTimeOffset> completedDates)
    {
        var dates = completedDates
            .Select(x => x.Date)
            .Distinct()
            .OrderDescending()
            .ToList();

        if (dates.Count == 0)
        {
            return 0;
        }

        var streak = 0;
        var cursor = DateTimeOffset.UtcNow.Date;

        foreach (var date in dates)
        {
            if (date == cursor || (streak == 0 && date == cursor.AddDays(-1)))
            {
                streak++;
                cursor = date.AddDays(-1);
            }
            else if (date == cursor)
            {
                streak++;
                cursor = date.AddDays(-1);
            }
            else
            {
                break;
            }
        }

        return streak;
    }

    private async Task<Dictionary<Guid, int>> LoadCachedWordCountsAsync()
    {
        if (!File.Exists(_globalSnapshotPath))
        {
            return [];
        }

        await using var stream = File.OpenRead(_globalSnapshotPath);
        var snapshot = await System.Text.Json.JsonSerializer.DeserializeAsync<GlobalConfigSnapshot>(stream);
        return snapshot?.Dictionaries?
            .ToDictionary(x => x.Id, x => x.WordCount) ?? [];
    }

    private sealed class GlobalConfigSnapshot
    {
        public List<DictionarySummary>? Dictionaries { get; set; }
    }

    private sealed class DictionarySummary
    {
        public Guid Id { get; set; }
        public int WordCount { get; set; }
    }
}
