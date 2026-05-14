using System.Text.Json;
using Matlen.Models;
using Matlen.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Matlen.Services;

public sealed class DatabaseBootstrapService(
    MatlenDbContext dbContext,
    IOptions<StorageOptions> storageOptions)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(storageOptions.Value.DataPath);
        await dbContext.Database.EnsureCreatedAsync();

        if (await dbContext.Users.AnyAsync())
        {
            return;
        }

        var legacyPath = Path.Combine(storageOptions.Value.DataPath, "app-data.json");
        if (!File.Exists(legacyPath))
        {
            return;
        }

        await using var stream = File.OpenRead(legacyPath);
        var legacy = await JsonSerializer.DeserializeAsync<AppData>(stream, JsonOptions);
        if (legacy is null)
        {
            return;
        }

        await ImportLegacyDataAsync(legacy);
    }

    private async Task ImportLegacyDataAsync(AppData legacy)
    {
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;

        if (legacy.Users.Count > 0)
        {
            dbContext.Users.AddRange(legacy.Users);
            await dbContext.SaveChangesAsync();
        }

        foreach (var dictionary in legacy.Dictionaries)
        {
            var words = dictionary.Words.ToList();
            dictionary.Words = [];
            dbContext.Dictionaries.Add(dictionary);
            await dbContext.SaveChangesAsync();

            foreach (var word in words)
            {
                word.DictionaryId = dictionary.Id;
            }

            await BulkInsertAsync(words, 5000, batch => dbContext.Words.AddRange(batch));
        }

        if (legacy.Progress.Count > 0)
        {
            await BulkInsertAsync(legacy.Progress, 5000, batch => dbContext.Progress.AddRange(batch));
        }

        foreach (var course in legacy.Courses)
        {
            var words = course.Words.ToList();
            course.Words = [];
            dbContext.Courses.Add(course);
            await dbContext.SaveChangesAsync();

            foreach (var word in words)
            {
                word.CourseId = course.Id;
            }

            await BulkInsertAsync(words, 5000, batch => dbContext.CourseWords.AddRange(batch));
        }

        dbContext.ChangeTracker.AutoDetectChangesEnabled = true;
    }

    private async Task BulkInsertAsync<T>(IReadOnlyList<T> items, int batchSize, Action<List<T>> addRange) where T : class
    {
        for (var index = 0; index < items.Count; index += batchSize)
        {
            var batch = items.Skip(index).Take(batchSize).ToList();
            addRange(batch);
            await dbContext.SaveChangesAsync();
            dbContext.ChangeTracker.Clear();
        }
    }
}
