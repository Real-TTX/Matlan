namespace Matlen.Models;

public sealed class WordSnapshot
{
    public Guid WordId { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public int Score { get; set; }
}
