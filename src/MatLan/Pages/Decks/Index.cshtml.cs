using MatLan.Data;
using MatLan.Localization;
using MatLan.Services;
using MatLan.Services.Learning;
using Microsoft.AspNetCore.Mvc;

namespace MatLan.Pages.Decks;

/// <summary>The own lists in the language learned.</summary>
public sealed class IndexModel(AppDbContext db) : LearnerPageModel(db)
{
    private const int PageSize = 25;

    public ToolbarModel Toolbar { get; private set; } = null!;

    public PagerModel Pager { get; private set; } = null!;

    public IReadOnlyList<DeckRow> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var search = ListQuery.Text(Request, "q");
        var sort = ListQuery.Text(Request, "sort") ?? "changed";
        var desc = ListQuery.Descending(Request, byDefault: sort == "changed");
        var page = ListQuery.Page(Request);
        var all = await DeckService.OwnAsync(Db, Learner, Ct);
        var rows = all.Where(d => search is null || d.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || d.Description.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        rows = (sort, desc) switch
        {
            ("name", false) => rows.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase),
            ("name", true) => rows.OrderByDescending(d => d.Name, StringComparer.CurrentCultureIgnoreCase),
            ("words", false) => rows.OrderBy(d => d.Words),
            ("words", true) => rows.OrderByDescending(d => d.Words),
            (_, false) => rows.OrderBy(d => d.UpdateDate),
            _ => rows.OrderByDescending(d => d.UpdateDate),
        };
        var matching = rows.ToList();
        Items = [.. ListQuery.Slice(matching, page, PageSize)];
        Toolbar = new ToolbarModel
        {
            Id = "decks",
            Action = "/Decks",
            Label = Text.T("Decks.Title"),
            Search = search,
            SearchField = true,
            SortOptions = [new("changed", Text.T("Decks.Changed")), new("name", Text.T("Common.Name")), new("words", Text.T("Words.Title"))],
            Sort = sort,
            Descending = desc,
            DefaultSort = "changed",
            DefaultDescending = true,
            Total = all.Count,
            Matching = matching.Count,
            Noun = Text.T("Decks.Many"),
            NounOne = Text.T("Decks.One"),
        };
        Pager = new PagerModel { Page = page, PageSize = PageSize, Total = matching.Count, Url = Toolbar.UrlWithPage };
    }
}
