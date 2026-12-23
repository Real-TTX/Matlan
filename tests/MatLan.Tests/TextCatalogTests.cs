using System.Text.RegularExpressions;
using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Ai;
using MatLan.Services.Learning;

namespace MatLan.Tests;

/// <summary>The catalog of the interface texts: complete in English and German, one place per key, and every key the code asks for is there.</summary>
public sealed partial class TextCatalogTests
{
    [Fact]
    public void Every_key_has_english_and_german()
    {
        var missing = TextCatalog.Files()
            .Where(f => Languages.Codes.Any(code => !f.Texts.TryGetValue(code, out var text) || string.IsNullOrWhiteSpace(text)))
            .Select(f => $"{f.File}: {f.Key}")
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_key_lives_in_one_file()
    {
        var twice = TextCatalog.Files().GroupBy(f => f.Key).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(twice);
    }

    [Fact]
    public void Placeholders_are_the_same_in_both_languages()
    {
        var wrong = TextCatalog.Files()
            .Where(f => Placeholders(f.Texts["en"]) != Placeholders(f.Texts["de"]))
            .Select(f => f.Key)
            .ToList();
        Assert.Empty(wrong);
    }

    [Fact]
    public void Every_key_of_the_code_is_in_the_catalog()
    {
        var source = Path.Combine(FindRoot(), "src", "MatLan");
        var files = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".cshtml", StringComparison.Ordinal) || f.EndsWith(".js", StringComparison.Ordinal))
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains("matui", StringComparison.Ordinal));
        var used = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in KeyRegex().Matches(text))
            {
                used.Add(m.Groups["key"].Value);
            }
        }

        var missing = used.Where(k => !k.EndsWith('.') && !TextCatalog.Entries.ContainsKey(k)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_scene_level_action_and_filter_has_its_text()
    {
        var keys = TalkService.Scenes.Select(s => "Talk.Scene." + s.Id)
            .Concat(LearnerService.Levels.SelectMany(l => new[] { "Topics.Level." + l, "Languages.Level." + l }))
            .Concat(Enum.GetNames<Strength>().Select(s => "Strength." + s))
            .Concat(Enum.GetNames<WordFilter>().Where(f => f != nameof(WordFilter.All)).Select(f => "Words.Filter." + f))
            .Concat(Enum.GetNames<AiAction>().Select(a => "Ai.Action." + a))
            .Concat(new[] { "General", "NotFound", "Forbidden", "BadRequest", "TooMany" }.SelectMany(k => new[] { $"Errors.{k}.Title", $"Errors.{k}.Text" }))
            .Concat(Enumerable.Range(1, 4).Select(i => "Js.Learn.Rate." + i));
        Assert.DoesNotContain(keys, k => !TextCatalog.Entries.ContainsKey(k));
    }

    [Theory]
    [InlineData("Errors.NotFound.Title")]
    [InlineData("Ai.Status.Waiting")]
    [InlineData("Ai.Action.Test")]
    [InlineData("Ai.Step.Warning")]
    [InlineData("About.Channel.Nightly")]
    public void Keys_built_at_run_time_exist(string key) => Assert.True(TextCatalog.Entries.ContainsKey(key), key);

    [Fact]
    public void The_language_changes_the_text()
    {
        Assert.Equal("New list", Languages.In("en", () => Text.T("Decks.New")));
        Assert.Equal("Neue Liste", Languages.In("de", () => Text.T("Decks.New")));
        Assert.Equal("Mindestens 10 Zeichen.", Languages.In("de", () => Text.T("Account.Password.Hint", 10)));
    }

    private static string Placeholders(string text)
        => string.Join(',', PlaceholderRegex().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal));

    // L["Key"], L["Key", ...], Text.T("Key"), t('Js.Key'), and the keys written as plain strings in a ternary (L[x ? "A.B" : "C.D"]): every quoted Area.Thing of the catalog's areas
    [GeneratedRegex("""["'](?<key>(Common|Shell|Menu|Settings|Password|Admin|Account|Share|Shared|About|Users|System|Connections|Lists|Landing|Errors|Js|Today|Strength|Learn|Languages|Topics|Decks|Words|Add|Talk|Progress|Ai|Data)\.[A-Za-z0-9.]+)["']""")]
    private static partial Regex KeyRegex();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderRegex();

    private static string FindRoot() => PlatformTests.Root();
}
