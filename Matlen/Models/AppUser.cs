namespace Matlen.Models;

using System.Text.Json.Serialization;

public sealed class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = AppRoles.User;
    public string NativeLanguage { get; set; } = string.Empty;
    public string LearningLanguage { get; set; } = string.Empty;
    public UserTrainerSettings TrainerSettings { get; set; } = new();
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastCourseCompletedAtUtc { get; set; }

    [JsonPropertyName("LastSessionCompletedAtUtc")]
    public DateTimeOffset? LegacyLastSessionCompletedAtUtc
    {
        set => LastCourseCompletedAtUtc = value;
    }
}
