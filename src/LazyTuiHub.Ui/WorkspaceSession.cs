using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed partial class WorkspaceSession
{
    private readonly WorkspaceRouter router;
    private readonly WorkspaceJobs jobs;
    private readonly Action<Action> dispatch;
    private readonly Dictionary<string, Bookmark> bookmarks = new(StringComparer.Ordinal);
    private IReadOnlyList<UiItem> rows = [];
    private long selectionRevision;
    private long formId;
    private long observation;
    private string? SelectedItem => State.Selection.Count == 0 ? null : State.Selection[0];

    private sealed record Bookmark(
        string Search,
        IReadOnlyDictionary<string, string> Filters,
        IReadOnlyList<string> Selection
    );

    public WorkspaceSession(WorkspaceRouter router, DesktopSession lifetime, Action<Action> dispatch)
    {
        this.router = router;
        this.dispatch = dispatch;
        jobs = new(lifetime, dispatch);
    }

    public WorkspaceState State { get; private set; } = new();
    public event EventHandler? Changed;

    public void ReportError(string message) => SetError(State, message);

    public void Close()
    {
        observation++;
        jobs.CancelAll();
    }

    public void Navigate()
    {
        Close();
        bookmarks.Clear();
        rows = [];
        State = new() { Destinations = router.Navigation() };
        if (State.Destinations.Count > 0)
            Open(State.Destinations[0].Id);
        else
            Publish();
    }

    public void Open(string id)
    {
        if (
            string.Equals(id, State.Page, StringComparison.Ordinal)
            || !State.Destinations.Any(link => string.Equals(link.Id, id, StringComparison.Ordinal))
        )
            return;
        if (State.Page is { } previous)
            bookmarks[previous] = new(State.Search, State.Choices, State.Selection);
        jobs.CancelAll();
        rows = [];
        State = new()
        {
            Destinations = State.Destinations,
            Page = id,
            ReturnToList = State.ReturnToList,
        };
        if (bookmarks.TryGetValue(id, out var bookmark))
            State = State with { Search = bookmark.Search, Choices = bookmark.Filters, Selection = bookmark.Selection };
        Load();
    }

    public void Search(string value)
    {
        if (string.Equals(State.Search, value, StringComparison.Ordinal))
            return;
        State = State with { Search = value };
        UpdateRows();
        Publish();
    }

    public void Filter(string id, string value)
    {
        if (string.Equals(State.Choices.GetValueOrDefault(id), value, StringComparison.Ordinal))
            return;
        jobs.Cancel("batch");
        State = State with
        {
            Choices = new Dictionary<string, string>(State.Choices, StringComparer.Ordinal) { [id] = value },
            Applying = false,
        };
        Load();
    }

    public void Load(bool append = false)
    {
        if (State.Page is not { } id)
            return;
        var plugin = router.Resolve(id);
        var query = new UiQuery(State.Choices, append ? State.Content.Next ?? "" : "");
        var revision = ++observation;
        jobs.Cancel("observe");
        State = State with { Loading = true };
        Publish();
        jobs.Run(
            "load",
            ct => plugin.LoadAsync(query, ct),
            content =>
            {
                rows = append
                    ? rows.Concat(content.Items).DistinctBy(row => row.Id, StringComparer.Ordinal).ToArray()
                    : content.Items;
                State = State with { Loading = false, Content = content with { Items = State.Content.Items } };
                UpdateRows(refresh: true);
                Publish();
                Observe(plugin, query with { Cursor = "" }, revision);
            },
            error => SetError(State with { Loading = false }, error)
        );
    }

    private void Observe(IWorkspacePage plugin, UiQuery query, long revision)
    {
        if (plugin is not IObservableWorkspace stream)
            return;
        jobs.Run(
            "observe",
            async ct =>
            {
                await foreach (var update in stream.ObserveAsync(query, ct).WithCancellation(ct).ConfigureAwait(false))
                    dispatch(() =>
                    {
                        if (revision != observation || ct.IsCancellationRequested)
                            return;
                        rows = update;
                        UpdateRows();
                        Publish();
                    });
                return true;
            },
            _ => { },
            error => SetError(State, error)
        );
    }

    private void Publish() => Changed?.Invoke(this, EventArgs.Empty);

    private void SetError(WorkspaceState state, string error)
    {
        State = state with { Notice = error };
        Publish();
    }
}
