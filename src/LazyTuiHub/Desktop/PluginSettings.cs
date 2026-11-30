using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Desktop;

internal sealed class PluginSettings(PluginOperations plugins) : IWorkspacePage
{
    public Task<UiPageContent> LoadAsync(UiQuery query, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var records = plugins
            .Status()
            .Select(p =>
            {
                var action = p.Saved.Enabled
                    ? new UiAction("disable", "Disable on Next Launch")
                    : new UiAction("enable", "Enable on Next Launch");
                return new UiRecord(
                    p.Saved.Spec.Id,
                    p.Saved.Spec.Name,
                    (p.Saved.Spec.Required, p.Saved.Enabled) switch
                    {
                        (true, _) => "Required",
                        (_, true) => "Enabled on next launch",
                        _ => "Disabled on next launch",
                    },
                    p.Saved.Spec.Required ? [] : [action],
                    p.Saved.Spec.Required ? "lock.fill" : "puzzlepiece.extension"
                );
            })
            .ToArray();
        return Task.FromResult(new UiPageContent([], "No plugins.", Sections: [new("Installed plugins", records)]));
    }

    public Task<UiDetail> InspectAsync(string item, CancellationToken token) =>
        throw new NotSupportedException("Plugin settings expose their actions on each row.");

    public Task<string> InvokeAsync(
        string action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken token
    )
    {
        token.ThrowIfCancellationRequested();
        plugins.SetEnabled(item, action is "enable");
        return Task.FromResult("The change takes effect on next launch.");
    }
}
