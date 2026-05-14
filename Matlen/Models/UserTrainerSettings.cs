namespace Matlen.Models;

using System.Text.Json.Serialization;

public sealed class UserTrainerSettings
{
    public int CourseSize { get; set; } = 20;
    public int NewWordsPerCourse { get; set; } = 6;
    public int ReviewBoost { get; set; } = 4;
    public bool RepeatIncorrectWordsInCourse { get; set; } = true;

    [JsonPropertyName("NewWordsPerSession")]
    public int LegacyNewWordsPerSession
    {
        set => NewWordsPerCourse = value;
    }

    [JsonPropertyName("RepeatIncorrectWordsInSession")]
    public bool LegacyRepeatIncorrectWordsInSession
    {
        set => RepeatIncorrectWordsInCourse = value;
    }
}
