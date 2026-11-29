namespace LazyTuiHub.Ui;

// The renderer delivers intents and completions on its UI dispatcher. Plugin work runs off that thread.
internal sealed class WorkspaceJobs(DesktopSession lifetime, Action<Action> dispatch)
{
    private readonly Dictionary<string, CancellationTokenSource> active = new(StringComparer.Ordinal);

    public void Cancel(string key)
    {
        if (active.Remove(key, out var cancel))
        {
            cancel.Cancel();
            cancel.Dispose();
        }
    }

    public void CancelAll()
    {
        foreach (var key in active.Keys.ToArray())
            Cancel(key);
    }

    public void Run<T>(string key, Func<CancellationToken, Task<T>> work, Action<T> done, Action<string> failed)
    {
        Cancel(key);
        var source = new CancellationTokenSource();
        active.Add(key, source);
        _ = lifetime.RunAsync(async stopping =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(source.Token, stopping);
            try
            {
                var result = await Task.Run(() => work(linked.Token), linked.Token).ConfigureAwait(false);
                Finish(() => done(result));
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            {
                // A newer request or window shutdown owns the next UI state.
            }
            catch (Exception error)
            {
                Finish(() => failed(error.GetBaseException().Message));
            }
        });
        void Finish(Action completion) =>
            dispatch(() =>
            {
                if (!ReferenceEquals(active.GetValueOrDefault(key), source))
                    return;
                active.Remove(key);
                source.Dispose();
                completion();
            });
    }
}
