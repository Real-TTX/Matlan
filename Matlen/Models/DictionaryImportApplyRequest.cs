namespace Matlen.Models;

public sealed class DictionaryImportApplyRequest
{
    public Guid DictionaryId { get; set; }
    public string Content { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string? FormatHint { get; set; }
    public DictionaryImportFieldMapping Mapping { get; set; } = new();
}
