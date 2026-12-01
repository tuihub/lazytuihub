using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed class WorkspaceRouter(Func<IEnumerable<WorkspaceDestination>> destinations)
{
    private Dictionary<string, WorkspaceDestination> available = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IWorkspacePage> opened = new(StringComparer.Ordinal);

    internal WorkspaceLink[] Navigation()
    {
        opened.Clear();
        available = destinations().ToDictionary(page => page.Id, StringComparer.Ordinal);
        return available
            .Values.Select(page => new WorkspaceLink(page.Id, page.Title, page.Icon, Resolve(page.Id).Navigation))
            .ToArray();
    }

    public IWorkspacePage Resolve(string id)
    {
        if (!opened.TryGetValue(id, out var page))
            opened[id] = page = available[id].Open();
        return page;
    }

    internal bool Contains(string id) => available.ContainsKey(id);

    internal bool DisplaysActionResult(string id) => available[id].DisplayActionResult;
}
