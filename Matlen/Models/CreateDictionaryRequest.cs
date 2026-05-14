namespace Matlen.Models;

public sealed class CreateDictionaryRequest
{
    public string Name { get; set; } = string.Empty;
    public string SourceLanguage { get; set; } = string.Empty;
    public string TargetLanguage { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool SetActive { get; set; } = true;
}
