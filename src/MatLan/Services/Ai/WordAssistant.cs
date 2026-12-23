using System.Text.Json;
using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;

namespace MatLan.Services.Ai;

/// <summary>Words the AI proposes: a name for the list and the words. Nothing is stored; the person chooses first.</summary>
public sealed record WordProposal(string Title, IReadOnlyList<WordInput> Words);

public sealed record WordExplanation(string Text, string Hook);

/// <summary>An answer of the AI that did not come, with the reason for the person and whether a limit was the cause.</summary>
public sealed record AssistFailure(string Message, bool Limit);

/// <summary>
/// The help of the AI with words: fill in one word, find words in a photo, in a text or for a topic, explain a word. The model sees the language, the level and what the person
/// gave it, never a name. Its answer is cut to the size of a word (<see cref="Read"/>) and goes back as a proposal.
/// </summary>
public static class WordAssistant
{
    public const int MaxText = 8000;
    public const int MaxImageBytes = 12 * 1024 * 1024;
    public const int MaxWords = 120;

    public static Task<(WordProposal? Result, AssistFailure? Failure)> CompleteAsync(AppDbContext db, IServiceProvider services, Learner learner, string? word, string? address, CancellationToken ct = default)
        => WordsAsync(db, services, learner, AiAction.Complete, word, 200, null, address, ct);

    public static Task<(WordProposal? Result, AssistFailure? Failure)> FromTextAsync(AppDbContext db, IServiceProvider services, Learner learner, string? text, string? address, CancellationToken ct = default)
        => WordsAsync(db, services, learner, AiAction.FromText, text, MaxText, null, address, ct);

    public static Task<(WordProposal? Result, AssistFailure? Failure)> FromTopicAsync(AppDbContext db, IServiceProvider services, Learner learner, string? topic, string? address, CancellationToken ct = default)
        => WordsAsync(db, services, learner, AiAction.FromTopic, topic, 300, null, address, ct);

    public static async Task<(WordProposal? Result, AssistFailure? Failure)> FromImageAsync(AppDbContext db, IServiceProvider services, Learner learner, byte[] bytes, string? address, CancellationToken ct = default)
    {
        if (bytes.Length > MaxImageBytes || MediaType(bytes) is not { } type)
        {
            return (null, new AssistFailure(Text.T("Ai.Image.Invalid"), false));
        }

        var picture = new AiAttachment { Kind = "image", MediaType = type, Name = "photo", Data = Convert.ToBase64String(bytes) };
        return await WordsAsync(db, services, learner, AiAction.FromImage, "The photo is attached.", 300, picture, address, ct);
    }

    public static async Task<(WordExplanation? Result, AssistFailure? Failure)> ExplainAsync(AppDbContext db, IServiceProvider services, Learner learner, Word word, string? address, CancellationToken ct = default)
    {
        var (result, failure) = await RunAsync(db, services, learner, AiAction.Explain, [AiMessage.User($"Word: {word.Term}\nMeaning: {word.Meaning}")], null, address, ct);
        if (result is not { } o)
        {
            return (null, failure);
        }

        return (new WordExplanation(Cut(o.Text("explanation"), 900), Cut(o.Text("hook"), 300)), null);
    }

    private static async Task<(WordProposal? Result, AssistFailure? Failure)> WordsAsync(AppDbContext db, IServiceProvider services, Learner learner, AiAction action, string? input, int max,
        AiAttachment? picture, string? address, CancellationToken ct)
    {
        var text = (input ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return (null, new AssistFailure(Text.T("Ai.Text.Required"), false));
        }

        var message = AiMessage.User(text.Length > max ? text[..max] : text);
        if (picture is not null)
        {
            message.Attachments.Add(picture);
        }

        var (result, failure) = await RunAsync(db, services, learner, action, [message], picture, address, ct);
        if (result is not { } o)
        {
            return (null, failure);
        }

        var proposal = Read(o);
        return proposal.Words.Count == 0 ? (null, new AssistFailure(Text.T("Ai.Words.None"), false)) : (proposal, null);
    }

    /// <summary>One call with the instruction of the action in front.</summary>
    internal static async Task<(JsonElement? Result, AssistFailure? Failure)> RunAsync(AppDbContext db, IServiceProvider services, Learner learner, AiAction action, IReadOnlyList<AiMessage> messages,
        AiAttachment? picture, string? address, CancellationToken ct)
    {
        var settings = await AiSettings.LoadAsync(db, ct);
        var op = services.GetRequiredService<IConfiguration>()[AiInstructions.OperatorVariable];
        var system = AiMessage.System(AiInstructions.System(settings, op, action, LanguagePair.Of(learner)));
        var outcome = await AiService.RunAsync(db, services, new AiService.Call(action, [system, .. messages], AiInstructions.RequiredField(action), learner.UserId, address, null, NeedsAttachments: picture is not null), ct);
        return outcome.Ok ? (outcome.Result, null) : (null, new AssistFailure(outcome.Error ?? Text.T("Ai.NoAnswer"), outcome.Code == AiService.Codes.Limit));
    }

    /// <summary>The words of an answer, each cut to the length of its field; what has no term or no meaning is left out.</summary>
    public static WordProposal Read(JsonElement answer)
    {
        var words = new List<WordInput>();
        if (answer.TryGetProperty("words", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var w in list.EnumerateArray().Where(w => w.ValueKind == JsonValueKind.Object).Take(MaxWords))
            {
                var word = new WordInput(Cut(w.Text("term"), 200), Cut(w.Text("meaning"), 300), Cut(w.Text("example"), 400), Cut(w.Text("exampleMeaning"), 400), string.Empty, Cut(w.Text("pos"), 10));
                if (word.Term.Length > 0 && word.Meaning.Length > 0)
                {
                    words.Add(word with { Example = DeckService.MarkTerm(word.Example, word.Term) });
                }
            }
        }

        return new WordProposal(Cut(answer.Text("title"), 120), words);
    }

    internal static string Cut(string? text, int max)
    {
        var t = (text ?? string.Empty).Trim();
        return t.Length > max ? t[..max] : t;
    }

    /// <summary>The type of a picture by its first bytes (never by its name); null for anything else.</summary>
    public static string? MediaType(ReadOnlySpan<byte> b) => b switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };
}
