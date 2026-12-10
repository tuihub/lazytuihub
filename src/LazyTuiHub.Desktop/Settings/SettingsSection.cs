using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop.Settings;

public sealed class SettingsSection(string id, string title, string group, UniversalSymbol icon, Func<object> create)
{
    private object? content;
    public string Id { get; } = id;
    public string Title { get; } = title;
    public string Group { get; } = group;
    public UniversalSymbol Icon { get; } = icon;
    public object Content => content ??= create();
    public object? CreatedContent => content;

    public override string ToString() => Title;
}
