using System.Text.Json.Serialization;

namespace Matlen.Models;

public sealed class AppData
{
    public List<AppUser> Users { get; set; } = [];
    public List<DictionaryDefinition> Dictionaries { get; set; } = [];
    public List<UserWordProgress> Progress { get; set; } = [];
    public List<LearningCourse> Courses { get; set; } = [];

    [JsonPropertyName("Sessions")]
    public List<LearningCourse> LegacySessions
    {
        set => Courses = value;
    }
}
