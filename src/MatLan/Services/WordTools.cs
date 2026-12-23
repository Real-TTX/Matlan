using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Learning;

namespace MatLan.Services;

/// <summary>One page of words with its toolbar and pager: the page Words and the page of a list read the query the same way.</summary>
public sealed record WordView(ToolbarModel Toolbar, PagerModel Pager, IReadOnlyList<WordRow> Rows)
{
    private const int PageSize = 50;

    public static async Task<WordView> LoadAsync(AppDbContext db, Learner learner, HttpRequest request, string action, long? deckId, CancellationToken ct)
    {
        var search = ListQuery.Text(request, "q");
        var filter = ListQuery.Text(request, "filter");
        var sort = ListQuery.Text(request, "sort") ?? "list";
        var descending = ListQuery.Descending(request);
        var page = ListQuery.Page(request);
        var by = Enum.TryParse<WordFilter>(filter, ignoreCase: true, out var f) ? f : WordFilter.All;
        var words = await DeckService.WordsAsync(db, learner, deckId, search, by, sort, descending, page, PageSize, ct);
        WordFilter[] filters = [WordFilter.Learning, WordFilter.Due, WordFilter.Hard, WordFilter.Favorites, WordFilter.Known, WordFilter.New];
        var toolbar = new ToolbarModel
        {
            Id = "words",
            Action = action,
            Label = Text.T("Words.Title"),
            Search = search,
            SearchField = true,
            SearchPlaceholder = Text.T("Words.Search"),
            Filters = [new FilterField("filter", Text.T("Words.State"), [.. filters.Select(x => new FilterOption(x.ToString().ToLowerInvariant(), Text.T("Words.Filter." + x)))], by == WordFilter.All ? null : by.ToString().ToLowerInvariant())],
            SortOptions = [new("list", Text.T("Words.Sort.List")), new("term", Text.T("Words.Term")), new("meaning", Text.T("Words.Meaning")), new("strength", Text.T("Words.Strength"))],
            Sort = sort,
            Descending = descending,
            DefaultSort = "list",
            Total = words.Total,
            Matching = words.Matching,
            Noun = Text.T("Words.Many"),
            NounOne = Text.T("Words.One"),
        };
        return new WordView(toolbar, new PagerModel { Page = page, PageSize = PageSize, Total = words.Matching, Url = toolbar.UrlWithPage }, words.Rows);
    }
}
