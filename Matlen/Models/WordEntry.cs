using System.Text.Json.Serialization;

namespace Matlen.Models;

public sealed class WordEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DictionaryId { get; set; }
    public string Word { get; set; } = string.Empty;
    public string WordCode { get; set; } = string.Empty;
    public string Translation { get; set; } = string.Empty;
    public string TranslationCode { get; set; } = string.Empty;
    public string? TranslationDescription { get; set; }
    public string? TranslationSample { get; set; }

    // Legacy import compatibility for older JSON/data files.
    [JsonPropertyName("Prompt")]
    public string LegacyPrompt
    {
        set => Word = value;
    }

    [JsonPropertyName("Answer")]
    public string LegacyAnswer
    {
        set => Translation = value;
    }

    [JsonPropertyName("Hint")]
    public string? LegacyHint
    {
        set => TranslationDescription = value;
    }
}
