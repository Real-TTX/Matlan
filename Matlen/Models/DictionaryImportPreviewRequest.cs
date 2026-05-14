namespace Matlen.Models;

public sealed class DictionaryImportPreviewRequest
{
    public string Content { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string? FormatHint { get; set; }
}
