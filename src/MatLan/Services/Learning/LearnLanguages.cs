using MatLan.Localization;

namespace MatLan.Services.Learning;

/// <summary>One language that can be learned: its code, its name in German and English, its own name, the tag of its voice and the letters a German or English keyboard lacks.</summary>
public sealed record LearnLanguage(string Code, string German, string English, string Own, string Voice, string Letters = "")
{
    /// <summary>The name in the language of the interface.</summary>
    public string Name => Languages.IsGerman ? German : English;
}

/// <summary>The languages of the app. For the first five there is a built-in vocabulary (every pair of them); the others live from own lists and the AI.</summary>
public static class LearnLanguages
{
    public static readonly IReadOnlyList<LearnLanguage> All =
    [
        new("en", "Englisch", "English", "English", "en-GB"),
        new("es", "Spanisch", "Spanish", "Español", "es-ES", "áéíñóúü¿¡"),
        new("fr", "Französisch", "French", "Français", "fr-FR", "àâçéèêëîïôùûœ"),
        new("it", "Italienisch", "Italian", "Italiano", "it-IT", "àèéìòù"),
        new("de", "Deutsch", "German", "Deutsch", "de-DE", "äöüß"),
        new("nl", "Niederländisch", "Dutch", "Nederlands", "nl-NL", "éëïóö"),
        new("pt", "Portugiesisch", "Portuguese", "Português", "pt-PT", "ãáàâçéêíõóôú"),
        new("sv", "Schwedisch", "Swedish", "Svenska", "sv-SE", "åäöé"),
        new("da", "Dänisch", "Danish", "Dansk", "da-DK", "æøå"),
        new("no", "Norwegisch", "Norwegian", "Norsk", "nb-NO", "æøå"),
        new("fi", "Finnisch", "Finnish", "Suomi", "fi-FI", "äö"),
        new("pl", "Polnisch", "Polish", "Polski", "pl-PL", "ąćęłńóśźż"),
        new("cs", "Tschechisch", "Czech", "Čeština", "cs-CZ", "áčďéěíňóřšťúůýž"),
        new("hr", "Kroatisch", "Croatian", "Hrvatski", "hr-HR", "čćđšž"),
        new("hu", "Ungarisch", "Hungarian", "Magyar", "hu-HU", "áéíóöőúüű"),
        new("ro", "Rumänisch", "Romanian", "Română", "ro-RO", "ăâîșț"),
        new("tr", "Türkisch", "Turkish", "Türkçe", "tr-TR", "çğıöşü"),
        new("el", "Griechisch", "Greek", "Ελληνικά", "el-GR"),
        new("ru", "Russisch", "Russian", "Русский", "ru-RU"),
        new("uk", "Ukrainisch", "Ukrainian", "Українська", "uk-UA"),
        new("ar", "Arabisch", "Arabic", "العربية", "ar-SA"),
        new("ja", "Japanisch", "Japanese", "日本語", "ja-JP"),
        new("ko", "Koreanisch", "Korean", "한국어", "ko-KR"),
        new("zh", "Chinesisch", "Chinese", "中文", "zh-CN"),
        new("la", "Latein", "Latin", "Latina", "it-IT", "āēīōū"),
    ];

    /// <summary>The languages with a built-in vocabulary, in the order of its columns.</summary>
    public static readonly IReadOnlyList<string> BuiltIn = ["de", "en", "es", "fr", "it"];

    public static LearnLanguage? Find(string? code) => All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));

    public static LearnLanguage Get(string code) => Find(code) ?? new LearnLanguage(code, code, code, code, code);

    public static bool HasVocabulary(string language, string native) => language != native && BuiltIn.Contains(language) && BuiltIn.Contains(native);
}
