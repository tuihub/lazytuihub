using Avalonia.Controls;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop;

public sealed class DesktopWorkspaceViews : IAsyncDisposable
{
    private readonly Dictionary<string, Task<Control>> views = new(StringComparer.Ordinal);
    private readonly List<object> owned = [];

    internal void Own(object value) => owned.Add(value);

    public Task<Control> ResolveAsync(string key, Func<Control> create)
    {
        if (views.TryGetValue(key, out var existing) && !existing.IsFaulted && !existing.IsCanceled)
            return existing;
        var loading = LoadAsync(key, create);
        views[key] = loading;
        return loading;
    }

    private async Task<Control> LoadAsync(string key, Func<Control> create)
    {
        try
        {
            var view = create();
            if (view.DataContext is IWorkspaceViewModel model)
                await model.InitializeAsync();
            return view;
        }
        catch
        {
            views.Remove(key);
            throw;
        }
    }

    public async Task RefreshAsync(IReadOnlySet<string> groups)
    {
        foreach (var loading in views.Values.ToArray())
        {
            var view = await loading;
            var refreshable = view.DataContext as IWorkspaceRefreshable ?? view as IWorkspaceRefreshable;
            if (refreshable is not null)
                await refreshable.RefreshAsync(groups);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var loading in views.Values)
        {
            if (!loading.IsCompletedSuccessfully)
                continue;
            var view = await loading;
            await DisposeObjectAsync(view);
            view.DataContext = null;
        }
        foreach (var value in owned)
            await DisposeObjectAsync(value);
        owned.Clear();
        views.Clear();
    }

    private static async ValueTask DisposeObjectAsync(object? value)
    {
        if (value is IAsyncDisposable asynchronous)
            await asynchronous.DisposeAsync();
        else if (value is IDisposable synchronous)
            synchronous.Dispose();
    }
}
