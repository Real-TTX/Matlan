using MatLan.Services.Learning;

namespace MatLan.Services;

/// <summary>What the partial <c>_WordList</c> shows: the rows, the language of the words with the tag of its voice, and whether each row names its list.</summary>
public sealed record WordListModel(IReadOnlyList<WordRow> Rows, string Language, string Voice, bool ShowDeck = false);
