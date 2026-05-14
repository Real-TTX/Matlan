namespace Matlen.Models;

public sealed class UserWordProgress
{
    public Guid UserId { get; set; }
    public Guid DictionaryId { get; set; }
    public Guid WordId { get; set; }
    public bool IsFavorite { get; set; }
    public int Score { get; set; }
    public int TimesSeen { get; set; }
    public int TimesCorrect { get; set; }
    public DateTimeOffset? LastReviewedAtUtc { get; set; }
}
