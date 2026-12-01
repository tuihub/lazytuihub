namespace LazyTuiHub.Sdk.Ui;

public sealed record UiPageLink(string Title, IReadOnlyDictionary<string, string> Filters, string? Description = null)
    : UiComponent
{
    public static UiPageLink ToFilter(string title, string filter, string value) =>
        new(title, new Dictionary<string, string>(StringComparer.Ordinal) { [filter] = value });
}
