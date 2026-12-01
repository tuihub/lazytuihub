using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal sealed class GalleryPage : IWorkspacePage, IWorkspaceWindows, IWorkspaceLookup
{
    private const string GalleryTitle = "UI Gallery";
    internal const string Entry = "entry";
    private const string OverviewId = "overview";
    private static readonly Category[] Categories = Catalogue.Categories;
    private static readonly (Category Category, Sample Sample)[] Topics = Categories
        .SelectMany(c => c.Samples.Select(s => (c, s)))
        .ToArray();
    private static readonly UiFilter NavigationGroup = new(
        Entry,
        GalleryTitle,
        [
            new(OverviewId, "Overview", UiSymbols.Grid, Section: GalleryTitle),
            .. Topics.Select(t => new UiChoice(
                t.Sample.Id,
                t.Sample.Title,
                Section: t.Category.Title,
                Family: t.Category.Family
            )),
        ],
        Sidebar: true
    );
    private IReadOnlyDictionary<string, string> exampleFilters = new Dictionary<string, string>(StringComparer.Ordinal);
    public bool SearchesCollection => true;
    public IReadOnlyList<UiFilter> Navigation => [NavigationGroup];

    internal static UiPageLink Link(string id, string title) => UiPageLink.ToFilter(title, Entry, id);

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var search = query.Text.Trim();
        var index = Array.FindIndex(Topics, t =>
            string.Equals(t.Sample.Id, query.Filter(Entry), StringComparison.Ordinal)
        );
        var overview = Link(OverviewId, GalleryTitle);
        UiDocument document =
            search.Length != 0 || index < 0
                ? DirectoryPage(search, query.Filter("group"), overview)
                : ComponentPage(query, index, overview);
        return Task.FromResult(new UiPageContent([], "", Document: document));
    }

    private static UiDocument DirectoryPage(string search, string group, UiPageLink overview)
    {
        var sections = new List<UiComponentSection>();
        foreach (var category in Categories)
        {
            if (
                search.Length == 0
                && group.Length > 0
                && !string.Equals(category.Title, group, StringComparison.Ordinal)
            )
                continue;
            var links = category
                .Samples.Where(s =>
                    ($"{s.Title} {s.Contract.Name} {s.Id} {s.Purpose} {s.Aliases} {category.Title}").Contains(
                        search,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                .Select(s => Link(s.Id, s.Title) with { Description = s.Purpose })
                .ToArray();
            if (links.Length > 0)
                sections.Add(
                    new(category.Title, [], Links: links, Description: category.Purpose, Family: category.Family)
                );
        }
        if (search.Length > 0)
        {
            var summary = sections.Count == 0 ? $"No components match “{search}”." : $"Matches for “{search}”.";
            return new("Search results", summary, sections, new([overview], "Search results"));
        }
        if (group.Length > 0)
            return new(group, sections.FirstOrDefault()?.Description ?? "", sections, new([overview], group));
        return new(GalleryTitle, "Browse Universal components and explore their C# contracts.", sections, Cards: true);
    }

    private UiDocument ComponentPage(UiQuery query, int index, UiPageLink overview)
    {
        var (category, sample) = Topics[index];
        exampleFilters = query.Filters;
        var groupLink = new UiPageLink(
            category.Title,
            new Dictionary<string, string>(StringComparer.Ordinal) { [Entry] = OverviewId, ["group"] = category.Title }
        );
        static UiPageLink Neighbor(int i) => Link(Topics[i].Sample.Id, Topics[i].Sample.Title);
        return new(
            sample.Title,
            sample.Purpose,
            sample.Build(query),
            new([overview, groupLink], sample.Title),
            sample.Contract.Name,
            new(index > 0 ? Neighbor(index - 1) : null, index + 1 < Topics.Length ? Neighbor(index + 1) : null),
            Link(sample.Id, "Reset example")
        );
    }

    public IWorkspacePage OpenWindow(string key) =>
        Categories
            .SelectMany(c => c.Samples)
            .First(s => string.Equals(s.Id, key, StringComparison.Ordinal) && s.Open is not null)
            .Open!();

    public Task<IReadOnlyList<UiItem>> LookupAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        var term = fields.GetValueOrDefault("term") ?? "";
        string[] labels = ["Candidate A", "Candidate B", "Candidate C"];
        IReadOnlyList<UiItem> matches = labels
            .Where(label => label.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Select(label => new UiItem(label, label))
            .ToArray();
        return Task.FromResult(matches);
    }

    public async Task<UiActionResult> ExecuteAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        var updated = new Dictionary<string, string>(exampleFilters, StringComparer.Ordinal);
        token.ThrowIfCancellationRequested();
        if (action is "edit-value" && string.IsNullOrWhiteSpace(fields.GetValueOrDefault("value")))
            throw new InvalidOperationException("Enter a value before submitting.");
        var message = action switch
        {
            "edit-value" => "Submitted value · " + fields.GetValueOrDefault("value"),
            "find-candidate" => "Selected · " + fields.GetValueOrDefault("candidate"),
            _ => await InvokeAsync(action, item, fields, token),
        };
        if (action is "import")
            updated["create"] = "true";
        if (action is "create" or "clear" or "retry")
            updated[action] = "true";
        if (action is "clear-example")
            updated["cleared"] = "true";
        return new(message, updated);
    }

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(string.IsNullOrEmpty(item) ? "Invoked " + action : "Invoked " + action + " on " + item);
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token) => Task.FromResult(new UiDetail("", ""));
}
