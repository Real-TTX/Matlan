using MatLan.Data;
using MatLan.Services.Learning;

namespace MatLan.Services;

/// <summary>What the menu shows: the languages of the person (the current one first) and how many words wait.</summary>
public sealed class MenuModel
{
    public Learner? Current { get; init; }

    public IReadOnlyList<Learner> Learners { get; init; } = [];

    public int Due { get; init; }
}

/// <summary>One menu of the switcher at the foot of the menu.</summary>
public sealed record MenuArea(string Id, string Title, string Icon);

public sealed class MenuService(AppDbContext db, CurrentUser me)
{
    private MenuModel? _model;

    /// <summary>The menus of the switcher: learning, the settings of the person and, for an administrator, the administration.</summary>
    public static IReadOnlyList<MenuArea> Areas(bool admin)
    {
        var list = new List<MenuArea>
        {
            new("learn", Localization.Text.T("Shell.Area.Learn"), "book"),
            new("settings", Localization.Text.T("Settings.Title"), "settings"),
        };
        if (admin)
        {
            list.Add(new MenuArea("admin", Localization.Text.T("Admin.Title"), "shield"));
        }

        return list;
    }

    /// <summary>The menu a page belongs to, by its address.</summary>
    public static string AreaOf(string? path)
    {
        path ??= "/";
        bool Under(string prefix) => path.Equals(prefix, StringComparison.OrdinalIgnoreCase) || path.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
        if (Under("/Admin"))
        {
            return "admin";
        }

        return Under("/Account") ? "settings" : "learn";
    }

    public async Task<MenuModel> GetAsync()
    {
        if (_model is not null)
        {
            return _model;
        }

        var learners = await LearnerService.ListAsync(db, me.RequiredId);
        var current = learners.FirstOrDefault(l => l.IsCurrent) ?? learners.FirstOrDefault();
        return _model = new MenuModel { Current = current, Learners = learners, Due = current is null ? 0 : await StudyService.DueAsync(db, current) };
    }
}
