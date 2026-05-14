namespace Matlen.Models;

public sealed class CourseWord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public Guid WordId { get; set; }
    public int Order { get; set; }
    public int? Result { get; set; }
    public bool IsRepeat { get; set; }
    public bool RepeatQueued { get; set; }
}
