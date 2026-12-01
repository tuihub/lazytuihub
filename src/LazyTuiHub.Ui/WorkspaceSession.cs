using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed partial class WorkspaceSession
{
    private readonly Action<Uri>? openBrowser;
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

    public WorkspaceSession(
        WorkspaceRouter router,
        DesktopSession lifetime,
        Action<Action> dispatch,
        Action<Uri>? openBrowser = null
    )
    {
        this.openBrowser = openBrowser;
        this.router = router;
        this.dispatch = dispatch;
        jobs = new(lifetime, dispatch);
    }

    public WorkspaceState State { get; private set; } = new();
    public event EventHandler? Changed;
    public event EventHandler? ActionCompleted;

    public void ReportError(string message) => SetError(State, message);

    public void Close()
    {
        retainedItem = null;
        observation++;
        jobs.CancelAll();
        State = State with { Loading = false, Applying = false, Submitting = false, Form = null, FormError = "" };
    }

    public void ConnectionChanged(string status)
    {
        State = State with { Connection = status };
        Publish();
    }

    public void Navigate(bool resume = false)
    {
        var previous = State.Page;
        if (resume && previous is not null)
            bookmarks[previous] = new(State.Search, State.Choices, State.Selection);
        else
            bookmarks.Clear();
        Close();
        rows = [];
        State = new() { Destinations = router.Navigation() };
        if (State.Destinations.Count > 0)
            Open(
                resume && State.Destinations.Any(d => d.Id.Equals(previous, StringComparison.Ordinal))
                    ? previous!
                    : State.Destinations[0].Id
            );
        else
            Publish();
    }

    private string? navigationAction;
    private string? retainedItem;

    public void OpenAction(string id, IReadOnlyDictionary<string, string> filters, string action)
    {
        Open(id, filters);
        if (id.Equals(State.Page, StringComparison.Ordinal))
            navigationAction = action;
    }

    public void Open(string id, IReadOnlyDictionary<string, string>? filters = null, bool clearSearch = false)
    {
        navigationAction = null;
        retainedItem = null;
        if (!State.Destinations.Any(link => string.Equals(link.Id, id, StringComparison.Ordinal)))
            return;
        if (id.Equals(State.Page, StringComparison.Ordinal))
        {
            if (filters is not null)
            {
                State = State with { Choices = filters, Search = clearSearch ? "" : State.Search };
                Load();
            }
            return;
        }
        if (State.Page is { } previous)
            bookmarks[previous] = new(State.Search, State.Choices, State.Selection);
        jobs.CancelAll();
        rows = [];
        State = new()
        {
            Destinations = State.Destinations,
            Connection = State.Connection,
            Page = id,
            ReturnToList = State.ReturnToList,
        };
        if (bookmarks.TryGetValue(id, out var bookmark))
            State = State with { Search = bookmark.Search, Choices = bookmark.Filters, Selection = bookmark.Selection };
        if (filters is not null)
            State = State with { Choices = filters };
        Load();
    }

    public void Search(string value)
    {
        if (string.Equals(State.Search, value, StringComparison.Ordinal))
            return;
        navigationAction = null;
        retainedItem = null;
        State = State with { Search = value };
        if (State.Page is { } id && router.Resolve(id).SearchesCollection)
            Load();
        else
        {
            UpdateRows();
            Publish();
        }
    }

    public void Filter(string id, string value)
    {
        if (string.Equals(State.Choices.GetValueOrDefault(id), value, StringComparison.Ordinal))
            return;
        navigationAction = null;
        retainedItem = null;
        jobs.Cancel("batch");
        State = State with
        {
            Choices = new Dictionary<string, string>(State.Choices, StringComparer.Ordinal) { [id] = value },
            Applying = false,
        };
        Load();
    }

    public void Load(bool append = false, bool retainDetail = false)
    {
        if (State.Page is not { } id || (append && (State.Loading || string.IsNullOrEmpty(State.Content.Next))))
            return;
        if (retainDetail)
            retainedItem = SelectedItem;
        var plugin = router.Resolve(id);
        var query = new UiQuery(State.Choices, append ? State.Content.Next ?? "" : "", State.Search);
        var revision = ++observation;
        jobs.Cancel("observe");
        State = State with
        {
            Loading = true,
            Notice = State.RetryAppend is null ? State.Notice : "",
            RetryAppend = null,
        };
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
                var groups = content.Filters?.Where(f => f.Sidebar).ToArray();
                if (groups is { Length: > 0 })
                    State = State with
                    {
                        Destinations = State
                            .Destinations.Select(d =>
                                d.Id.Equals(id, StringComparison.Ordinal) ? d with { Groups = groups } : d
                            )
                            .ToArray(),
                    };
                UpdateRows(refresh: !append);
                Publish();
                if (navigationAction is { } action)
                {
                    navigationAction = null;
                    Perform(action, "");
                }
                Observe(plugin, query with { Cursor = "" }, revision);
            },
            error =>
            {
                navigationAction = null;
                SetError(State with { Loading = false, RetryAppend = append }, error);
            }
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
