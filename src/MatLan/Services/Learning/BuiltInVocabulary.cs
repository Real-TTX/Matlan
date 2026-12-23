using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MatLan.Data;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Learning;

/// <summary>A built-in topic: its id, its level, its icon, its name in every built-in language and its words.</summary>
public sealed record Topic(string Id, string Level, string Icon, int Position, IReadOnlyDictionary<string, string> Names, IReadOnlyList<TopicWord> Words);

/// <summary>A built-in word: the word and one sentence in every built-in language.</summary>
public sealed record TopicWord(string Key, string PartOfSpeech, IReadOnlyDictionary<string, string> Terms, IReadOnlyDictionary<string, string> Examples);

/// <summary>
/// The vocabulary that comes with the app (<c>Resources/Vocabulary</c>, rules in <c>tools/VOCABULARY.md</c>). A language pair gets its lists in the database when the first
/// person learns it (<see cref="EnsureAsync"/>); after an update of the app the lists of all pairs in use are brought up to date (<see cref="RefreshAsync"/>), the progress
/// stays because a word keeps its key.
/// </summary>
public static class BuiltInVocabulary
{
    private static readonly Lazy<IReadOnlyList<Topic>> Loaded = new(Load);
    private static readonly Lazy<string> Fingerprint = new(ComputeHash);

    public static IReadOnlyList<Topic> Topics => Loaded.Value;

    /// <summary>Changes with every change of the vocabulary.</summary>
    public static string Hash => Fingerprint.Value;

    /// <summary>Makes sure the lists of a pair exist, and answers their ids in order. Nothing for a pair without a built-in vocabulary.</summary>
    public static async Task<IReadOnlyList<long>> EnsureAsync(AppDbContext db, string language, string native, CancellationToken ct = default)
    {
        if (!LearnLanguages.HasVocabulary(language, native))
        {
            return [];
        }

        if (await db.Decks.CountAsync(d => d.TopicId != null && d.Language == language && d.NativeLanguage == native, ct) < Topics.Count)
        {
            await SyncAsync(db, language, native, ct);
        }

        return await db.Decks.Where(d => d.TopicId != null && d.Language == language && d.NativeLanguage == native).OrderBy(d => d.Position).Select(d => d.Id).ToListAsync(ct);
    }

    /// <summary>At start-up: another vocabulary than the database holds → all pairs in use are brought up to date. True when something was done.</summary>
    public static async Task<bool> RefreshAsync(AppDbContext db, CancellationToken ct = default)
    {
        var settings = await db.SystemSettings.FirstOrDefaultAsync(s => s.Id == 1, ct);
        if (settings is null || settings.VocabularyHash == Hash)
        {
            return false;
        }

        var pairs = await db.Decks.Where(d => d.TopicId != null).Select(d => new { d.Language, d.NativeLanguage }).Distinct().ToListAsync(ct);
        foreach (var pair in pairs)
        {
            await SyncAsync(db, pair.Language, pair.NativeLanguage, ct);
        }

        settings.VocabularyHash = Hash;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static async Task SyncAsync(AppDbContext db, string language, string native, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // two people may start the same pair at the same moment: one after the other
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext({"matlan-vocabulary-" + language + "-" + native}))", ct);
        var decks = await db.Decks.IgnoreQueryFilters().Where(d => d.TopicId != null && d.Language == language && d.NativeLanguage == native).ToDictionaryAsync(d => d.TopicId!, ct);
        foreach (var topic in Topics)
        {
            if (!decks.TryGetValue(topic.Id, out var deck))
            {
                deck = new Deck { TopicId = topic.Id, Language = language, NativeLanguage = native };
                db.Decks.Add(deck);
            }

            deck.Name = topic.Names[native];
            deck.Description = topic.Names[language];
            deck.Level = topic.Level;
            deck.Icon = topic.Icon;
            deck.Position = topic.Position;
            await db.SaveChangesAsync(ct);

            var words = await db.Words.IgnoreQueryFilters().Where(w => w.DeckId == deck.Id && w.Key != null).ToDictionaryAsync(w => w.Key!, ct);
            var position = 0;
            foreach (var item in topic.Words)
            {
                if (!words.Remove(item.Key, out var word))
                {
                    word = new Word { DeckId = deck.Id, Key = item.Key };
                    db.Words.Add(word);
                }

                word.Term = item.Terms[language];
                word.Meaning = item.Terms[native];
                word.PartOfSpeech = item.PartOfSpeech;
                word.Example = item.Examples[language];
                word.ExampleMeaning = item.Examples[native].Replace("*", string.Empty, StringComparison.Ordinal);
                word.Position = ++position;
                if (word.UpdateState == SoftEntity.Deleted)
                {
                    word.UpdateState = SoftEntity.Updated;
                }
            }

            // words the vocabulary no longer has
            db.Words.RemoveRange(words.Values.Where(w => w.UpdateState != SoftEntity.Deleted));
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Resources", "Vocabulary");

    private static IReadOnlyList<Topic> Load()
    {
        using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "topics.json")));
        var list = new List<Topic>();
        foreach (var t in index.RootElement.EnumerateArray())
        {
            var id = t.GetProperty("id").GetString()!;
            var names = LearnLanguages.BuiltIn.ToDictionary(l => l, l => t.GetProperty(l).GetString()!);
            list.Add(new Topic(id, t.GetProperty("level").GetString()!, t.GetProperty("icon").GetString()!, list.Count + 1, names, ReadWords(Path.Combine(Folder, id + ".tsv"))));
        }

        return list;
    }

    private static List<TopicWord> ReadWords(string file)
    {
        var lines = File.ReadAllLines(file).Where(l => l.Length > 0).ToList();
        var columns = lines[0].TrimStart('\uFEFF').Split('\t');
        var words = new List<TopicWord>();
        foreach (var line in lines.Skip(1))
        {
            var cells = line.Split('\t');
            string Cell(string name) => cells[Array.IndexOf(columns, name)];
            words.Add(new TopicWord(Cell("key"), Cell("pos"), LearnLanguages.BuiltIn.ToDictionary(l => l, Cell), LearnLanguages.BuiltIn.ToDictionary(l => l, l => Cell(l + "_ex"))));
        }

        return words;
    }

    private static string ComputeHash()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in Directory.GetFiles(Folder).OrderBy(f => f, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(Path.GetFileName(file)));
            hash.AppendData(File.ReadAllBytes(file));
        }

        return Convert.ToHexString(hash.GetHashAndReset())[..32];
    }
}
