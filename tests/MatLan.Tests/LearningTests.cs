using System.Text;
using MatLan.Data;
using MatLan.Services;
using MatLan.Services.Learning;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Tests;

/// <summary>Learning against a real database: the day, the package, the answers, and that nobody reads or changes what belongs to somebody else.</summary>
public sealed class LearningTests
{
    private const string Zone = "Europe/Berlin";

    private static DateOnly Today => DateOnly.FromDateTime(Dates.Local(DateTime.UtcNow, Zone));

    private static async Task<Learner> LearnerAsync(TestDatabase t, User user, string language = "es", string native = "de", string level = "A1", int goal = 20)
        => (await LearnerService.StartAsync(t.Db, user.Id, language, native, level, goal)).Value!;

    private static StudyResult Result(long word, int mistakes = 0, DateTime? at = null, Guid? token = null) => new(token ?? Guid.NewGuid(), word, mistakes, false, null, 3000, at ?? DateTime.UtcNow);

    [DbFact]
    public async Task Starting_a_language_brings_the_topics_from_the_chosen_level_on()
    {
        await using var t = await TestDatabase.CreateAsync();
        var ada = await t.AddUserAsync("Ada");
        var learner = await LearnerAsync(t, ada, level: "A2");
        var topics = await DeckService.TopicsAsync(t.Db, learner);
        Assert.Equal(40, topics.Count);
        Assert.All(topics, d => Assert.Equal(d.Level != "A1", d.IsActive));
        Assert.Equal(OutcomeStatus.Failed, (await LearnerService.StartAsync(t.Db, ada.Id, "de", "de", "A1", 20)).Status);
        Assert.Equal(OutcomeStatus.Failed, (await LearnerService.StartAsync(t.Db, ada.Id, "xx", "de", "A1", 20)).Status);

        // a language without built-in words, and starting one twice is switching to it
        var polish = await LearnerAsync(t, ada, "pl");
        Assert.Empty(await DeckService.TopicsAsync(t.Db, polish));
        Assert.Equal(polish.Id, (await LearnerService.CurrentAsync(t.Db, ada.Id))!.Id);
        Assert.Equal(learner.Id, (await LearnerAsync(t, ada)).Id);
        t.Db.ChangeTracker.Clear();
        Assert.Equal(learner.Id, (await LearnerService.CurrentAsync(t.Db, ada.Id))!.Id);
    }

    [DbFact]
    public async Task A_day_of_learning_reaches_the_goal_of_the_first_day()
    {
        await using var t = await TestDatabase.CreateAsync();
        var learner = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var day = await StudyService.DayAsync(t.Db, learner, Today);
        Assert.Equal((0, 8, 0, 8, 0), (day.Done, day.Goal, day.Due, day.NewLeft, day.Streak));

        var package = (await StudyService.PackageAsync(t.Db, learner, StudySource.Today, null, Today))!;
        Assert.Equal(8, package.Words.Count);
        Assert.All(package.Words, w => Assert.Equal(0, w.Strength));
        Assert.True(package.Pool.Count >= 20);

        Assert.Equal(8, await StudyService.RecordAsync(t.Db, learner, [.. package.Words.Select((w, i) => Result(w.Id, i == 0 ? 3 : 0))], Zone));
        day = await StudyService.DayAsync(t.Db, learner, Today);
        Assert.True(day.Reached);
        Assert.False(day.HasWords);
        Assert.Equal((8, 1, 8), (day.Done, day.Streak, day.Fresh));

        // the forgotten one tomorrow, the known ones later
        var cards = await t.Db.Cards.AsNoTracking().ToDictionaryAsync(c => c.WordId);
        Assert.Equal(Today.AddDays(1), DateOnly.FromDateTime(Dates.Local(cards[package.Words[0].Id].DueDate!.Value, Zone)));
        Assert.Equal(Today.AddDays(3), DateOnly.FromDateTime(Dates.Local(cards[package.Words[1].Id].DueDate!.Value, Zone)));
        Assert.Empty((await StudyService.PackageAsync(t.Db, learner, StudySource.Today, null, Today))!.Words);
        Assert.Equal(6, (await StudyService.PackageAsync(t.Db, learner, StudySource.More, null, Today))!.Words.Count);
    }

    [DbFact]
    public async Task An_answer_counts_once_and_only_for_words_the_person_may_read()
    {
        await using var t = await TestDatabase.CreateAsync();
        var ada = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var bob = await LearnerAsync(t, await t.AddUserAsync("Bob"));
        var secret = (await DeckService.SaveAsync(t.Db, bob, null, "Bobs Liste", string.Empty)).Value!;
        var hidden = (await DeckService.SaveWordAsync(t.Db, bob.UserId, secret.Id, null, new WordInput("el secreto", "das Geheimnis"))).Value!;
        var word = (await StudyService.PackageAsync(t.Db, ada, StudySource.Today, null, Today))!.Words[0].Id;

        var token = Guid.NewGuid();
        Assert.Equal(1, await StudyService.RecordAsync(t.Db, ada, [Result(word, token: token), Result(word, token: token), Result(hidden.Id), Result(987654)], Zone));
        Assert.Equal(0, await StudyService.RecordAsync(t.Db, ada, [Result(word, token: token)], Zone));
        Assert.Equal(1, await t.Db.Reviews.CountAsync());
        Assert.Null(await StudyService.MarkAsync(t.Db, ada, hidden.Id, true, null));
        Assert.Null(await StudyService.PackageAsync(t.Db, ada, StudySource.Deck, secret.Id, Today));
    }

    [DbFact]
    public async Task Answers_given_offline_keep_their_day()
    {
        await using var t = await TestDatabase.CreateAsync();
        var learner = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var words = (await StudyService.PackageAsync(t.Db, learner, StudySource.Today, null, Today))!.Words;
        await StudyService.RecordAsync(t.Db, learner,
            [Result(words[0].Id, at: DateTime.UtcNow.AddDays(-1)), Result(words[1].Id, at: DateTime.UtcNow.AddDays(5)), Result(words[2].Id, at: DateTime.UtcNow.AddDays(-90))], Zone);
        var days = await t.Db.Reviews.OrderBy(r => r.WordId).Select(r => r.Day).ToListAsync();
        Assert.Equal([Today.AddDays(-1), Today, Today], days);
        Assert.Equal(2, await StudyService.StreakAsync(t.Db, learner.UserId, Today));
    }

    [DbFact]
    public async Task A_known_word_is_never_asked_and_a_star_is_kept()
    {
        await using var t = await TestDatabase.CreateAsync();
        var learner = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var words = (await StudyService.PackageAsync(t.Db, learner, StudySource.Today, null, Today))!.Words;
        await StudyService.MarkAsync(t.Db, learner, words[0].Id, null, true);
        await StudyService.MarkAsync(t.Db, learner, words[1].Id, true, null);
        Assert.DoesNotContain((await StudyService.PackageAsync(t.Db, learner, StudySource.Today, null, Today))!.Words, w => w.Id == words[0].Id);
        Assert.Equal(words[1].Id, Assert.Single((await StudyService.PackageAsync(t.Db, learner, StudySource.Favorites, null, Today))!.Words).Id);
        Assert.Equal(words[0].Id, Assert.Single((await DeckService.WordsAsync(t.Db, learner, null, null, WordFilter.Known, "list", false, 1, 50)).Rows).Id);
    }

    [DbFact]
    public async Task An_own_list_belongs_to_its_owner()
    {
        await using var t = await TestDatabase.CreateAsync();
        var ada = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var bob = await LearnerAsync(t, await t.AddUserAsync("Bob"));
        Assert.Equal("Name", (await DeckService.SaveAsync(t.Db, ada, null, "  ", string.Empty)).Field);
        var deck = (await DeckService.SaveAsync(t.Db, ada, null, " Lektion 3 ", string.Empty)).Value!;
        Assert.Equal("Lektion 3", deck.Name);
        Assert.Equal("Term", (await DeckService.SaveWordAsync(t.Db, ada.UserId, deck.Id, null, new WordInput(" ", "x"))).Field);
        Assert.Equal("Meaning", (await DeckService.SaveWordAsync(t.Db, ada.UserId, deck.Id, null, new WordInput("x", " "))).Field);
        var word = (await DeckService.SaveWordAsync(t.Db, ada.UserId, deck.Id, null, new WordInput("la casa", "das Haus", "La casa es grande."))).Value!;
        Assert.Equal("*La casa* es grande.", word.Example);
        Assert.Equal(1, (await DeckService.AddWordsAsync(t.Db, ada.UserId, deck.Id, [new("la casa", "das Haus"), new("el perro", "der Hund"), new("El perro", "der Hund")])).Value);

        // Bob neither sees nor changes it, and nobody changes a built-in list
        Assert.Null(await DeckService.RowAsync(t.Db, bob, deck.Id));
        Assert.Null(await DeckService.WordAsync(t.Db, bob, word.Id));
        Assert.Equal(OutcomeStatus.Denied, (await DeckService.SaveAsync(t.Db, bob, deck.Id, "x", string.Empty)).Status);
        Assert.Equal(OutcomeStatus.Denied, (await DeckService.SaveWordAsync(t.Db, bob.UserId, deck.Id, word.Id, new WordInput("x", "y"))).Status);
        Assert.Equal(OutcomeStatus.Denied, (await DeckService.AddWordsAsync(t.Db, bob.UserId, deck.Id, [new("x", "y")])).Status);
        Assert.Null(await DeckService.DeleteWordAsync(t.Db, bob.UserId, word.Id));
        Assert.False(await DeckService.DeleteAsync(t.Db, bob.UserId, deck.Id));
        Assert.Null(await DeckService.ShareAsync(t.Db, bob.UserId, deck.Id, true, false));
        Assert.Null(await DeckService.ExportAsync(t.Db, bob, deck.Id));
        var topic = (await DeckService.TopicsAsync(t.Db, ada))[0];
        Assert.Equal(OutcomeStatus.Denied, (await DeckService.SaveWordAsync(t.Db, ada.UserId, topic.Id, null, new WordInput("x", "y"))).Status);
        Assert.False(await DeckService.DeleteAsync(t.Db, ada.UserId, topic.Id));

        Assert.True(await DeckService.DeleteAsync(t.Db, ada.UserId, deck.Id));
        Assert.Null(await DeckService.RowAsync(t.Db, ada, deck.Id));
    }

    [DbFact]
    public async Task A_shared_list_is_copied_and_a_link_that_is_off_or_renewed_shows_nothing()
    {
        await using var t = await TestDatabase.CreateAsync();
        var ada = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var bob = await t.AddUserAsync("Bob");
        var deck = (await DeckService.SaveAsync(t.Db, ada, null, "Lektion 3", string.Empty)).Value!;
        await DeckService.AddWordsAsync(t.Db, ada.UserId, deck.Id, [new("la casa", "das Haus"), new("el perro", "der Hund")]);
        Assert.Null(await DeckService.SharedAsync(t.Db, deck.Token));
        Assert.Equal(OutcomeStatus.Denied, (await DeckService.CopyAsync(t.Db, bob.Id, deck.Token)).Status);

        var token = (await DeckService.ShareAsync(t.Db, ada.UserId, deck.Id, true, false))!.Token;
        Assert.Equal(2, (await DeckService.SharedAsync(t.Db, token))!.Words.Count);

        // Bob had no language yet: the copy starts it
        var copy = await DeckService.CopyAsync(t.Db, bob.Id, token);
        Assert.True(copy.Ok);
        var learner = (await LearnerService.CurrentAsync(t.Db, bob.Id))!;
        Assert.Equal(("es", 2), (learner.Language, (await DeckService.RowAsync(t.Db, learner, copy.Value))!.Words));

        var renewed = (await DeckService.ShareAsync(t.Db, ada.UserId, deck.Id, true, true))!.Token;
        Assert.NotEqual(token, renewed);
        Assert.Null(await DeckService.SharedAsync(t.Db, token));
        await DeckService.ShareAsync(t.Db, ada.UserId, deck.Id, false, false);
        Assert.Null(await DeckService.SharedAsync(t.Db, renewed));
    }

    [DbFact]
    public async Task An_export_can_be_read_again_and_no_cell_is_a_formula()
    {
        await using var t = await TestDatabase.CreateAsync();
        var ada = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        var deck = (await DeckService.SaveAsync(t.Db, ada, null, "Lektion 3", string.Empty)).Value!;
        await DeckService.AddWordsAsync(t.Db, ada.UserId, deck.Id, [new("la casa", "das Haus; das Heim", "La *casa* es \"grande\"."), new("=1+1", "zwei")]);
        var text = Encoding.UTF8.GetString((await DeckService.ExportAsync(t.Db, ada, deck.Id))!.Value.Content);
        Assert.Contains("'=1+1;zwei", text, StringComparison.Ordinal);
        var words = DeckService.Parse(text);
        Assert.Contains(words, w => w is { Term: "la casa", Meaning: "das Haus; das Heim", Example: "La casa es \"grande\"." });
    }

    [DbFact]
    public async Task Giving_up_a_language_keeps_the_own_lists()
    {
        await using var t = await TestDatabase.CreateAsync();
        var ada = await LearnerAsync(t, await t.AddUserAsync("Ada"));
        await DeckService.SaveAsync(t.Db, ada, null, "Lektion 3", string.Empty);
        var word = (await StudyService.PackageAsync(t.Db, ada, StudySource.Today, null, Today))!.Words[0].Id;
        await StudyService.RecordAsync(t.Db, ada, [Result(word)], Zone);
        var stats = await StatsService.LoadAsync(t.Db, ada, Today, Zone);
        Assert.Equal((1, 1, 1), (stats.Words, stats.DaysLearned, stats.BestStreak));

        Assert.True(await LearnerService.DeleteAsync(t.Db, ada.UserId, ada.Id));
        t.Db.ChangeTracker.Clear();
        Assert.Equal(0, await t.Db.Reviews.CountAsync() + await t.Db.Cards.CountAsync());
        var again = await LearnerAsync(t, (await t.Db.Users.FirstAsync()));
        Assert.Single(await DeckService.OwnAsync(t.Db, again));
    }
}
