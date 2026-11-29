namespace LazyTuiHub.Sdk.Ui;

public sealed record UiQuery(IReadOnlyDictionary<string, string> Filters, string Cursor)
{
    public string Filter(string name) => Filters.GetValueOrDefault(name) ?? string.Empty;
}
