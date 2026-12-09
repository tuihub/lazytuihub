using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop.Settings;

public sealed class SettingsSection(
    string id,
    string title,
    string group,
    UniversalSymbol icon,
    Func<object> create,
    bool startsGroup = false
)
{
    private object? content;
    public string Id { get; } = id;
    public string Title { get; } = title;
    public string Group { get; } = group;
    public UniversalSymbol Icon { get; } = icon;
    public string? GroupHeader => startsGroup ? Group : null;
    public bool HasGroupHeader => startsGroup;
    public object Content => content ??= create();
    public object? CreatedContent => content;
}
