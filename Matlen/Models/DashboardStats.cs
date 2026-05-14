namespace Matlen.Models;

public sealed class DashboardStats
{
    public int StreakDays { get; set; }
    public int TotalCourses { get; set; }
    public int TotalWords { get; set; }
    public int RepeatWords { get; set; }
    public int NewWordsReady { get; set; }
    public Guid? ActiveDictionaryId { get; set; }
    public string ActiveDictionaryName { get; set; } = string.Empty;
    public int ActiveDictionaryWordCount { get; set; }
    public int CourseSize { get; set; }
    public int FavoriteWords { get; set; }
    public Guid? OpenCourseId { get; set; }
    public string OpenCourseDictionaryName { get; set; } = string.Empty;
    public int OpenCourseCompletedCount { get; set; }
    public int OpenCourseTotalCount { get; set; }
    public List<WordSnapshot> HardWords { get; set; } = [];
    public List<WordSnapshot> FavoriteItems { get; set; } = [];
    public List<DictionaryDefinition> AvailableDictionaries { get; set; } = [];
}
