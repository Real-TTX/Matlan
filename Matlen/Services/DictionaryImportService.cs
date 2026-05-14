using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Matlen.Models;
using Matlen.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Matlen.Services;

public sealed class DictionaryImportService(
    MatlenDbContext dbContext,
    IOptions<StorageOptions> storageOptions,
    IHttpClientFactory httpClientFactory,
    DataSnapshotService snapshotService) : IDictionaryImportService
{
    private static readonly string[] RequiredTargets = ["Word", "Translation"];
    private static readonly XNamespace TeiNamespace = "http://www.tei-c.org/ns/1.0";
    private readonly string _templatePath = storageOptions.Value.TemplatePath;

    public async Task EnsureTemplatesImportedAsync()
    {
        Directory.CreateDirectory(_templatePath);
        var defaultTemplate = Path.Combine(_templatePath, "english-german-basic.json");

        if (!File.Exists(defaultTemplate))
        {
            var template = new ImportDictionaryRequest
            {
                Name = "English Basics",
                SourceLanguage = "Englisch",
                TargetLanguage = "Deutsch",
                Description = "Starter-Vokabeln fuer die ersten Courses.",
                Content = """
                hello;EN;hallo;DE;used when greeting someone;Hello my friend! How are you?
                thank you;EN;danke;DE;used to express gratitude;Thank you for your help.
                house;EN;Haus;DE;building for living in;The house is very quiet.
                book;EN;Buch;DE;printed or digital reading item;This book is easy to read.
                water;EN;Wasser;DE;basic drink and liquid;Please drink more water.
                school;EN;Schule;DE;place where people learn;The school opens at eight.
                city;EN;Stadt;DE;large town or urban area;The city never really sleeps.
                friend;EN;Freund;DE;person you like and trust;My friend is waiting outside.
                food;EN;Essen;DE;something you can eat;The food smells amazing.
                morning;EN;Morgen;DE;first part of the day;I study every morning.
                evening;EN;Abend;DE;later part of the day;We walk in the evening.
                question;EN;Frage;DE;something you ask;That is a good question.
                answer;EN;Antwort;DE;reply to a question;I know the answer.
                language;EN;Sprache;DE;system used for speaking;English is a global language.
                repeat;EN;wiederholen;DE;to say or do again;Please repeat that sentence.
                new;EN;neu;DE;not old or used before;This is a new chapter.
                learn;EN;lernen;DE;to gain knowledge;I want to learn faster.
                difficult;EN;schwierig;DE;not easy to do;This word feels difficult today.
                easy;EN;einfach;DE;not hard to do;This example is easy.
                day;EN;Tag;DE;period of 24 hours;It was a long day.
                """.Trim()
            };

            var json = JsonSerializer.Serialize(template, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(defaultTemplate, json);
        }

        if (await dbContext.Dictionaries.AnyAsync())
        {
            return;
        }

        var request = JsonSerializer.Deserialize<ImportDictionaryRequest>(await File.ReadAllTextAsync(defaultTemplate));
        if (request is not null)
        {
            await ImportAsync(request);
        }
    }

    public async Task<DictionaryDefinition> CreateDictionaryAsync(CreateDictionaryRequest request)
    {
        var name = string.IsNullOrWhiteSpace(request.Name)
            ? $"{request.SourceLanguage.Trim()} -> {request.TargetLanguage.Trim()}"
            : request.Name.Trim();

        if (await dbContext.Dictionaries.AnyAsync(x => x.Name.ToLower() == name.ToLower()))
        {
            throw new InvalidOperationException("Ein Woerterbuch mit diesem Namen existiert bereits.");
        }

        if (request.SetActive)
        {
            var activeDictionaries = await dbContext.Dictionaries.Where(x => x.IsActive).ToListAsync();
            foreach (var dictionary in activeDictionaries)
            {
                dictionary.IsActive = false;
            }
        }

        var created = new DictionaryDefinition
        {
            Name = name,
            SourceLanguage = request.SourceLanguage.Trim(),
            TargetLanguage = request.TargetLanguage.Trim(),
            Description = request.Description.Trim(),
            IsActive = request.SetActive || !await dbContext.Dictionaries.AnyAsync()
        };

        dbContext.Dictionaries.Add(created);
        await dbContext.SaveChangesAsync();
        await snapshotService.SyncDictionaryAsync(created.Id);
        await snapshotService.SyncGlobalConfigAsync();
        return created;
    }

    public async Task SetActiveDictionaryAsync(Guid dictionaryId)
    {
        var dictionaries = await dbContext.Dictionaries.ToListAsync();
        foreach (var dictionary in dictionaries)
        {
            dictionary.IsActive = dictionary.Id == dictionaryId;
        }

        await dbContext.SaveChangesAsync();
        await snapshotService.SyncGlobalConfigAsync();
        await snapshotService.SyncDictionaryAsync(dictionaryId);
    }

    public async Task AddWordAsync(Guid dictionaryId, WordEntry word)
    {
        word.DictionaryId = dictionaryId;
        dbContext.Words.Add(word);
        await dbContext.SaveChangesAsync();
        await snapshotService.SyncDictionaryAsync(dictionaryId);
        await snapshotService.SyncGlobalConfigAsync();
    }

    public async Task<int> ImportFreeDictAsync(Guid dictionaryId, string codeOrUrl)
    {
        if (string.IsNullOrWhiteSpace(codeOrUrl))
        {
            throw new InvalidOperationException("Bitte gib einen FreeDict-Code oder eine FreeDict-URL an.");
        }

        var sourceUrl = ResolveFreeDictSourceUrl(codeOrUrl);
        var client = httpClientFactory.CreateClient();
        var content = await client.GetStringAsync(sourceUrl);

        var dictionary = await dbContext.Dictionaries.FirstAsync(x => x.Id == dictionaryId);
        var entries = ParseFreeDictTei(content, dictionary)
            .Select(entry =>
            {
                entry.DictionaryId = dictionaryId;
                return entry;
            })
            .ToList();

        if (entries.Count == 0)
        {
            throw new InvalidOperationException("In der FreeDict-Quelle wurden keine importierbaren Wortpaare gefunden.");
        }

        await BulkInsertWordsAsync(entries);
        await snapshotService.SyncDictionaryAsync(dictionaryId);
        await snapshotService.SyncGlobalConfigAsync();
        return entries.Count;
    }

    public async Task<DictionaryImportPreview> PreviewImportAsync(DictionaryImportPreviewRequest request)
    {
        var parsed = await ParseImportSourceAsync(request.Content, request.SourceName, request.FormatHint);
        if (parsed.Rows.Count == 0 || parsed.Columns.Count == 0)
        {
            throw new InvalidOperationException("Es konnten keine wiederverwendbaren Datensaetze erkannt werden.");
        }

        return new DictionaryImportPreview
        {
            DetectedFormat = parsed.Format,
            SourceName = parsed.SourceName,
            Columns = parsed.Columns,
            SampleRows = parsed.Rows.Take(6).ToList(),
            SuggestedMapping = SuggestMapping(parsed.Columns),
            TotalRows = parsed.Rows.Count
        };
    }

    public async Task<int> ImportIntoDictionaryAsync(DictionaryImportApplyRequest request)
    {
        EnsureRequiredMapping(request.Mapping);
        var dictionary = await dbContext.Dictionaries.FirstAsync(x => x.Id == request.DictionaryId);
        var parsed = await ParseImportSourceAsync(request.Content, request.SourceName, request.FormatHint);

        var entries = parsed.Rows
            .Select(row => CreateMappedWordEntry(row, request.Mapping, dictionary))
            .Where(x => x is not null)
            .Cast<WordEntry>()
            .Select(entry =>
            {
                entry.DictionaryId = request.DictionaryId;
                return entry;
            })
            .ToList();

        if (entries.Count == 0)
        {
            throw new InvalidOperationException("Aus den zugeordneten Feldern konnten keine gueltigen Woerter erzeugt werden.");
        }

        await BulkInsertWordsAsync(entries);
        await snapshotService.SyncDictionaryAsync(request.DictionaryId);
        await snapshotService.SyncGlobalConfigAsync();
        return entries.Count;
    }

    public async Task ImportAsync(ImportDictionaryRequest request)
    {
        var dictionary = await CreateDictionaryAsync(new CreateDictionaryRequest
        {
            Name = request.Name,
            SourceLanguage = request.SourceLanguage,
            TargetLanguage = request.TargetLanguage,
            Description = request.Description,
            SetActive = true
        });

        await ImportIntoDictionaryAsync(new DictionaryImportApplyRequest
        {
            DictionaryId = dictionary.Id,
            Content = request.Content,
            SourceName = "inline.csv",
            FormatHint = "csv",
            Mapping = new DictionaryImportFieldMapping
            {
                Word = "Column1",
                WordCode = "Column2",
                Translation = "Column3",
                TranslationCode = "Column4",
                TranslationDescription = "Column5",
                TranslationSample = "Column6"
            }
        });
    }

    private async Task BulkInsertWordsAsync(List<WordEntry> entries)
    {
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            const int batchSize = 5000;
            for (var index = 0; index < entries.Count; index += batchSize)
            {
                var batch = entries.Skip(index).Take(batchSize).ToList();
                dbContext.Words.AddRange(batch);
                await dbContext.SaveChangesAsync();
                dbContext.ChangeTracker.Clear();
            }
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = true;
        }
    }

    private async Task<ParsedImportData> ParseImportSourceAsync(string content, string sourceName, string? formatHint)
    {
        var rawContent = await ResolveContentAsync(content, sourceName);
        if (string.IsNullOrWhiteSpace(rawContent))
        {
            throw new InvalidOperationException("Es ist kein Import-Inhalt vorhanden.");
        }

        var effectiveSourceName = string.IsNullOrWhiteSpace(sourceName) ? "import" : sourceName.Trim();
        var format = DetectFormat(rawContent, effectiveSourceName, formatHint);

        return format switch
        {
            "json" => ParseJson(rawContent, effectiveSourceName),
            "xml" => ParseXml(rawContent, effectiveSourceName),
            _ => ParseCsv(rawContent, effectiveSourceName)
        };
    }

    private async Task<string> ResolveContentAsync(string content, string sourceName)
    {
        if (!string.IsNullOrWhiteSpace(content))
        {
            return content;
        }

        if (Uri.TryCreate(sourceName, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            var client = httpClientFactory.CreateClient();
            return await client.GetStringAsync(uri);
        }

        return string.Empty;
    }

    private static string DetectFormat(string content, string sourceName, string? formatHint)
    {
        if (!string.IsNullOrWhiteSpace(formatHint))
        {
            return NormalizeFormat(formatHint);
        }

        var extension = Path.GetExtension(sourceName)?.TrimStart('.').ToLowerInvariant();
        if (extension is "json" or "xml" or "csv")
        {
            return extension;
        }

        var trimmed = content.TrimStart();
        if (trimmed.StartsWith("{") || trimmed.StartsWith("["))
        {
            return "json";
        }

        if (trimmed.StartsWith("<"))
        {
            return "xml";
        }

        return "csv";
    }

    private static string NormalizeFormat(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "txt" => "csv",
            _ => normalized
        };
    }

    private static ParsedImportData ParseCsv(string content, string sourceName)
    {
        var lines = content
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        if (lines.Count == 0)
        {
            return new ParsedImportData("csv", sourceName, [], []);
        }

        var delimiter = GuessDelimiter(lines[0]);
        var rows = lines.Select(line => SplitCsvLine(line, delimiter)).Where(parts => parts.Count > 0).ToList();
        var hasHeader = LooksLikeHeader(rows);
        var columnCount = rows.Max(x => x.Count);
        var columns = hasHeader
            ? rows[0].Select((value, index) => string.IsNullOrWhiteSpace(value) ? $"Column{index + 1}" : value.Trim()).ToList()
            : Enumerable.Range(1, columnCount).Select(index => $"Column{index}").ToList();

        var dataRows = hasHeader ? rows.Skip(1).ToList() : rows;
        var mappedRows = dataRows
            .Select(parts => MapRow(columns, parts))
            .Where(row => row.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            .ToList();

        return new ParsedImportData("csv", sourceName, columns, mappedRows);
    }

    private static ParsedImportData ParseJson(string content, string sourceName)
    {
        var root = JsonNode.Parse(content) ?? throw new InvalidOperationException("Das JSON ist ungueltig.");
        var array = FindFirstArray(root) ?? throw new InvalidOperationException("Im JSON wurde kein importierbares Array gefunden.");
        var rows = new List<Dictionary<string, string>>();

        foreach (var item in array)
        {
            if (item is JsonObject obj)
            {
                rows.Add(obj.ToDictionary(property => property.Key, property => ToFlatString(property.Value)));
            }
            else if (item is JsonArray nestedArray)
            {
                rows.Add(nestedArray.Select((value, index) => new { index, value })
                    .ToDictionary(x => $"Column{x.index + 1}", x => ToFlatString(x.value)));
            }
            else
            {
                rows.Add(new Dictionary<string, string> { ["Value"] = ToFlatString(item) });
            }
        }

        var columns = rows.SelectMany(x => x.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new ParsedImportData("json", sourceName, columns, NormalizeRows(columns, rows));
    }

    private static ParsedImportData ParseXml(string content, string sourceName)
    {
        var document = XDocument.Parse(content, LoadOptions.None);
        var repeated = FindFirstRepeatedElements(document.Root)
            ?? throw new InvalidOperationException("Im XML wurde keine wiederholende Elementgruppe gefunden.");

        var rows = repeated
            .Select(element =>
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var attribute in element.Attributes())
                {
                    values[$"@{attribute.Name.LocalName}"] = attribute.Value;
                }

                var childElements = element.Elements().ToList();
                if (childElements.Count == 0)
                {
                    values["Value"] = element.Value.Trim();
                }
                else
                {
                    foreach (var child in childElements)
                    {
                        values[child.Name.LocalName] = child.Value.Trim();
                    }
                }

                return values;
            })
            .Where(row => row.Count > 0)
            .ToList();

        var columns = rows.SelectMany(x => x.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new ParsedImportData("xml", sourceName, columns, NormalizeRows(columns, rows));
    }

    private static DictionaryImportFieldMapping SuggestMapping(IEnumerable<string> columns)
    {
        var list = columns.ToList();
        return new DictionaryImportFieldMapping
        {
            Word = FindColumn(list, "word", "term", "question", "prompt", "source", "german", "de", "text1") ?? list.ElementAtOrDefault(0) ?? string.Empty,
            WordCode = FindColumn(list, "wordcode", "sourcecode", "lang", "languagecode", "locale1", "code1") ?? string.Empty,
            Translation = FindColumn(list, "translation", "answer", "target", "meaning", "english", "en", "text2") ?? list.ElementAtOrDefault(1) ?? string.Empty,
            TranslationCode = FindColumn(list, "translationcode", "targetcode", "locale2", "code2") ?? string.Empty,
            TranslationDescription = FindColumn(list, "translationdescription", "description", "hint", "definition", "explanation") ?? string.Empty,
            TranslationSample = FindColumn(list, "translationsample", "sample", "example", "sentence", "usage") ?? string.Empty
        };
    }

    private static string? FindColumn(IEnumerable<string> columns, params string[] probes)
    {
        return columns.FirstOrDefault(column =>
        {
            var normalized = NormalizeKey(column);
            return probes.Any(probe => normalized.Contains(probe, StringComparison.OrdinalIgnoreCase));
        });
    }

    private static WordEntry? CreateMappedWordEntry(
        IReadOnlyDictionary<string, string> row,
        DictionaryImportFieldMapping mapping,
        DictionaryDefinition dictionary)
    {
        var word = GetMappedValue(row, mapping.Word);
        var translation = GetMappedValue(row, mapping.Translation);

        if (string.IsNullOrWhiteSpace(word) || string.IsNullOrWhiteSpace(translation))
        {
            return null;
        }

        return new WordEntry
        {
            Word = word.Trim(),
            WordCode = EmptyToNull(GetMappedValue(row, mapping.WordCode)) ?? dictionary.SourceLanguage,
            Translation = translation.Trim(),
            TranslationCode = EmptyToNull(GetMappedValue(row, mapping.TranslationCode)) ?? dictionary.TargetLanguage,
            TranslationDescription = EmptyToNull(GetMappedValue(row, mapping.TranslationDescription)),
            TranslationSample = EmptyToNull(GetMappedValue(row, mapping.TranslationSample))
        };
    }

    private static string GetMappedValue(IReadOnlyDictionary<string, string> row, string columnName)
    {
        if (string.IsNullOrWhiteSpace(columnName))
        {
            return string.Empty;
        }

        return row.TryGetValue(columnName, out var value) ? value : string.Empty;
    }

    private static void EnsureRequiredMapping(DictionaryImportFieldMapping mapping)
    {
        var missing = RequiredTargets
            .Where(target => string.IsNullOrWhiteSpace(target switch
            {
                "Word" => mapping.Word,
                "Translation" => mapping.Translation,
                _ => string.Empty
            }))
            .ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Bitte ordne mindestens diese Felder zu: {string.Join(", ", missing)}.");
        }
    }

    private static string ResolveFreeDictSourceUrl(string codeOrUrl)
    {
        var value = codeOrUrl.Trim();
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return uri.ToString();
        }

        var code = value.ToLowerInvariant();
        return $"https://download.freedict.org/generated/{code}/{code}.tei";
    }

    private static List<WordEntry> ParseFreeDictTei(string content, DictionaryDefinition dictionary)
    {
        var document = XDocument.Parse(content, LoadOptions.None);
        var entries = new List<WordEntry>();
        var teiEntries = document.Descendants(TeiNamespace + "entry").ToList();

        foreach (var entry in teiEntries)
        {
            var headwords = entry
                .Descendants(TeiNamespace + "form")
                .Where(form => (string?)form.Attribute("type") is null or "lemma" or "headword")
                .Elements(TeiNamespace + "orth")
                .Select(element => CleanText(element.Value))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (headwords.Count == 0)
            {
                headwords = entry
                    .Descendants(TeiNamespace + "orth")
                    .Select(element => CleanText(element.Value))
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }

            var translations = ExtractTranslations(entry);
            if (headwords.Count == 0 || translations.Count == 0)
            {
                continue;
            }

            foreach (var headword in headwords.Take(3))
            {
                foreach (var translation in translations.Take(8))
                {
                    entries.Add(new WordEntry
                    {
                        Word = headword,
                        WordCode = dictionary.SourceLanguage,
                        Translation = translation.Text,
                        TranslationCode = dictionary.TargetLanguage,
                        TranslationDescription = translation.Description,
                        TranslationSample = translation.Sample
                    });
                }
            }
        }

        return entries
            .GroupBy(entry => $"{entry.Word}::{entry.Translation}", StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();
    }

    private static List<FreeDictTranslation> ExtractTranslations(XElement entry)
    {
        var translations = new List<FreeDictTranslation>();
        var transElements = entry.Descendants(TeiNamespace + "trans").ToList();

        foreach (var trans in transElements)
        {
            var textCandidates = trans
                .Descendants()
                .Where(element =>
                    element.Name == TeiNamespace + "quote" ||
                    element.Name == TeiNamespace + "orth" ||
                    element.Name == TeiNamespace + "tr")
                .Select(element => CleanText(element.Value))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var description = trans
                .Descendants()
                .Where(element => element.Name == TeiNamespace + "def" || element.Name == TeiNamespace + "gloss")
                .Select(element => CleanText(element.Value))
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

            var sample = trans
                .Descendants(TeiNamespace + "cit")
                .Where(element => string.Equals((string?)element.Attribute("type"), "example", StringComparison.OrdinalIgnoreCase))
                .Descendants(TeiNamespace + "quote")
                .Select(element => CleanText(element.Value))
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

            foreach (var text in textCandidates)
            {
                translations.Add(new FreeDictTranslation(text, EmptyToNull(description), EmptyToNull(sample)));
            }
        }

        if (translations.Count == 0)
        {
            var fallbackQuotes = entry
                .Descendants(TeiNamespace + "quote")
                .Select(element => CleanText(element.Value))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Skip(1)
                .Take(4)
                .ToList();

            translations.AddRange(fallbackQuotes.Select(text => new FreeDictTranslation(text, null, null)));
        }

        return translations
            .Where(item => !string.IsNullOrWhiteSpace(item.Text))
            .DistinctBy(item => item.Text, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static JsonArray? FindFirstArray(JsonNode? node)
    {
        if (node is JsonArray directArray && directArray.Count > 0)
        {
            return directArray;
        }

        if (node is JsonObject obj)
        {
            foreach (var property in obj)
            {
                var found = FindFirstArray(property.Value);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                var found = FindFirstArray(item);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static List<XElement>? FindFirstRepeatedElements(XElement? root)
    {
        if (root is null)
        {
            return null;
        }

        var repeatedGroup = root.Elements()
            .GroupBy(element => element.Name.LocalName)
            .FirstOrDefault(group => group.Count() > 1);

        if (repeatedGroup is not null)
        {
            return repeatedGroup.ToList();
        }

        foreach (var child in root.Elements())
        {
            var found = FindFirstRepeatedElements(child);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static Dictionary<string, string> MapRow(IReadOnlyList<string> columns, IReadOnlyList<string> parts)
    {
        var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < columns.Count; index++)
        {
            row[columns[index]] = index < parts.Count ? parts[index] : string.Empty;
        }

        return row;
    }

    private static List<Dictionary<string, string>> NormalizeRows(
        IReadOnlyList<string> columns,
        IEnumerable<Dictionary<string, string>> rows)
    {
        return rows.Select(row =>
        {
            var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns)
            {
                normalized[column] = row.TryGetValue(column, out var value) ? value : string.Empty;
            }

            return normalized;
        }).ToList();
    }

    private static string NormalizeKey(string value)
    {
        return new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
    }

    private static string ToFlatString(JsonNode? node)
    {
        return node switch
        {
            null => string.Empty,
            JsonValue value => value.ToString(),
            _ => node.ToJsonString()
        };
    }

    private static bool LooksLikeHeader(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        if (rows.Count < 2)
        {
            return false;
        }

        var first = rows[0];
        var second = rows[1];
        var firstLooksNamed = first.All(value => !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsDigit));
        var secondLooksData = second.Any(value => string.IsNullOrWhiteSpace(value) || value.Any(char.IsDigit) || value.Contains(' '));
        return firstLooksNamed && secondLooksData;
    }

    private static char GuessDelimiter(string line)
    {
        var candidates = new[] { ';', ',', '\t', '|' };
        return candidates
            .OrderByDescending(candidate => line.Count(character => character == candidate))
            .First();
    }

    private static List<string> SplitCsvLine(string line, char delimiter)
    {
        var values = new List<string>();
        var builder = new StringBuilder();
        var inQuotes = false;

        foreach (var character in line)
        {
            if (character == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (character == delimiter && !inQuotes)
            {
                values.Add(builder.ToString().Trim());
                builder.Clear();
                continue;
            }

            builder.Append(character);
        }

        values.Add(builder.ToString().Trim());
        return values;
    }

    private static string CleanText(string value)
    {
        return string.Join(' ', value
            .Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record ParsedImportData(
        string Format,
        string SourceName,
        List<string> Columns,
        List<Dictionary<string, string>> Rows);

    private sealed record FreeDictTranslation(string Text, string? Description, string? Sample);
}
