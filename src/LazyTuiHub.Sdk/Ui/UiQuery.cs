namespace LazyTuiHub.Sdk.Ui;

public sealed record UiQuery(IReadOnlyDictionary<string, string> Filters, string Cursor, string Text = "")
{
    public string Filter(string name) => Filters.GetValueOrDefault(name) ?? string.Empty;
}
