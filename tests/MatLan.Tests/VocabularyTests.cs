using MatLan.Services.Learning;

namespace MatLan.Tests;

/// <summary>The built-in words and the lists people bring.</summary>
public sealed class VocabularyTests
{
    [Fact]
    public void There_are_40_topics_with_at_least_20_words()
    {
        Assert.Equal(40, BuiltInVocabulary.Topics.Count);
        Assert.All(BuiltInVocabulary.Topics, t => Assert.True(t.Words.Count >= 20, t.Id));
        Assert.All(BuiltInVocabulary.Topics, t => Assert.Contains(t.Level, LearnerService.Levels));
    }

    [Fact]
    public void Lists_are_read_the_way_people_have_them()
    {
        foreach (var text in new[] { "la casa\tdas Haus\nel perro\tder Hund", "la casa;das Haus\r\nel perro;der Hund\r\n", "la casa – das Haus\n\nel perro – der Hund", "la casa - das Haus\nel perro - der Hund", "la casa = das Haus\nel perro\tder Hund", "\uFEFFla casa,das Haus\nel perro,der Hund" })
        {
            Assert.Equal([("la casa", "das Haus"), ("el perro", "der Hund")], DeckService.Parse(text).Select(w => (w.Term, w.Meaning)));
        }
    }

    [Fact]
    public void Quotes_sentences_comments_and_half_lines()
    {
        var words = DeckService.Parse("#separator:tab\nel agua;\"das Wasser; das Gewässer\";Bebo *agua*.;Ich trinke Wasser.\nnur ein Wort\n;leer\nel pan;das Brot");
        Assert.Equal(["el agua", "el pan"], words.Select(w => w.Term));
        Assert.Equal(("das Wasser; das Gewässer", "Bebo *agua*.", "Ich trinke Wasser."), (words[0].Meaning, words[0].Example, words[0].ExampleMeaning));
        Assert.Empty(DeckService.Parse("nothing here\nat all"));
        Assert.Empty(DeckService.Parse(null));
        Assert.Empty(DeckService.Parse("Dear all, this is a letter.\nIt has no words in it"));
    }

    [Theory]
    [InlineData("La mesa es grande.", "la mesa", "*La mesa* es grande.")]
    [InlineData("Una mesa grande.", "la mesa", "Una *mesa* grande.")]
    [InlineData("Unas mesas.", "la mesa", "Unas mesas.")]
    [InlineData("Una *mesa*.", "la mesa", "Una *mesa*.")]
    [InlineData("Un * solo", "la mesa", "Un solo")]
    [InlineData("", "la mesa", "")]
    public void The_word_is_marked_in_its_sentence(string example, string term, string expected)
        => Assert.Equal(expected, DeckService.MarkTerm(example, term).Replace("  ", " ", StringComparison.Ordinal));
}
