using System.Text.Json;
using MatLan.Data;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Ai;

/// <summary>
/// The settings of the AI of the installation (kept as JSON in <c>SystemSetting.AiSettings</c>): whether it is on, the instructions of the site and the limits that keep the costs in check.
/// A limit of 0 means: no limit. The defaults are for settings that were never saved. The instructions are layers (see <see cref="AiInstructions"/>): the operator's
/// (the variable <c>MATLAN_AI_OPERATOR</c>, e.g. from a cloud), the instruction of the site (empty = the built-in text), the fixed part and the situation.
/// </summary>
public sealed class AiSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>The instruction of the site ("we are a school class of 12-year-olds"). Empty = the built-in text <see cref="AiInstructions.DefaultSite"/>.</summary>
    public string Instruction { get; set; } = string.Empty;

    /// <summary>Tokens one person may use per day. A turn of a conversation costs about 1 000 tokens, a photo of a page a few thousand.</summary>
    public int UserDailyTokens { get; set; } = 200_000;

    /// <summary>Tokens one person may use per month.</summary>
    public int UserMonthlyTokens { get; set; } = 2_000_000;

    /// <summary>Tokens all people together may use per month.</summary>
    public int MonthlyTokens { get; set; } = 20_000_000;

    /// <summary>Calls one address may make per minute.</summary>
    public int PerMinutePerAddress { get; set; } = 20;

    /// <summary>The length cap of one answer (a reasoning model thinks inside it, so it is generous).</summary>
    public int MaxTokens { get; set; } = 16_000;

    /// <summary>How long a call may take; thinking models need minutes.</summary>
    public int TimeoutSeconds { get; set; } = 280;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static AiSettings Parse(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<AiSettings>(string.IsNullOrWhiteSpace(json) ? "{}" : json, Json) ?? new AiSettings();
        }
        catch (JsonException)
        {
            return new AiSettings();
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>The settings as they are saved (no right needed to read them: they hold no secret).</summary>
    public static async Task<AiSettings> LoadAsync(AppDbContext db, CancellationToken ct = default)
        => Parse(await db.SystemSettings.AsNoTracking().Where(s => s.Id == 1).Select(s => s.AiSettings).FirstOrDefaultAsync(ct));
}
