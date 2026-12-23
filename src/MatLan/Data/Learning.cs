namespace MatLan.Data;

/// <summary>A person learning one language: from which language, how much a day, how the words are asked. One per person and language.</summary>
public sealed class Learner : Entity
{
    public long UserId { get; set; }

    public User? User { get; set; }

    /// <summary>The language being learned (<c>es</c>), a code of <c>Services.Learning.LearnLanguages</c>.</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>The language the meanings are shown in (<c>de</c>). Fixed: the lists and the progress belong to the pair.</summary>
    public string NativeLanguage { get; set; } = string.Empty;

    /// <summary>The level the person started at: A1, A2 or B1.</summary>
    public string Level { get; set; } = "A1";

    /// <summary>How many words a day the person wants to do (new ones and repetitions together).</summary>
    public int DailyGoal { get; set; } = 20;

    /// <summary>How the words are asked: all kinds of exercises, or flash cards only.</summary>
    public PracticeMode Mode { get; set; } = PracticeMode.Mixed;

    /// <summary>Words are read aloud, and some exercises are for listening only.</summary>
    public bool Sound { get; set; } = true;

    /// <summary>The language the person is learning right now (one per person).</summary>
    public bool IsCurrent { get; set; }
}

public enum PracticeMode
{
    Mixed = 0,
    Cards = 1,
}

/// <summary>
/// A list of words of one language pair. Built-in lists (<see cref="TopicId"/> set, no owner) come from <c>Resources/Vocabulary</c> and are the same for everybody;
/// every other list belongs to one person and can be handed on by its link (<c>/d/&lt;token&gt;</c>) while <see cref="ShareOn"/> is set.
/// </summary>
public sealed class Deck : SoftEntity
{
    public long? OwnerId { get; set; }

    public User? Owner { get; set; }

    /// <summary>The id of a built-in topic (<c>topics.json</c>); null = a list of a person.</summary>
    public string? TopicId { get; set; }

    public string Language { get; set; } = string.Empty;

    public string NativeLanguage { get; set; } = string.Empty;

    public string Level { get; set; } = string.Empty;

    /// <summary>The place in the order of the built-in topics.</summary>
    public int Position { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Icon { get; set; } = "list";

    /// <summary>The security key of the link.</summary>
    public Guid Token { get; set; } = Guid.NewGuid();

    public bool ShareOn { get; set; }

    public List<Word> Words { get; set; } = [];
}

/// <summary>One word (or phrase) of a list: the term in the language learned, its meaning, a sentence with the word marked by <c>*…*</c>.</summary>
public sealed class Word : SoftEntity
{
    public long DeckId { get; set; }

    public Deck? Deck { get; set; }

    /// <summary>The key of a built-in word; null for a word of a person.</summary>
    public string? Key { get; set; }

    public int Position { get; set; }

    /// <summary>The word in the language learned, with its article; alternatives behind <c> / </c>.</summary>
    public string Term { get; set; } = string.Empty;

    public string Meaning { get; set; } = string.Empty;

    /// <summary>noun, verb, adj, adv, num, phrase, word or empty.</summary>
    public string PartOfSpeech { get; set; } = string.Empty;

    public string Example { get; set; } = string.Empty;

    public string ExampleMeaning { get; set; } = string.Empty;

    /// <summary>A memory hook or a remark (of the person, or written by the AI).</summary>
    public string Note { get; set; } = string.Empty;
}

/// <summary>A list a learner takes new words from, in the order of <see cref="Position"/> (the smallest first).</summary>
public sealed class LearnerDeck : Entity
{
    public long LearnerId { get; set; }

    public Learner? Learner { get; set; }

    public long DeckId { get; set; }

    public Deck? Deck { get; set; }

    public int Position { get; set; }

    /// <summary>Off: no new words from this list; words already started keep coming back.</summary>
    public bool IsActive { get; set; } = true;
}

/// <summary>What a learner knows about one word, and when it comes back (<c>Services.Learning.Scheduler</c>). There is none for a word never seen.</summary>
public sealed class Card : Entity
{
    public long LearnerId { get; set; }

    public Learner? Learner { get; set; }

    public long WordId { get; set; }

    public Word? Word { get; set; }

    /// <summary>After this many days the word is remembered with 90 %. 0 = not learned yet (only marked as a favourite or as known).</summary>
    public double Stability { get; set; }

    /// <summary>1 (easy) to 10 (hard).</summary>
    public double Difficulty { get; set; }

    /// <summary>When it is asked again; null = not learned yet.</summary>
    public DateTime? DueDate { get; set; }

    public DateTime? LastReviewDate { get; set; }

    public int Reviews { get; set; }

    /// <summary>How often it was forgotten.</summary>
    public int Lapses { get; set; }

    public bool IsFavorite { get; set; }

    /// <summary>"I know this": it is never asked.</summary>
    public bool IsKnown { get; set; }
}

/// <summary>One word done in a session. The browser gives it a token of its own, so an answer sent twice (after being offline) counts once.</summary>
public sealed class Review : Entity
{
    public long LearnerId { get; set; }

    public Learner? Learner { get; set; }

    public long WordId { get; set; }

    public Word? Word { get; set; }

    public Guid ClientToken { get; set; }

    public DateTime OccurredDate { get; set; }

    /// <summary>The day in the time zone of the person (streak, goal, history).</summary>
    public DateOnly Day { get; set; }

    /// <summary>1 forgotten, 2 hard, 3 good, 4 easy.</summary>
    public int Rating { get; set; }

    /// <summary>The first time this word was learned.</summary>
    public bool IsNew { get; set; }

    public int Milliseconds { get; set; }
}

/// <summary>A conversation with the AI in the language learned; the messages are one JSON list.</summary>
public sealed class Dialogue : SoftEntity
{
    public long LearnerId { get; set; }

    public Learner? Learner { get; set; }

    /// <summary>The id of the scene (<c>Services.Learning.Scenes</c>).</summary>
    public string Scene { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Messages { get; set; } = "[]";
}
