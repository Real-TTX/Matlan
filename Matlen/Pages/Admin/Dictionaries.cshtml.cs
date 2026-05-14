using System.ComponentModel.DataAnnotations;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Pages.Admin;

[Authorize(Policy = "AdminOnly")]
public sealed class DictionariesModel(MatlenDbContext dbContext, IDictionaryImportService importService) : PageModel
{
    public List<DictionaryDefinition> Dictionaries { get; private set; } = [];
    public DictionaryDefinition? SelectedDictionary { get; private set; }
    public DictionaryImportPreview? Preview { get; private set; }
    public IReadOnlyList<string> MappingTargets { get; } =
    [
        "Word",
        "WordCode",
        "Translation",
        "TranslationCode",
        "TranslationDescription",
        "TranslationSample"
    ];

    [BindProperty]
    public CreateDictionaryInput CreateInput { get; set; } = new();

    [BindProperty]
    public AddWordInput WordInput { get; set; } = new();

    [BindProperty]
    public ImportSourceInput ImportInput { get; set; } = new();

    [BindProperty]
    public ApplyImportInput ApplyInput { get; set; } = new();

    [BindProperty]
    public FreeDictImportInput FreeDictInput { get; set; } = new();

    [BindProperty]
    public IFormFile? UploadFile { get; set; }

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync(Guid? dictionaryId = null)
    {
        await LoadAsync(dictionaryId);
    }

    public async Task<IActionResult> OnPostCreateDictionaryAsync()
    {
        if (!TryValidateModel(CreateInput, nameof(CreateInput)))
        {
            await LoadAsync();
            return Page();
        }

        try
        {
            var dictionary = await importService.CreateDictionaryAsync(new CreateDictionaryRequest
            {
                Name = CreateInput.Name,
                SourceLanguage = CreateInput.SourceLanguage,
                TargetLanguage = CreateInput.TargetLanguage,
                Description = CreateInput.Description,
                SetActive = true
            });

            StatusMessage = "Dictionary created.";
            return RedirectToPage(new { dictionaryId = dictionary.Id });
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            await LoadAsync();
            return Page();
        }
    }

    public async Task<IActionResult> OnPostSetActiveAsync(Guid dictionaryId)
    {
        await importService.SetActiveDictionaryAsync(dictionaryId);
        StatusMessage = "Active dictionary updated.";
        return RedirectToPage(new { dictionaryId });
    }

    public async Task<IActionResult> OnPostAddWordAsync(Guid dictionaryId)
    {
        await LoadAsync(dictionaryId);
        if (!TryValidateModel(WordInput, nameof(WordInput)))
        {
            return Page();
        }

        await importService.AddWordAsync(dictionaryId, new WordEntry
        {
            Word = WordInput.Word.Trim(),
            WordCode = EmptyToNull(WordInput.WordCode) ?? SelectedDictionaryFallbackCode(dictionaryId, isSource: true),
            Translation = WordInput.Translation.Trim(),
            TranslationCode = EmptyToNull(WordInput.TranslationCode) ?? SelectedDictionaryFallbackCode(dictionaryId, isSource: false),
            TranslationDescription = EmptyToNull(WordInput.TranslationDescription),
            TranslationSample = EmptyToNull(WordInput.TranslationSample)
        });

        StatusMessage = "Word added.";
        return RedirectToPage(new { dictionaryId });
    }

    public async Task<IActionResult> OnPostPreviewImportAsync(Guid dictionaryId)
    {
        await LoadAsync(dictionaryId);
        if (SelectedDictionary is null)
        {
            ErrorMessage = "Please create or select a dictionary first.";
            return Page();
        }

        var source = await ResolveImportSourceAsync();
        if (source is null)
        {
            ErrorMessage = "Please provide content, a file, or a URL for import.";
            return Page();
        }

        try
        {
            Preview = await importService.PreviewImportAsync(new DictionaryImportPreviewRequest
            {
                Content = source.Content,
                SourceName = source.SourceName,
                FormatHint = source.FormatHint
            });

            ApplyInput = new ApplyImportInput
            {
                DictionaryId = dictionaryId,
                RawContent = source.Content,
                SourceName = source.SourceName,
                FormatHint = Preview.DetectedFormat,
                Word = Preview.SuggestedMapping.Word,
                WordCode = Preview.SuggestedMapping.WordCode,
                Translation = Preview.SuggestedMapping.Translation,
                TranslationCode = Preview.SuggestedMapping.TranslationCode,
                TranslationDescription = Preview.SuggestedMapping.TranslationDescription,
                TranslationSample = Preview.SuggestedMapping.TranslationSample
            };
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostApplyImportAsync()
    {
        await LoadAsync(ApplyInput.DictionaryId);
        if (SelectedDictionary is null)
        {
            ErrorMessage = "The selected dictionary could not be found.";
            return Page();
        }

        try
        {
            var imported = await importService.ImportIntoDictionaryAsync(new DictionaryImportApplyRequest
            {
                DictionaryId = ApplyInput.DictionaryId,
                Content = ApplyInput.RawContent,
                SourceName = ApplyInput.SourceName,
                FormatHint = ApplyInput.FormatHint,
                Mapping = new DictionaryImportFieldMapping
                {
                    Word = ApplyInput.Word,
                    WordCode = ApplyInput.WordCode,
                    Translation = ApplyInput.Translation,
                    TranslationCode = ApplyInput.TranslationCode,
                    TranslationDescription = ApplyInput.TranslationDescription,
                    TranslationSample = ApplyInput.TranslationSample
                }
            });

            StatusMessage = $"{imported} words imported.";
            return RedirectToPage(new { dictionaryId = ApplyInput.DictionaryId });
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            Preview = await importService.PreviewImportAsync(new DictionaryImportPreviewRequest
            {
                Content = ApplyInput.RawContent,
                SourceName = ApplyInput.SourceName,
                FormatHint = ApplyInput.FormatHint
            });
            return Page();
        }
    }

    public async Task<IActionResult> OnPostImportFreeDictAsync(Guid dictionaryId)
    {
        await LoadAsync(dictionaryId);
        if (SelectedDictionary is null)
        {
            ErrorMessage = "The selected dictionary could not be found.";
            return Page();
        }

        if (string.IsNullOrWhiteSpace(FreeDictInput.CodeOrUrl))
        {
            ErrorMessage = "Please enter a FreeDict code like eng-deu or a direct FreeDict URL.";
            return Page();
        }

        try
        {
            var imported = await importService.ImportFreeDictAsync(dictionaryId, FreeDictInput.CodeOrUrl);
            StatusMessage = $"{imported} words imported from FreeDict.";
            return RedirectToPage(new { dictionaryId });
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            return Page();
        }
    }

    private async Task LoadAsync(Guid? dictionaryId = null)
    {
        var wordCounts = await dbContext.Words
            .GroupBy(x => x.DictionaryId)
            .Select(group => new { DictionaryId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(x => x.DictionaryId, x => x.Count);

        Dictionaries = await dbContext.Dictionaries
            .OrderBy(x => x.Name)
            .ToListAsync();
        foreach (var dictionary in Dictionaries)
        {
            dictionary.WordCount = wordCounts.TryGetValue(dictionary.Id, out var count) ? count : 0;
        }
        SelectedDictionary = dictionaryId.HasValue
            ? Dictionaries.FirstOrDefault(x => x.Id == dictionaryId.Value)
            : Dictionaries.FirstOrDefault(x => x.IsActive) ?? Dictionaries.FirstOrDefault();

        if (SelectedDictionary is not null)
        {
            WordInput.WordCode = string.IsNullOrWhiteSpace(WordInput.WordCode) ? SelectedDictionary.SourceLanguage : WordInput.WordCode;
            WordInput.TranslationCode = string.IsNullOrWhiteSpace(WordInput.TranslationCode) ? SelectedDictionary.TargetLanguage : WordInput.TranslationCode;
        }
    }

    private async Task<ResolvedImportSource?> ResolveImportSourceAsync()
    {
        if (UploadFile is not null && UploadFile.Length > 0)
        {
            using var reader = new StreamReader(UploadFile.OpenReadStream());
            return new ResolvedImportSource(
                await reader.ReadToEndAsync(),
                UploadFile.FileName,
                Path.GetExtension(UploadFile.FileName).TrimStart('.'));
        }

        if (!string.IsNullOrWhiteSpace(ImportInput.SourceUrl))
        {
            return new ResolvedImportSource(string.Empty, ImportInput.SourceUrl.Trim(), ImportInput.FormatHint);
        }

        if (!string.IsNullOrWhiteSpace(ImportInput.Content))
        {
            return new ResolvedImportSource(
                ImportInput.Content,
                $"manual.{(string.IsNullOrWhiteSpace(ImportInput.FormatHint) ? "txt" : ImportInput.FormatHint)}",
                ImportInput.FormatHint);
        }

        return null;
    }

    private string SelectedDictionaryFallbackCode(Guid dictionaryId, bool isSource)
    {
        var dictionary = Dictionaries.FirstOrDefault(x => x.Id == dictionaryId) ?? SelectedDictionary;
        return isSource ? dictionary?.SourceLanguage ?? string.Empty : dictionary?.TargetLanguage ?? string.Empty;
    }

    public string GetMappingValue(string target)
    {
        return target switch
        {
            "Word" => ApplyInput.Word,
            "WordCode" => ApplyInput.WordCode,
            "Translation" => ApplyInput.Translation,
            "TranslationCode" => ApplyInput.TranslationCode,
            "TranslationDescription" => ApplyInput.TranslationDescription,
            "TranslationSample" => ApplyInput.TranslationSample,
            _ => string.Empty
        };
    }

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record ResolvedImportSource(string Content, string SourceName, string? FormatHint);

    public sealed class CreateDictionaryInput
    {
        public string Name { get; set; } = string.Empty;

        [Required]
        public string SourceLanguage { get; set; } = string.Empty;

        [Required]
        public string TargetLanguage { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;
    }

    public sealed class AddWordInput
    {
        [Required]
        public string Word { get; set; } = string.Empty;

        public string WordCode { get; set; } = string.Empty;

        [Required]
        public string Translation { get; set; } = string.Empty;

        public string TranslationCode { get; set; } = string.Empty;

        public string TranslationDescription { get; set; } = string.Empty;

        public string TranslationSample { get; set; } = string.Empty;
    }

    public sealed class ImportSourceInput
    {
        public string FormatHint { get; set; } = string.Empty;
        public string SourceUrl { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }

    public sealed class ApplyImportInput
    {
        public Guid DictionaryId { get; set; }
        public string RawContent { get; set; } = string.Empty;
        public string SourceName { get; set; } = string.Empty;
        public string FormatHint { get; set; } = string.Empty;
        public string Word { get; set; } = string.Empty;
        public string WordCode { get; set; } = string.Empty;
        public string Translation { get; set; } = string.Empty;
        public string TranslationCode { get; set; } = string.Empty;
        public string TranslationDescription { get; set; } = string.Empty;
        public string TranslationSample { get; set; } = string.Empty;
    }

    public sealed class FreeDictImportInput
    {
        public string CodeOrUrl { get; set; } = string.Empty;
    }
}
