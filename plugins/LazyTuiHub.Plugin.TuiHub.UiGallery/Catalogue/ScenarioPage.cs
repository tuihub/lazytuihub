using System.Runtime.CompilerServices;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal sealed class ScenarioPage(
    UiPageContent content,
    IReadOnlyDictionary<string, UiDetail>? details = null,
    [CallerArgumentExpression(nameof(content))] string source = ""
) : IWorkspacePage
{
    public UiCode Usage { get; } = new(source);

    private UiPageContent page = content;
    private readonly Dictionary<string, UiDetail> bodies = new(
        details ?? new Dictionary<string, UiDetail>(StringComparer.Ordinal),
        StringComparer.Ordinal
    );
    public bool SearchesCollection => true;
    public IReadOnlyList<UiFilter> Navigation => page.Filters ?? [];

    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var rows = page
            .Items.Where(row => query.Filter("status") is not "unread" || row.Byline?.Unread == true)
            .Where(row =>
                query.Filter("status") is "" or "all" or "unread"
                || string.Equals(row.Byline?.Source, query.Filter("status"), StringComparison.Ordinal)
            )
            .Where(row => query.Filter("match") is not "missing" || row.Shelf?.NeedsMatch == true)
            .Where(row =>
                row.Title.Contains(query.Text, StringComparison.OrdinalIgnoreCase)
                || row.Shelf?.Aliases?.Any(a => a.Contains(query.Text, StringComparison.OrdinalIgnoreCase)) == true
            )
            .ToArray();
        return Task.FromResult(page with { Items = rows, Total = rows.Length });
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
        Task.FromResult(bodies.TryGetValue(item, out var body) ? body : new UiDetail(item, ""));

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        switch (action)
        {
            case "edit":
                if (item.Length == 0 && page.Items.Count > 0)
                    item = page.Items[0].Id;
                Edit(item, fields);
                break;
            case "add-source":
                var address = fields.GetValueOrDefault("address")?.Trim();
                if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                    throw new ArgumentException("Enter an HTTP or HTTPS feed URL.", nameof(fields));
                page = page with
                {
                    Filters = page
                        .Filters?.Select(f =>
                            string.Equals(f.AddSource?.Id, action, StringComparison.Ordinal)
                            && f.Choices.All(c => !string.Equals(c.CopyValue, address, StringComparison.Ordinal))
                                ? f with
                                {
                                    Choices = [.. f.Choices, new(address, uri.Host, CopyValue: address)],
                                }
                                : f
                        )
                        .ToArray(),
                };
                break;
            case "read":
                ToggleRead(item);
                break;
            case "connect":
            case "disconnect":
                SetConnection(item, action is "connect");
                break;
        }
        return Task.FromResult("Invoked " + action + " on " + item);
    }

    private void Edit(string item, IReadOnlyDictionary<string, string> fields)
    {
        var title = fields.GetValueOrDefault("title")?.Trim();
        if (string.IsNullOrEmpty(title))
            throw new ArgumentException("Enter a title.", nameof(fields));
        if (!bodies.TryGetValue(item, out var detail))
            return;

        UiAction UpdateFields(UiAction action) =>
            action.Role is "edit"
                ? action with
                {
                    Fields = action
                        .Fields?.Select(f => fields.TryGetValue(f.Id, out var value) ? f with { Value = value } : f)
                        .ToArray(),
                }
                : action;

        bodies[item] = detail with
        {
            Title = title,
            Text = fields.GetValueOrDefault("description") ?? detail.Text,
            Actions = detail.Actions?.Select(UpdateFields).ToArray(),
        };
        page = page with
        {
            Items = UpdateRow(item, row => row with { Title = title }),
            Actions = page.Actions?.Select(UpdateFields).ToArray(),
        };
    }

    private void ToggleRead(string item)
    {
        if (!bodies.TryGetValue(item, out var article) || article.Byline is not { } byline)
            return;
        var updated = byline with { Unread = !byline.Unread };
        bodies[item] = article with
        {
            Byline = updated,
            Actions =
            [
                new("read", updated.Unread ? "Mark Read" : "Mark Unread", RetainDetail: true, Role: "toggleRead"),
            ],
        };
        page = page with { Items = UpdateRow(item, row => row with { Byline = updated }) };
    }

    private UiItem[] UpdateRow(string id, Func<UiItem, UiItem> change) =>
        page.Items.Select(row => row.Id.Equals(id, StringComparison.Ordinal) ? change(row) : row).ToArray();

    private void SetConnection(string item, bool connected)
    {
        var next = connected ? new UiAction("disconnect", "Disconnect") : new UiAction("connect", "Connect");
        UiRecord Update(UiRecord record) =>
            record.Id.Equals(item, StringComparison.Ordinal)
                ? record with
                {
                    Connected = connected,
                    Actions = [next],
                }
                : record;
        page = page with
        {
            Sections = page
                .Sections?.Select(section => section with { Records = section.Records.Select(Update).ToArray() })
                .ToArray(),
        };
    }
}
