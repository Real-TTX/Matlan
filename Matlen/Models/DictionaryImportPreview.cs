namespace Matlen.Models;

public sealed class DictionaryImportPreview
{
    public string DetectedFormat { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public List<string> Columns { get; set; } = [];
    public List<Dictionary<string, string>> SampleRows { get; set; } = [];
    public DictionaryImportFieldMapping SuggestedMapping { get; set; } = new();
    public int TotalRows { get; set; }
}
