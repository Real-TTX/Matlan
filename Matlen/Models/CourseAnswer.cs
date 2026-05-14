namespace Matlen.Models;

public sealed class CourseAnswer
{
    public Guid CourseId { get; set; }
    public Guid CourseWordId { get; set; }
    public Guid WordId { get; set; }
    public int Rating { get; set; }
    public string UserAnswer { get; set; } = string.Empty;
}
