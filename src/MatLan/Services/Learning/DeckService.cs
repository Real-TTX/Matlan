using System.Text;
using MatLan.Data;
using MatLan.Localization;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Learning;

/// <summary>A list with the progress of the learner in it.</summary>
public sealed record DeckRow(long Id, string Name, string Description, string Icon, string Level, bool BuiltIn, bool IsActive, int Words, int Started, int Strong, int Due, bool ShareOn, DateTime UpdateDate, int Order)
{
    public int Percent => Words == 0 ? 0 : (int)Math.Round(100.0 * Started / Words);

    public bool Finished => Words > 0 && Started >= Words;
}

/// <summary>A word with what the learner knows about it.</summary>
public sealed record WordRow(long Id, long DeckId, string DeckName, bool BuiltIn, string Term, string Meaning, string Example, string ExampleMeaning, string Note, Strength Strength, DateTime? DueDate, int Lapses, bool Favorite, bool Known);

public sealed record WordPage(IReadOnlyList<WordRow> Rows, int Total, int Matching);

/// <summary>The fields of a word as a form, an import or the AI gives them.</summary>
public sealed record WordInput(string Term, string Meaning, string Example = "", string ExampleMeaning = "", string Note = "", string PartOfSpeech = "");

public enum WordFilter
{
    All,
    Learning,
    Due,
    Hard,
    Favorites,
    Known,
    New,
}

/// <summary>The lists: the built-in topics (the same for everybody, read-only) and the lists of a person, their words, the import and the link.</summary>
public static class DeckService
{
    public const int MaxWords = 2000;
    public const int MaxDecks = 300;

    /// <summary>The lists a learner may read: the built-in ones of the pair and the own ones in the language.</summary>
    public static IQueryable<Deck> Readable(AppDbContext db, Learner learner)
        => db.Decks.Where(d => (d.TopicId != null && d.Language == learner.Language && d.NativeLanguage == learner.NativeLanguage) || (d.OwnerId == learner.UserId && d.Language == learner.Language));

    // ---- lists ------------------------------------------------------------------------------------------------------------------

    public static async Task<IReadOnlyList<DeckRow>> TopicsAsync(AppDbContext db, Learner learner, CancellationToken ct = default)
        => await RowsAsync(db, learner, Readable(db, learner).Where(d => d.TopicId != null).OrderBy(d => d.Position), ct);

    public static async Task<IReadOnlyList<DeckRow>> OwnAsync(AppDbContext db, Learner learner, CancellationToken ct = default)
        => await RowsAsync(db, learner, Readable(db, learner).Where(d => d.OwnerId != null).OrderByDescending(d => d.UpdateDate), ct);

    public static async Task<DeckRow?> RowAsync(AppDbContext db, Learner learner, long id, CancellationToken ct = default)
        => (await RowsAsync(db, learner, Readable(db, learner).Where(d => d.Id == id), ct)).FirstOrDefault();

    private static async Task<IReadOnlyList<DeckRow>> RowsAsync(AppDbContext db, Learner learner, IQueryable<Deck> decks, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var list = await decks.AsNoTracking().Select(d => new
        {
            d.Id, d.Name, d.Description, d.Icon, d.Level, d.TopicId, d.ShareOn, d.UpdateDate,
            Active = db.LearnerDecks.Where(l => l.LearnerId == learner.Id && l.DeckId == d.Id).Select(l => (bool?)l.IsActive).FirstOrDefault(),
            Order = db.LearnerDecks.Where(l => l.LearnerId == learner.Id && l.DeckId == d.Id).Select(l => (int?)l.Position).FirstOrDefault(),
            Words = d.Words.Count(),
        }).ToListAsync(ct);
        var ids = list.Select(d => d.Id).ToList();
        var progress = await db.Cards.Where(c => c.LearnerId == learner.Id && ids.Contains(c.Word!.DeckId) && c.Word.UpdateState != SoftEntity.Deleted).GroupBy(c => c.Word!.DeckId)
            .Select(g => new
            {
                g.Key,
                Started = g.Count(c => c.Stability > 0 || c.IsKnown),
                Strong = g.Count(c => c.Stability >= Strengths.StrongDays || c.IsKnown),
                Due = g.Count(c => !c.IsKnown && c.DueDate != null && c.DueDate <= now),
            }).ToDictionaryAsync(g => g.Key, ct);
        return [.. list.Select(d =>
        {
            var p = progress.GetValueOrDefault(d.Id);
            return new DeckRow(d.Id, d.Name, d.Description, d.Icon, d.Level, d.TopicId is not null, d.Active ?? false, d.Words, p?.Started ?? 0, p?.Strong ?? 0, p?.Due ?? 0, d.ShareOn, d.UpdateDate, d.Order ?? int.MaxValue);
        })];
    }

    /// <summary>The lists that give the next new words, the first one first.</summary>
    public static async Task<IReadOnlyList<DeckRow>> NextAsync(AppDbContext db, Learner learner, int count, CancellationToken ct = default)
        => [.. (await RowsAsync(db, learner, Readable(db, learner).Where(d => db.LearnerDecks.Any(l => l.LearnerId == learner.Id && l.DeckId == d.Id && l.IsActive)), ct))
            .Where(d => d.Words > 0 && !d.Finished).OrderBy(d => d.Order).Take(count)];

    /// <summary>An own list (tracked), or null.</summary>
    public static async Task<Deck?> OwnedAsync(AppDbContext db, long userId, long id, CancellationToken ct = default)
        => await db.Decks.FirstOrDefaultAsync(d => d.Id == id && d.OwnerId == userId, ct);

    /// <summary>Creates or renames an own list. A new one is learned at once, before the built-in topics.</summary>
    public static async Task<Outcome<Deck>> SaveAsync(AppDbContext db, Learner learner, long? id, string name, string description, CancellationToken ct = default)
    {
        name = Clean(name, 120);
        if (name.Length == 0)
        {
            return Outcome<Deck>.Fail(Text.T("Decks.Name.Required"), "Name");
        }

        Deck? deck;
        if (id is { } existing)
        {
            deck = await OwnedAsync(db, learner.UserId, existing, ct);
            if (deck is null)
            {
                return Outcome<Deck>.Denied();
            }
        }
        else
        {
            if (await db.Decks.CountAsync(d => d.OwnerId == learner.UserId, ct) >= MaxDecks)
            {
                return Outcome<Deck>.Fail(Text.T("Decks.Limit", MaxDecks));
            }

            deck = new Deck { OwnerId = learner.UserId, Language = learner.Language, NativeLanguage = learner.NativeLanguage };
            db.Decks.Add(deck);
        }

        deck.Name = name;
        deck.Description = Clean(description, 500);
        await db.SaveChangesAsync(ct);
        if (id is null)
        {
            await ActivateAsync(db, learner, deck.Id, true, ct);
        }

        return Outcome<Deck>.Success(deck);
    }

    public static async Task<bool> DeleteAsync(AppDbContext db, long userId, long id, CancellationToken ct = default)
    {
        if (await OwnedAsync(db, userId, id, ct) is not { } deck)
        {
            return false;
        }

        db.Decks.Remove(deck);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Whether new words are taken from a list. A list switched on goes to the front.</summary>
    public static async Task<bool> ActivateAsync(AppDbContext db, Learner learner, long deckId, bool active, CancellationToken ct = default)
    {
        var deck = await Readable(db, learner).AsNoTracking().FirstOrDefaultAsync(d => d.Id == deckId, ct);
        if (deck is null)
        {
            return false;
        }

        var entry = await db.LearnerDecks.FirstOrDefaultAsync(l => l.LearnerId == learner.Id && l.DeckId == deckId, ct);
        if (entry is null)
        {
            entry = new LearnerDeck { LearnerId = learner.Id, DeckId = deckId, IsActive = false };
            db.LearnerDecks.Add(entry);
        }

        if (active && !entry.IsActive)
        {
            entry.Position = Math.Min(0, await db.LearnerDecks.Where(l => l.LearnerId == learner.Id).MinAsync(l => (int?)l.Position, ct) ?? 0) - 1;
        }

        entry.IsActive = active;
        await db.SaveChangesAsync(ct);
        return true;
    }

    // ---- words --------------------------------------------------------------------------------------------------------------------

    /// <summary>The words of one list, or of all lists the learner may read (<paramref name="deckId"/> null).</summary>
    public static async Task<WordPage> WordsAsync(AppDbContext db, Learner learner, long? deckId, string? search, WordFilter filter, string sort, bool descending, int page, int pageSize, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var decks = Readable(db, learner).Where(d => deckId == null || d.Id == deckId);
        var all = from w in db.Words.AsNoTracking()
                  join d in decks on w.DeckId equals d.Id
                  join c in db.Cards.Where(c => c.LearnerId == learner.Id) on w.Id equals c.WordId into cards
                  from c in cards.DefaultIfEmpty()
                  select new { w, d, c };
        var total = await all.CountAsync(ct);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
            all = all.Where(x => EF.Functions.ILike(x.w.Term, pattern) || EF.Functions.ILike(x.w.Meaning, pattern) || EF.Functions.ILike(x.w.Note, pattern));
        }

        all = filter switch
        {
            WordFilter.Learning => all.Where(x => x.c != null && x.c.Stability > 0 && !x.c.IsKnown),
            WordFilter.Due => all.Where(x => x.c != null && !x.c.IsKnown && x.c.DueDate != null && x.c.DueDate <= now),
            WordFilter.Hard => all.Where(x => x.c != null && !x.c.IsKnown && x.c.Lapses > 0),
            WordFilter.Favorites => all.Where(x => x.c != null && x.c.IsFavorite),
            WordFilter.Known => all.Where(x => x.c != null && x.c.IsKnown),
            WordFilter.New => all.Where(x => x.c == null || (x.c.Stability <= 0 && !x.c.IsKnown)),
            _ => all,
        };
        var matching = await all.CountAsync(ct);
        all = (sort, descending) switch
        {
            ("term", false) => all.OrderBy(x => x.w.Term).ThenBy(x => x.w.Id),
            ("term", true) => all.OrderByDescending(x => x.w.Term).ThenBy(x => x.w.Id),
            ("meaning", false) => all.OrderBy(x => x.w.Meaning).ThenBy(x => x.w.Id),
            ("meaning", true) => all.OrderByDescending(x => x.w.Meaning).ThenBy(x => x.w.Id),
            ("strength", false) => all.OrderBy(x => x.c == null ? 0 : x.c.Stability).ThenBy(x => x.w.Id),
            ("strength", true) => all.OrderByDescending(x => x.c == null ? 0 : x.c.Stability).ThenBy(x => x.w.Id),
            (_, true) => all.OrderByDescending(x => x.d.OwnerId == null).ThenByDescending(x => x.d.Position).ThenByDescending(x => x.w.Position).ThenBy(x => x.w.Id),
            _ => all.OrderBy(x => x.d.OwnerId == null).ThenBy(x => x.d.Position).ThenBy(x => x.w.Position).ThenBy(x => x.w.Id),
        };
        var rows = await all.Skip((page - 1) * pageSize).Take(pageSize).Select(x => new
        {
            x.w.Id, x.w.DeckId, DeckName = x.d.Name, BuiltIn = x.d.TopicId != null, x.w.Term, x.w.Meaning, x.w.Example, x.w.ExampleMeaning, x.w.Note,
            Stability = x.c == null ? 0 : x.c.Stability, Due = x.c == null ? null : x.c.DueDate, Lapses = x.c == null ? 0 : x.c.Lapses,
            Favorite = x.c != null && x.c.IsFavorite, Known = x.c != null && x.c.IsKnown,
        }).ToListAsync(ct);
        return new WordPage([.. rows.Select(r => new WordRow(r.Id, r.DeckId, r.DeckName, r.BuiltIn, r.Term, r.Meaning, r.Example, r.ExampleMeaning, r.Note, Strengths.Of(r.Stability), r.Due, r.Lapses, r.Favorite, r.Known))],
            total, matching);
    }

    /// <summary>A word the learner may read, or null.</summary>
    public static async Task<Word?> WordAsync(AppDbContext db, Learner learner, long wordId, CancellationToken ct = default)
        => await db.Words.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wordId && Readable(db, learner).Any(d => d.Id == w.DeckId), ct);

    /// <summary>A word the learner may read, with its list and what is known about it; null when there is none.</summary>
    public static async Task<(Word Word, Deck Deck, Card? Card)?> DetailAsync(AppDbContext db, Learner learner, long wordId, CancellationToken ct = default)
    {
        if (await WordAsync(db, learner, wordId, ct) is not { } word)
        {
            return null;
        }

        var deck = await db.Decks.AsNoTracking().FirstAsync(d => d.Id == word.DeckId, ct);
        return (word, deck, await db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.LearnerId == learner.Id && c.WordId == wordId, ct));
    }

    /// <summary>Keeps one word in the own list of that name (made when there is none): the words of a conversation.</summary>
    public static async Task<Outcome<int>> KeepAsync(AppDbContext db, Learner learner, string listName, WordInput input, CancellationToken ct = default)
    {
        var deckId = await db.Decks.Where(d => d.OwnerId == learner.UserId && d.Language == learner.Language && d.Name == listName).Select(d => (long?)d.Id).FirstOrDefaultAsync(ct);
        if (deckId is null)
        {
            var created = await SaveAsync(db, learner, null, listName, string.Empty, ct);
            if (!created.Ok)
            {
                return Outcome<int>.Fail(created.Error!);
            }

            deckId = created.Value!.Id;
        }

        return await AddWordsAsync(db, learner.UserId, deckId.Value, [input], ct);
    }

    /// <summary>A word of an own list (tracked), or null.</summary>
    public static async Task<Word?> OwnedWordAsync(AppDbContext db, long userId, long wordId, CancellationToken ct = default)
        => await db.Words.Include(w => w.Deck).FirstOrDefaultAsync(w => w.Id == wordId && w.Deck!.OwnerId == userId, ct);

    public static async Task<Outcome<Word>> SaveWordAsync(AppDbContext db, long userId, long deckId, long? wordId, WordInput input, CancellationToken ct = default)
    {
        if (await OwnedAsync(db, userId, deckId, ct) is not { } deck)
        {
            return Outcome<Word>.Denied();
        }

        var clean = Clean(input);
        if (clean.Term.Length == 0)
        {
            return Outcome<Word>.Fail(Text.T("Words.Term.Required"), "Term");
        }

        if (clean.Meaning.Length == 0)
        {
            return Outcome<Word>.Fail(Text.T("Words.Meaning.Required"), "Meaning");
        }

        Word word;
        if (wordId is { } id)
        {
            if (await db.Words.FirstOrDefaultAsync(w => w.Id == id && w.DeckId == deckId, ct) is not { } existing)
            {
                return Outcome<Word>.Denied();
            }

            word = existing;
        }
        else
        {
            if (await db.Words.CountAsync(w => w.DeckId == deckId, ct) >= MaxWords)
            {
                return Outcome<Word>.Fail(Text.T("Words.Limit", MaxWords));
            }

            word = new Word { DeckId = deckId, Position = (await db.Words.Where(w => w.DeckId == deckId).MaxAsync(w => (int?)w.Position, ct) ?? 0) + 1 };
            db.Words.Add(word);
        }

        Apply(word, clean);
        deck.UpdateDate = DateTime.UtcNow;
        db.Entry(deck).State = EntityState.Modified;
        await db.SaveChangesAsync(ct);
        return Outcome<Word>.Success(word);
    }

    /// <summary>Adds many words at once; a word the list already has (the same term) is left out. Answers how many came in.</summary>
    public static async Task<Outcome<int>> AddWordsAsync(AppDbContext db, long userId, long deckId, IReadOnlyList<WordInput> inputs, CancellationToken ct = default)
    {
        if (await OwnedAsync(db, userId, deckId, ct) is not { } deck)
        {
            return Outcome<int>.Denied();
        }

        var have = (await db.Words.Where(w => w.DeckId == deckId).Select(w => w.Term).ToListAsync(ct)).Select(t => t.ToLowerInvariant()).ToHashSet();
        var room = MaxWords - have.Count;
        var position = await db.Words.Where(w => w.DeckId == deckId).MaxAsync(w => (int?)w.Position, ct) ?? 0;
        var added = 0;
        foreach (var input in inputs.Select(Clean).Where(i => i.Term.Length > 0 && i.Meaning.Length > 0))
        {
            if (added >= room || !have.Add(input.Term.ToLowerInvariant()))
            {
                continue;
            }

            var word = new Word { DeckId = deckId, Position = ++position };
            Apply(word, input);
            db.Words.Add(word);
            added++;
        }

        if (added > 0)
        {
            db.Entry(deck).State = EntityState.Modified;
        }

        await db.SaveChangesAsync(ct);
        return Outcome<int>.Success(added);
    }

    public static async Task<long?> DeleteWordAsync(AppDbContext db, long userId, long wordId, CancellationToken ct = default)
    {
        if (await OwnedWordAsync(db, userId, wordId, ct) is not { } word)
        {
            return null;
        }

        db.Words.Remove(word);
        await db.SaveChangesAsync(ct);
        return word.DeckId;
    }

    // ---- a pasted or uploaded list ----------------------------------------------------------------------------------------------------

    /// <summary>
    /// Reads a list as people have it: one word per line, the parts divided by a tab, a semicolon, " = ", " – " or " - " (also what Excel, Quizlet and Anki export);
    /// word, meaning and, when there are more parts, a sentence and its translation.
    /// </summary>
    public static IReadOnlyList<WordInput> Parse(string? text)
    {
        var lines = (text ?? string.Empty).TrimStart('\uFEFF').Split('\n').Select(l => l.Trim('\r', ' ')).Where(l => l.Length > 0 && !l.StartsWith('#')).Take(MaxWords).ToList();
        string[] separators = ["\t", ";", " = ", " – ", " — ", " - ", ": ", ","];

        // the separator most lines have; a line without it (notes typed by hand mix them) takes the first one it has, only a comma alone does not count
        var common = separators.FirstOrDefault(s => lines.Count(l => l.Contains(s, StringComparison.Ordinal)) * 2 > lines.Count);
        var list = new List<WordInput>();
        foreach (var line in lines)
        {
            var separator = common is not null && line.Contains(common, StringComparison.Ordinal) ? common : separators[..^1].FirstOrDefault(s => line.Contains(s, StringComparison.Ordinal));
            if (separator is null)
            {
                continue;
            }

            var parts = separator is ";" or "," ? Csv(line, separator[0]) : [.. line.Split(separator).Select(p => p.Trim())];
            if (parts.Count >= 2 && parts[0].Length > 0 && parts[1].Length > 0)
            {
                list.Add(Clean(new WordInput(parts[0], parts[1], parts.ElementAtOrDefault(2) ?? string.Empty, parts.ElementAtOrDefault(3) ?? string.Empty)));
            }
        }

        return list;
    }

    private static List<string> Csv(string line, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (c == separator && !quoted)
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        parts.Add(current.ToString().Trim());
        return parts;
    }

    /// <summary>A list as a CSV file (semicolon, UTF-8 with BOM: Excel opens it as it is).</summary>
    public static async Task<(string Name, byte[] Content)?> ExportAsync(AppDbContext db, Learner learner, long deckId, CancellationToken ct = default)
    {
        if (await Readable(db, learner).AsNoTracking().FirstOrDefaultAsync(d => d.Id == deckId, ct) is not { } deck)
        {
            return null;
        }

        var words = await db.Words.AsNoTracking().Where(w => w.DeckId == deckId).OrderBy(w => w.Position).ToListAsync(ct);
        static string Cell(string value)
        {
            // a cell that starts like a formula must stay a text in a spreadsheet
            var safe = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' ? "'" + value : value;
            return safe.IndexOfAny([';', '"', '\n']) >= 0 ? $"\"{safe.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : safe;
        }

        var sb = new StringBuilder();
        foreach (var w in words)
        {
            sb.Append(string.Join(';', new[] { w.Term, w.Meaning, w.Example.Replace("*", string.Empty, StringComparison.Ordinal), w.ExampleMeaning }.Select(Cell))).Append("\r\n");
        }

        return (deck.Name, [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())]);
    }

    // ---- the link ---------------------------------------------------------------------------------------------------------------------

    public static async Task<Deck?> ShareAsync(AppDbContext db, long userId, long deckId, bool on, bool newLink, CancellationToken ct = default)
    {
        if (await OwnedAsync(db, userId, deckId, ct) is not { } deck)
        {
            return null;
        }

        deck.ShareOn = on;
        if (newLink)
        {
            deck.Token = Guid.NewGuid();
        }

        await db.SaveChangesAsync(ct);
        return deck;
    }

    /// <summary>The list behind a link, with its words; null when the link is off.</summary>
    public static async Task<Deck?> SharedAsync(AppDbContext db, Guid token, CancellationToken ct = default)
        => await db.Decks.AsNoTracking().Include(d => d.Owner).Include(d => d.Words.OrderBy(w => w.Position)).FirstOrDefaultAsync(d => d.Token == token && d.ShareOn && d.OwnerId != null, ct);

    /// <summary>Takes a shared list over: a copy of the own, in the language of the list (which is started when the person does not learn it yet).</summary>
    public static async Task<Outcome<long>> CopyAsync(AppDbContext db, long userId, Guid token, CancellationToken ct = default)
    {
        if (await SharedAsync(db, token, ct) is not { } source)
        {
            return Outcome<long>.Denied();
        }

        var started = await LearnerService.StartAsync(db, userId, source.Language, source.NativeLanguage, "A1", 20, ct);
        if (!started.Ok)
        {
            return Outcome<long>.Fail(started.Error!);
        }

        var saved = await SaveAsync(db, started.Value!, null, source.Name, source.Description, ct);
        if (!saved.Ok)
        {
            return Outcome<long>.Fail(saved.Error!);
        }

        await AddWordsAsync(db, userId, saved.Value!.Id, [.. source.Words.Select(w => new WordInput(w.Term, w.Meaning, w.Example, w.ExampleMeaning, w.Note, w.PartOfSpeech))], ct);
        return Outcome<long>.Success(saved.Value.Id);
    }

    // ---- helpers -------------------------------------------------------------------------------------------------------------------------

    private static readonly HashSet<string> PartsOfSpeech = ["noun", "verb", "adj", "adv", "num", "phrase", "word"];

    private static void Apply(Word word, WordInput input)
    {
        word.Term = input.Term;
        word.Meaning = input.Meaning;
        word.Example = MarkTerm(input.Example, input.Term);
        word.ExampleMeaning = input.ExampleMeaning.Replace("*", string.Empty, StringComparison.Ordinal);
        word.Note = input.Note;
        word.PartOfSpeech = PartsOfSpeech.Contains(input.PartOfSpeech) ? input.PartOfSpeech : string.Empty;
    }

    private static WordInput Clean(WordInput i)
        => new(Clean(i.Term, 200), Clean(i.Meaning, 300), Clean(i.Example, 400), Clean(i.ExampleMeaning, 400), Clean(i.Note, 1000), (i.PartOfSpeech ?? string.Empty).Trim().ToLowerInvariant());

    private static string Clean(string? text, int max)
    {
        var t = string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length > max ? t[..max].TrimEnd() : t;
    }

    /// <summary>Marks the word in its sentence (<c>*…*</c>) when nobody did: only where it stands exactly as in the list; otherwise the sentence has no gap exercise.</summary>
    public static string MarkTerm(string example, string term)
    {
        if (example.Length == 0 || example.Count(c => c == '*') == 2)
        {
            return example;
        }

        example = example.Replace("*", string.Empty, StringComparison.Ordinal);
        foreach (var candidate in new[] { term.Split(" / ")[0], Terms.Bare(term) })
        {
            var at = candidate.Length == 0 ? -1 : example.IndexOf(candidate, StringComparison.CurrentCultureIgnoreCase);
            var end = at + candidate.Length;
            if (at >= 0 && (at == 0 || !char.IsLetter(example[at - 1])) && (end >= example.Length || !char.IsLetter(example[end])))
            {
                return $"{example[..at]}*{example[at..end]}*{example[end..]}";
            }
        }

        return example;
    }
}

/// <summary>A term as it is written in a list ("la casa", "to go", "l'eau (f)").</summary>
public static class Terms
{
    private static readonly string[] Lead =
        ["der ", "die ", "das ", "sich ", "to ", "the ", "el ", "la ", "los ", "las ", "le ", "les ", "l'", "l’", "il ", "lo ", "i ", "gli ", "se ", "s'", "s’", "un ", "una ", "une ", "uno ", "ein ", "eine ", "a ", "an "];

    /// <summary>The first form without its article, "to" or a bracket behind it.</summary>
    public static string Bare(string term)
    {
        var t = term.Split(" / ")[0];
        var bracket = t.IndexOf(" (", StringComparison.Ordinal);
        t = bracket > 0 ? t[..bracket] : t;
        var lead = Lead.FirstOrDefault(l => t.StartsWith(l, StringComparison.OrdinalIgnoreCase) && t.Length > l.Length);
        return lead is null ? t : t[lead.Length..];
    }
}
