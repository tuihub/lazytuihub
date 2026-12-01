using System.Text.Json;

namespace LazyTuiHub.Sdk.Ui;

public sealed record UiQuery(IReadOnlyDictionary<string, string> Filters, string Cursor, string Text = "")
{
    public IReadOnlyList<string> Selection(string id) =>
        Filters.TryGetValue(id, out var value) && value.Length > 0
            ? JsonSerializer.Deserialize<string[]>(value) ?? []
            : [];

    public string Filter(string name) => Filters.GetValueOrDefault(name) ?? string.Empty;
}
