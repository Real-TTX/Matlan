namespace Matlen.Models;

public sealed class LearningCourse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid DictionaryId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public int CurrentIndex { get; set; }
    public List<CourseWord> Words { get; set; } = [];
}
