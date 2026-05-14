using System.ComponentModel.DataAnnotations.Schema;

namespace Matlen.Models;

public sealed class DictionaryDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string SourceLanguage { get; set; } = string.Empty;
    public string TargetLanguage { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<WordEntry> Words { get; set; } = [];

    [NotMapped]
    public int WordCount { get; set; }
}
