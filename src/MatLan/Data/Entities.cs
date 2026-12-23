namespace MatLan.Data;

/// <summary>What every record has: an Id (BIGINT) and who created and changed it, and when (the columns are filled by <see cref="AppDbContext"/>).</summary>
public abstract class Entity
{
    public long Id { get; set; }

    public DateTime CreateDate { get; set; }

    public long? CreateUserId { get; set; }

    public DateTime UpdateDate { get; set; }

    public long? UpdateUserId { get; set; }
}

/// <summary>A record that supports soft delete: 0 = deleted, 1 = created, 2 = updated. A deleted record is hidden by a query filter.</summary>
public abstract class SoftEntity : Entity
{
    public const short Deleted = 0;
    public const short Created = 1;
    public const short Updated = 2;

    public short UpdateState { get; set; } = Created;
}

public enum UserRole
{
    Admin = 1,
    User = 2,
}

public sealed class User : SoftEntity
{
    /// <summary>The address to sign in with; unique, stored in lower case.</summary>
    public string Email { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.User;

    public bool IsActive { get; set; } = true;

    /// <summary>The IANA time zone dates are shown in.</summary>
    public string TimeZone { get; set; } = "Europe/Berlin";

    /// <summary>The language of the interface: en or de; empty = the language of the browser.</summary>
    public string Language { get; set; } = string.Empty;

    public int FailedLogins { get; set; }

    public DateTime? LockoutUntil { get; set; }

    public DateTime? LastLoginDate { get; set; }

    /// <summary>system, light or dark.</summary>
    public string Theme { get; set; } = "system";

    /// <summary>standard, paper, contrast or oled.</summary>
    public string Scheme { get; set; } = "standard";

    /// <summary>The person of MatIdentity (the claim <c>sub</c>) this account is linked with; null = a local account only.</summary>
    public string? ExternalSubject { get; set; }
}

/// <summary>A signed-in browser. The cookie carries the <see cref="Token"/>; the session lives in the database.</summary>
public sealed class UserSession : Entity
{
    public Guid Token { get; set; } = Guid.NewGuid();

    public long UserId { get; set; }

    public User? User { get; set; }

    public DateTime LastSeenDate { get; set; }

    public DateTime ExpiresDate { get; set; }

    public bool IsRevoked { get; set; }

    public string? UserAgent { get; set; }

    public string? IpAddress { get; set; }

    /// <summary>The ID token of a sign-in through MatIdentity (for the sign-out there); null for a local sign-in. A secret: never exported.</summary>
    public string? IdentityToken { get; set; }

    /// <summary>The session of MatIdentity (the claim <c>sid</c>) this session started with: the back-channel logout ends it by this.</summary>
    public string? IdentitySessionId { get; set; }
}

/// <summary>The few settings of the whole installation (one row, Id 1).</summary>
public sealed class SystemSetting : Entity
{
    /// <summary>Whether anyone may create an account. Closed until an administrator opens it (Administration → System): the first account of an installation can always
    /// sign up (it becomes the administrator), after it the administrators create the accounts.</summary>
    public bool RegistrationOpen { get; set; }

    /// <summary>The address the app is reached at from outside (for the links in mails); empty = the address of the request.</summary>
    public string? PublicUrl { get; set; }

    /// <summary>The fingerprint of the built-in vocabulary the database holds (<c>Services.Learning.BuiltInVocabulary</c>); another one in the app = the words are brought up to date.</summary>
    public string? VocabularyHash { get; set; }

    /// <summary>The settings of the AI (JSON: switched on, the instruction of the site, the limits); see <c>Services.Ai.AiSettings</c>.</summary>
    public string AiSettings { get; set; } = "{}";
}

// ---- AI ------------------------------------------------------------------------------------------------------------------------

public enum AiProvider
{
    /// <summary>Any server with the OpenAI-compatible /chat/completions (OpenAI, OpenRouter, Mistral, DeepSeek, an own server) and an API key.</summary>
    OpenAiCompatible = 0,

    /// <summary>A ChatGPT account, signed in with a device code (like Codex); the tokens are renewed by the app.</summary>
    ChatGpt = 1,
}

/// <summary>
/// A named connection to an AI ("Mistral", "OpenRouter free", "ChatGPT"). Exactly one is active. The key or the sign-in is not in this row: it lies encrypted in the data volume
/// under <see cref="SecretToken"/>, outside the database, so it is never part of a backup and never sent to a browser.
/// </summary>
public sealed class AiProfile : SoftEntity
{
    public string Name { get; set; } = string.Empty;

    public AiProvider Provider { get; set; } = AiProvider.OpenAiCompatible;

    /// <summary>The template the address came from ("openai", "mistral" …), for the page only.</summary>
    public string? Preset { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    /// <summary>The name of the secret file of this profile (the key, or the ChatGPT sign-in). A copy of a profile gets a new one.</summary>
    public Guid SecretToken { get; set; } = Guid.NewGuid();

    public string? Note { get; set; }
}

public enum AiAction
{
    /// <summary>A test of a profile from the administration.</summary>
    Test = 0,

    /// <summary>A word gets its meaning, a sentence and a note.</summary>
    Complete = 1,

    /// <summary>A photo (a page of a school book, a sheet) becomes a list of words.</summary>
    FromImage = 2,

    /// <summary>A text in the language gives the words worth learning.</summary>
    FromText = 3,

    /// <summary>A topic in a few words ("at the dentist") becomes a list of words.</summary>
    FromTopic = 4,

    /// <summary>A word is explained while learning, with a memory hook.</summary>
    Explain = 5,

    /// <summary>One turn of a conversation.</summary>
    Talk = 6,
}

public enum AiRunStatus
{
    Running = 0,
    Done = 1,
    Waiting = 2,
    LimitReached = 3,
    Stuck = 4,
    Error = 5,
    Cancelled = 6,
}

/// <summary>One call of the AI: what was asked, by whom, through which profile, what it cost and how it ended. The steps are in <see cref="AiRunStep"/>.</summary>
public sealed class AiRun : Entity
{
    public AiAction Action { get; set; }

    public AiRunStatus Status { get; set; } = AiRunStatus.Running;

    public long? UserId { get; set; }

    /// <summary>The brake per address: a hash of the address that changes every day, never the address.</summary>
    public string? AddressHash { get; set; }

    public string ProfileName { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int PromptTokens { get; set; }

    public int CompletionTokens { get; set; }

    /// <summary>The provider gave no numbers: the tokens are estimated (characters / 4).</summary>
    public bool TokensEstimated { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public string? Error { get; set; }

    /// <summary>What the person asked.</summary>
    public string? Prompt { get; set; }

    /// <summary>The checked answer (jsonb).</summary>
    public string ResultJson { get; set; } = "{}";

    public List<AiRunStep> Steps { get; set; } = [];

    public int TotalTokens => PromptTokens + CompletionTokens;
}

public enum AiStepKind
{
    Message = 0,
    Action = 1,
    Result = 2,
    Warning = 3,
}

public sealed class AiRunStep : Entity
{
    public long AiRunId { get; set; }

    public AiRun? AiRun { get; set; }

    public int Number { get; set; }

    public AiStepKind Kind { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTime OccurredDate { get; set; }
}
