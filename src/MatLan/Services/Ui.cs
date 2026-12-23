using System.Globalization;
using System.Text.RegularExpressions;
using MatLan.Data;
using Microsoft.AspNetCore.Html;

namespace MatLan.Services;

/// <summary>Small helpers for the markup of the toolkit: icons, the logo, names, numbers, areas and lengths.</summary>
public static partial class Ui
{
    public const string AppId = "matlan";
    public const string AppName = "MatLan";

    /// <summary>The accent: a leaf green (white text on it reaches 5:1; links on dark surfaces use the light green <c>#93d3a3</c>).</summary>
    public const string Accent = "#418251";

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex NameRegex();

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColourRegex();

    /// <summary>An icon from the page's inline sprite (the toolkit's and the app's own).</summary>
    public static IHtmlContent Icon(string name, string? extraClass = null, string? colour = null)
    {
        if (!NameRegex().IsMatch(name))
        {
            throw new ArgumentException($"'{name}' is not an icon name.", nameof(name));
        }

        var cls = string.IsNullOrEmpty(extraClass) ? "mat-icon" : $"mat-icon {extraClass}";
        var data = IsColour(colour) ? $" data-colour=\"{colour}\"" : string.Empty;
        return new HtmlString($"<svg class=\"{cls}\"{data} aria-hidden=\"true\" focusable=\"false\"><use href=\"#mat-i-{name}\"></use></svg>");
    }

    public static bool IsColour(string? value) => value is not null && ColourRegex().IsMatch(value);

    /// <summary>The logo of the menu and the sign-in: the mark of MatLan on the accent.</summary>
    public static IHtmlContent Logo(string size = "md")
        => new HtmlString($"<span class=\"mat-logo mat-logo--{size} ml-logo\" role=\"img\" aria-label=\"{AppName}\"><svg class=\"mat-icon\" aria-hidden=\"true\" focusable=\"false\"><use href=\"#mat-i-matlan\"></use></svg></span>");

    /// <summary>"1 word", "12 words".</summary>
    public static string WordCount(int count) => count == 1 ? Localization.Text.T("Words.Count.One") : Localization.Text.T("Words.Count", count);

    /// <summary>A sentence with its word marked: <c>Como una *manzana*.</c> → the word in a <c>mark</c>, everything encoded.</summary>
    public static IHtmlContent Marked(string sentence)
    {
        var parts = sentence.Split('*');
        if (parts.Length != 3)
        {
            return new HtmlString(System.Net.WebUtility.HtmlEncode(sentence.Replace("*", string.Empty, StringComparison.Ordinal)));
        }

        var encoded = parts.Select(System.Net.WebUtility.HtmlEncode).ToArray();
        return new HtmlString($"{encoded[0]}<mark>{encoded[1]}</mark>{encoded[2]}");
    }

    /// <summary>The initials of a name: the first letter or digit of the first two words ("Clara (Lumio Bank)" → "CL"), "?" for none.</summary>
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => new string([.. word.SkipWhile(c => !char.IsLetterOrDigit(c))]))
            .Where(word => word.Length > 0);
        var letters = string.Concat(words.Take(2).Select(word => char.ToUpperInvariant(word[0])));
        return letters.Length == 0 ? "?" : letters;
    }

    /// <summary>A number as it is shown: no decimals when it is whole, one or two otherwise (with the decimal sign of the language).</summary>
    public static string Number(double value, int decimals = 1)
    {
        var rounded = Math.Round(value, decimals);
        var culture = Localization.Languages.IsGerman ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-GB");
        return Math.Abs(rounded % 1) < 1e-9 ? rounded.ToString("0", culture) : rounded.ToString("0." + new string('#', decimals), culture);
    }

    /// <summary>A share in percent: "42 %" / "42%".</summary>
    public static string Percent(double value) => Localization.Languages.IsGerman ? $"{Number(value)} %" : $"{Number(value)}%";

    /// <summary>A number for an attribute (always invariant: <c>data-value="42.5"</c>).</summary>
    public static string Invariant(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
