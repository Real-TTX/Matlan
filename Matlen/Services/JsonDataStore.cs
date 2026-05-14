using System.Text.Json;
using Matlen.Models;
using Matlen.Options;
using Microsoft.Extensions.Options;

namespace Matlen.Services;

public sealed class JsonDataStore : IDataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly string _filePath;
    private readonly string _templatePath;

    public JsonDataStore(IOptions<StorageOptions> options)
    {
        _filePath = Path.Combine(options.Value.DataPath, "app-data.json");
        _templatePath = options.Value.TemplatePath;
    }

    public async Task EnsureCreatedAsync()
    {
        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        Directory.CreateDirectory(_templatePath);

        if (!File.Exists(_filePath))
        {
            await WriteAsync(new AppData());
        }
    }

    public async Task<AppData> ReadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await using var stream = File.Open(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var data = await JsonSerializer.DeserializeAsync<AppData>(stream, JsonOptions);
            return data ?? new AppData();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task WriteAsync(AppData data)
    {
        await _lock.WaitAsync();
        try
        {
            var tempFile = $"{_filePath}.tmp";
            await using (var stream = File.Create(tempFile))
            {
                await JsonSerializer.SerializeAsync(stream, data, JsonOptions);
            }

            File.Move(tempFile, _filePath, true);
        }
        finally
        {
            _lock.Release();
        }
    }
}
