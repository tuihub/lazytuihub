using LazyTuiHub.Interaction;
using LazyTuiHub.Plugins;
using LazyTuiHub.Sdk.Ui;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Desktop.Mac;

internal sealed class WorkspaceRouter(IServiceProvider services)
{
    private readonly Lock sync = new();
    private readonly Dictionary<string, IWorkspacePage> pagesById = new(StringComparer.Ordinal);

    public void Reset()
    {
        lock (sync)
            pagesById.Clear();
    }

    public IWorkspacePage Resolve(string id)
    {
        lock (sync)
        {
            var destination = Destinations().First(p => string.Equals(p.Id, id, StringComparison.Ordinal));
            if (!pagesById.TryGetValue(id, out var page))
                pagesById[id] = page = destination.Open();
            return page;
        }
    }

    private IEnumerable<WorkspaceDestination> Destinations()
    {
        var catalog = services.GetRequiredService<CapabilityCatalog>();
        var runtime = services.GetService<PluginRuntime>();
        var signedOut = services.GetService<ClientSession>() is { Token: null };
        if (runtime is not null && signedOut)
        {
            yield return new("operations", "Sign In", "ActionIconAccount", () =>
                new OperationsWorkspace(catalog, "access")
            );
            yield break;
        }
        var pages = runtime?.ActivePages.Select(p => (p.Owner, p.Page.Id, p.Page.Title, Icon: p.Page.IconResource))
            ?? services.GetServices<RemotePage>().Select(p => (p.Owner, p.Id, p.Title, Icon: (string?)p.Icon));
        foreach (var (owner, id, title, icon) in pages)
            yield return new(owner + "/" + id, title, icon, () =>
                services.GetRequiredKeyedService<IWorkspacePage>((owner, id))
            );
        if (signedOut)
            yield return new("signin", "Sign In", "ActionIconAccount", () =>
                new OperationsWorkspace(catalog, "access")
            );
        yield return new("operations", "Operations", "ActionIconSearch", () => new OperationsWorkspace(catalog, null));
    }

    internal async Task<object> DispatchAsync(WorkspaceRequest request, Action<object> update, CancellationToken token)
    {
        var destinations = Destinations();
        if (request.Kind is "navigation")
            return destinations
                .Select(p => new
                {
                    p.Id,
                    p.Title,
                    p.Icon,
                })
                .ToArray();
        var page = Resolve(request.Page);
        return request.Kind switch
        {
            "load" => await page.LoadAsync(new(request.Fields, request.Cursor), token),
            "batch" when page is IBatchWorkspace batch => await batch.ApplyAsync(
                request.Action,
                request.Selected,
                token
            ),
            "observe" => await ObserveAsync(page, request, update, token),
            "inspect" => await page.InspectAsync(request.Item, token),
            "invoke" => await page.InvokeAsync(request.Action, request.Item, request.Fields, token),
            _ => throw new ArgumentException("Unknown workspace request.", nameof(request)),
        };
    }

    private static async Task<bool> ObserveAsync(
        IWorkspacePage page,
        WorkspaceRequest request,
        Action<object> update,
        CancellationToken token
    )
    {
        if (page is IObservableWorkspace observable)
        {
            await foreach (
                var rows in observable.ObserveAsync(new(request.Fields, request.Cursor), token).WithCancellation(token)
            )
                update(rows);
        }
        return true;
    }
}
