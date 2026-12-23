using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Decks;

/// <summary>One list, built-in or own: how far the learner is, its words, and what can be done with it.</summary>
public sealed class DeckModel(AppDbContext db) : LearnerPageModel(db)
{
    [BindProperty(SupportsGet = true)] public long Id { get; set; }

    public DeckRow Deck { get; private set; } = null!;

    public WordView Words { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync()
    {
        if (await DeckService.RowAsync(Db, Learner, Id, Ct) is not { } row)
        {
            return NotFound();
        }

        Deck = row;
        Words = await WordView.LoadAsync(Db, Learner, Request, $"/Decks/{Id}", Id, Ct);
        return Page();
    }

    /// <summary>Whether new words are taken from this list.</summary>
    public async Task<IActionResult> OnPostActiveAsync(bool on)
        => await DeckService.ActivateAsync(Db, Learner, Id, on, Ct) ? LocalRedirect($"/Decks/{Id}") : NotFound();

    public async Task<IActionResult> OnGetExportAsync()
        => await DeckService.ExportAsync(Db, Learner, Id, Ct) is { } file ? File(file.Content, "text/csv; charset=utf-8", FileName(file.Name) + ".csv") : NotFound();

    private static string FileName(string name)
    {
        var clean = new string([.. name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : '-')]).Trim();
        return clean.Length == 0 ? "matlan" : clean;
    }
}
