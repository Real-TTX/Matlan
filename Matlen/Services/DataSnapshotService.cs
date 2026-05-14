using System.Text.Json;
using Matlen.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Matlen.Services;

public sealed class DataSnapshotService(
    MatlenDbContext dbContext,
    IOptions<StorageOptions> storageOptions)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _dataPath = storageOptions.Value.DataPath;

    public async Task SyncAllAsync()
    {
        EnsureDirectories();

        await SyncGlobalConfigAsync();

        var dictionaryIds = await dbContext.Dictionaries.AsNoTracking().Select(x => x.Id).ToListAsync();
        foreach (var dictionaryId in dictionaryIds)
        {
            await SyncDictionaryAsync(dictionaryId);
        }

        var userIds = await dbContext.Users.AsNoTracking().Select(x => x.Id).ToListAsync();
        foreach (var userId in userIds)
        {
            await SyncUserSettingsAsync(userId);
        }
    }

    public async Task SyncGlobalConfigAsync()
    {
        EnsureDirectories();
        var wordCounts = await dbContext.Words.AsNoTracking()
            .GroupBy(x => x.DictionaryId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        var dictionaries = await dbContext.Dictionaries.AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.SourceLanguage,
                x.TargetLanguage,
                x.IsActive
            })
            .ToListAsync();

        var dictionarySnapshots = dictionaries
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.SourceLanguage,
                x.TargetLanguage,
                x.IsActive,
                WordCount = wordCounts.TryGetValue(x.Id, out var count) ? count : 0
            })
            .ToList();

        var users = await dbContext.Users.AsNoTracking()
            .OrderBy(x => x.UserName)
            .Select(x => new
            {
                x.Id,
                x.UserName,
                x.Role
            })
            .ToListAsync();

        var global = new
        {
            schema = "matlen.v1",
            generatedAtUtc = DateTimeOffset.UtcNow,
            database = "matlen.db",
            templatePath = "template",
            dictionaries = dictionarySnapshots,
            users
        };

        await WriteJsonAsync(Path.Combine(_dataPath, "config", "global.json"), global);
    }

    public async Task SyncDictionaryAsync(Guid dictionaryId)
    {
        EnsureDirectories();
        var dictionary = await dbContext.Dictionaries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dictionaryId);
        if (dictionary is null)
        {
            return;
        }

        var words = await dbContext.Words.AsNoTracking()
            .Where(x => x.DictionaryId == dictionaryId)
            .OrderBy(x => x.Word)
            .ThenBy(x => x.Translation)
            .Select(x => new
            {
                x.Id,
                x.Word,
                x.WordCode,
                x.Translation,
                x.TranslationCode,
                x.TranslationDescription,
                x.TranslationSample
            })
            .ToListAsync();

        var snapshot = new
        {
            schema = "matlen.dictionary.v1",
            generatedAtUtc = DateTimeOffset.UtcNow,
            dictionary.Id,
            dictionary.Name,
            dictionary.SourceLanguage,
            dictionary.TargetLanguage,
            dictionary.Description,
            dictionary.IsActive,
            dictionary.CreatedAtUtc,
            wordCount = words.Count,
            words
        };

        await WriteJsonAsync(Path.Combine(_dataPath, "dictionaries", $"{dictionaryId}.json"), snapshot);
    }

    public async Task SyncUserSettingsAsync(Guid userId)
    {
        EnsureDirectories();
        var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId);
        if (user is null)
        {
            return;
        }

        var snapshot = new
        {
            schema = "matlen.user-settings.v1",
            generatedAtUtc = DateTimeOffset.UtcNow,
            user.Id,
            user.UserName,
            user.Role,
            user.NativeLanguage,
            user.LearningLanguage,
            user.CreatedAtUtc,
            user.LastCourseCompletedAtUtc,
            trainerSettings = new
            {
                user.TrainerSettings.CourseSize,
                user.TrainerSettings.NewWordsPerCourse,
                user.TrainerSettings.ReviewBoost,
                user.TrainerSettings.RepeatIncorrectWordsInCourse
            }
        };

        await WriteJsonAsync(Path.Combine(_dataPath, "users", $"{userId}.json"), snapshot);
    }

    private void EnsureDirectories()
    {
        Directory.CreateDirectory(_dataPath);
        Directory.CreateDirectory(Path.Combine(_dataPath, "config"));
        Directory.CreateDirectory(Path.Combine(_dataPath, "dictionaries"));
        Directory.CreateDirectory(Path.Combine(_dataPath, "users"));
    }

    private static async Task WriteJsonAsync(string path, object value)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        await File.WriteAllTextAsync(path, json);
    }
}
