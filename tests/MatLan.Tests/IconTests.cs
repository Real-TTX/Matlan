using System.Text.RegularExpressions;
using MatLan.Services.Learning;

namespace MatLan.Tests;

/// <summary>Every icon the code names is in one of the two sprites (the toolkit's and the app's own): a missing name draws nothing and is a bug.</summary>
public sealed partial class IconTests
{
    private static readonly string Web = Path.Combine(PlatformTests.Root(), "src", "MatLan");

    private static HashSet<string> Sprite()
    {
        var text = File.ReadAllText(Path.Combine(Web, "wwwroot", "matui", "matui-icons.svg")) + File.ReadAllText(Path.Combine(Web, "wwwroot", "img", "app-icons.svg"));
        return SymbolRegex().Matches(text).Select(m => m.Groups["name"].Value).ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void Every_icon_of_the_pages_and_the_code_is_in_a_sprite()
    {
        var sprite = Sprite();
        var used = Directory.EnumerateFiles(Web, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".cshtml", StringComparison.Ordinal))
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => IconRegex().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Name: m.Groups["name"].Value)))
            .ToList();
        // icons named as data: Icon: "name" (the choices of a form)
        used.AddRange(Directory.EnumerateFiles(Web, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => NamedIconRegex().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Name: m.Groups["name"].Value))));
        Assert.NotEmpty(used);
        Assert.Empty(used.Where(u => !sprite.Contains(u.Name)).Select(u => $"{u.File}: {u.Name}"));
    }

    [Fact]
    public void The_icons_the_scripts_name_are_in_the_sprite()
    {
        var sprite = Sprite();
        var scripts = Directory.EnumerateFiles(Path.Combine(PlatformTests.Root(), "src", "MatLan", "wwwroot", "js"), "*.js", SearchOption.AllDirectories).Select(File.ReadAllText);
        var named = scripts.SelectMany(s => ScriptIconRegex().Matches(s).Select(m => m.Groups["name"].Value)).Distinct().ToList();
        Assert.DoesNotContain(named, n => !sprite.Contains(n));
    }

    [Fact]
    public void The_icons_of_the_topics_and_the_scenes_are_in_a_sprite()
    {
        var sprite = Sprite();
        Assert.All(BuiltInVocabulary.Topics, t => Assert.Contains(t.Icon, sprite));
        Assert.All(TalkService.Scenes, s => Assert.Contains(s.Icon, sprite));
    }

    // icon('name') in the scripts
    [GeneratedRegex(@"icon\('(?<name>[a-z0-9-]+)'\)")]
    private static partial Regex ScriptIconRegex();

    [GeneratedRegex("id=\"mat-i-(?<name>[a-z0-9-]+)\"")]
    private static partial Regex SymbolRegex();

    // Icon: "name" (a choice of a form)
    [GeneratedRegex("Icon: \"(?<name>[a-z0-9-]+)\"")]
    private static partial Regex NamedIconRegex();

    // Ui.Icon("name" ...)
    [GeneratedRegex("Ui\\.Icon\\(\"(?<name>[a-z0-9-]+)\"")]
    private static partial Regex IconRegex();
}
