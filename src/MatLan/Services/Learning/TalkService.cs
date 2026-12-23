using System.Text.Json;
using System.Text.Json.Serialization;
using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Ai;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Learning;

/// <summary>A scene to talk in. The texts are in the catalog (<c>Talk.Scene.&lt;id&gt;</c>); <paramref name="Role"/> tells the AI who it plays.</summary>
public sealed record Scene(string Id, string Icon, string Level, string Role);

public sealed record TalkWord(string Term, string Meaning);

public sealed record TalkCorrection(string Better, string Why);

/// <summary>One message of a conversation: of the learner (<c>me</c>, with the correction of the AI) or of the AI.</summary>
public sealed record TalkMessage(string From, string Text, string? Meaning = null, TalkCorrection? Correction = null, IReadOnlyList<TalkWord>? Words = null, IReadOnlyList<string>? Ideas = null);

/// <summary>Conversations with the AI in the language learned: the scenes, one turn after the other, the correction of what the learner wrote.</summary>
public static class TalkService
{
    public const int MaxMessage = 600;
    public const int MaxMessages = 80;
    private const int Remembered = 16;

    public static readonly IReadOnlyList<Scene> Scenes =
    [
        new("meet", "smile", "A1", "You are Alex, a friendly person at a party who does not know the learner yet."),
        new("cafe", "coffee", "A1", "You are the waiter of a small café; the learner comes in and wants to order."),
        new("market", "shopping-cart", "A1", "You sell fruit and vegetables at a market; the learner wants to buy something."),
        new("way", "map", "A2", "You are a passer-by in a city; the learner is lost and asks for the way."),
        new("hotel", "home", "A2", "You work at the reception of a hotel; the learner arrives and has a small problem with the booking."),
        new("doctor", "activity", "A2", "You are a doctor; the learner does not feel well and tells you what is wrong."),
        new("station", "clock", "A2", "You sell tickets at a railway station; the learner wants to travel and their train is late."),
        new("phone", "phone", "B1", "You answer the phone of an office; the learner wants to move an appointment."),
        new("job", "briefcase", "B1", "You lead a friendly job interview; the learner has applied for a job."),
        new("free", "message-square", "A1", "You are a pen friend of the learner; talk about their day and what they like."),
    ];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static IReadOnlyList<TalkMessage> Messages(Dialogue dialogue) => JsonSerializer.Deserialize<List<TalkMessage>>(dialogue.Messages, Json) ?? [];

    public static async Task<IReadOnlyList<Dialogue>> ListAsync(AppDbContext db, Learner learner, CancellationToken ct = default)
        => await db.Dialogues.AsNoTracking().Where(d => d.LearnerId == learner.Id).OrderByDescending(d => d.UpdateDate).Take(30).ToListAsync(ct);

    public static async Task<Dialogue?> GetAsync(AppDbContext db, long userId, long id, CancellationToken ct = default)
        => await db.Dialogues.Include(d => d.Learner).FirstOrDefaultAsync(d => d.Id == id && d.Learner!.UserId == userId, ct);

    /// <summary>Starts a conversation: the AI speaks first.</summary>
    public static async Task<(Dialogue? Dialogue, AssistFailure? Failure)> StartAsync(AppDbContext db, IServiceProvider services, Learner learner, string sceneId, string? address, CancellationToken ct = default)
    {
        var scene = Scenes.FirstOrDefault(s => s.Id == sceneId) ?? Scenes[^1];
        var (answer, failure) = await AskAsync(db, services, learner, scene, [], address, ct);
        if (answer is null)
        {
            return (null, failure);
        }

        var dialogue = new Dialogue { LearnerId = learner.Id, Scene = scene.Id, Title = Text.T("Talk.Scene." + scene.Id), Messages = JsonSerializer.Serialize(new[] { answer with { Correction = null } }, Json) };
        db.Dialogues.Add(dialogue);
        await db.SaveChangesAsync(ct);
        return (dialogue, null);
    }

    /// <summary>What the learner says, and the answer. Nothing is stored when the AI does not answer: the person can send it again.</summary>
    public static async Task<(IReadOnlyList<TalkMessage>? Added, AssistFailure? Failure)> SayAsync(AppDbContext db, IServiceProvider services, Dialogue dialogue, string? text, string? address, CancellationToken ct = default)
    {
        var said = WordAssistant.Cut(text, MaxMessage);
        if (said.Length == 0)
        {
            return (null, new AssistFailure(Text.T("Ai.Text.Required"), false));
        }

        var messages = Messages(dialogue).ToList();
        if (messages.Count >= MaxMessages)
        {
            return (null, new AssistFailure(Text.T("Talk.Full"), false));
        }

        var scene = Scenes.FirstOrDefault(s => s.Id == dialogue.Scene) ?? Scenes[^1];
        var mine = new TalkMessage("me", said);
        var (answer, failure) = await AskAsync(db, services, dialogue.Learner!, scene, [.. messages, mine], address, ct);
        if (answer is null)
        {
            return (null, failure);
        }

        mine = mine with { Correction = answer.Correction };
        answer = answer with { Correction = null };
        messages.AddRange([mine, answer]);
        dialogue.Messages = JsonSerializer.Serialize(messages, Json);
        await db.SaveChangesAsync(CancellationToken.None);
        return ([mine, answer], null);
    }

    public static async Task<bool> DeleteAsync(AppDbContext db, long userId, long id, CancellationToken ct = default)
    {
        if (await GetAsync(db, userId, id, ct) is not { } dialogue)
        {
            return false;
        }

        db.Dialogues.Remove(dialogue);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static async Task<(TalkMessage? Answer, AssistFailure? Failure)> AskAsync(AppDbContext db, IServiceProvider services, Learner learner, Scene scene, IReadOnlyList<TalkMessage> history, string? address, CancellationToken ct)
    {
        List<AiMessage> messages = [AiMessage.User($"Scene: {scene.Role}\nStart the conversation.")];
        foreach (var m in history.TakeLast(Remembered))
        {
            messages.Add(m.From == "me" ? AiMessage.User(m.Text) : AiMessage.Assistant(JsonSerializer.Serialize(new { reply = m.Text }, Json)));
        }

        var (result, failure) = await WordAssistant.RunAsync(db, services, learner, AiAction.Talk, messages, null, address, ct);
        return result is { } o ? (Read(o), null) : (null, failure);
    }

    /// <summary>The answer of the AI, every part cut to its size.</summary>
    public static TalkMessage Read(JsonElement o)
    {
        TalkCorrection? correction = null;
        if (o.TryGetProperty("correction", out var c) && c.ValueKind == JsonValueKind.Object && c.Text("better") is { Length: > 0 } better)
        {
            correction = new TalkCorrection(WordAssistant.Cut(better, 800), WordAssistant.Cut(c.Text("why"), 400));
        }

        List<TalkWord> words = [];
        if (o.TryGetProperty("words", out var w) && w.ValueKind == JsonValueKind.Array)
        {
            words = [.. w.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object).Select(x => new TalkWord(WordAssistant.Cut(x.Text("term"), 200), WordAssistant.Cut(x.Text("meaning"), 300)))
                .Where(x => x.Term.Length > 0 && x.Meaning.Length > 0).Take(3)];
        }

        List<string> ideas = [];
        if (o.TryGetProperty("ideas", out var i) && i.ValueKind == JsonValueKind.Array)
        {
            ideas = [.. i.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => WordAssistant.Cut(x.GetString(), 200)).Where(x => x.Length > 0).Take(3)];
        }

        return new TalkMessage("ai", WordAssistant.Cut(o.Text("reply"), 1200), WordAssistant.Cut(o.Text("replyMeaning"), 1200), correction, words, ideas);
    }
}
