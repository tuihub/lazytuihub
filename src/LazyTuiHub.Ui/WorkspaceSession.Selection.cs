using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed partial class WorkspaceSession
{
    private void UpdateRows(bool refresh = false)
    {
        var old = SelectedItem;
        var index = old is null
            ? 0
            : State.Content.Items.TakeWhile(row => !string.Equals(row.Id, old, StringComparison.Ordinal)).Count();
        var visible =
            State.Search.Length == 0 || (State.Page is { } page && router.Resolve(page).SearchesCollection)
                ? rows
                : rows.Where(row =>
                        row.Title.Contains(State.Search, StringComparison.CurrentCultureIgnoreCase)
                        || row.Subtitle.Contains(State.Search, StringComparison.CurrentCultureIgnoreCase)
                    )
                    .ToArray();
        State = State with { Content = State.Content with { Items = visible } };
        var keys = VisibleSelection(State.Selection);
        if (keys.Length == 0 && old is not null && old.Equals(retainedItem, StringComparison.Ordinal))
            keys = [old];
        if (keys.Length == 0 && State.Content.SelectionActions is null && visible.Count != 0)
            keys = [visible[Math.Min(index, visible.Count - 1)].Id];
        State = State with { Selection = keys };
        if (refresh || !string.Equals(old, SelectedItem, StringComparison.Ordinal))
            Inspect(string.Equals(old, SelectedItem, StringComparison.Ordinal));
    }

    private string[] VisibleSelection(IEnumerable<string> keys)
    {
        var selected = keys.ToHashSet(StringComparer.Ordinal);
        return State.Content.Items.Where(row => selected.Contains(row.Id)).Select(row => row.Id).ToArray();
    }

    public void Select(IEnumerable<string> keys)
    {
        var selection = VisibleSelection(keys);
        if (
            selection.SequenceEqual(State.Selection, StringComparer.Ordinal)
            || (selection.Length == 0 && State.Content.SelectionActions is null)
        )
            return;
        retainedItem = null;
        selectionRevision++;
        State = State with { Selection = selection };
        Inspect();
        Publish();
    }

    private void Inspect(bool keepBody = false)
    {
        jobs.Cancel("inspect");
        if (!keepBody)
            State = State with { Detail = null, ResultText = null };
        if (State.Page is not { } id || SelectedItem is not { } item)
            return;
        var plugin = router.Resolve(id);
        jobs.Run(
            "inspect",
            ct => plugin.InspectAsync(item, ct),
            detail =>
            {
                State = State with { Detail = detail };
                Publish();
            },
            error => SetError(State, error)
        );
    }

    public void Batch(string action)
    {
        if (
            State.Applying
            || State.Selection.Count == 0
            || State.Page is not { } id
            || router.Resolve(id) is not IBatchWorkspace plugin
        )
            return;
        var selected = State.Selection;
        var revision = selectionRevision;
        State = State with { Applying = true };
        Publish();
        jobs.Run(
            "batch",
            ct => plugin.ApplyAsync(action, selected, ct),
            outcome =>
            {
                State = State with { Applying = false, Notice = outcome.Notice };
                if (outcome.Select is not null && revision == selectionRevision)
                    Select(outcome.Select);
                Load();
            },
            error => SetError(State with { Applying = false }, error)
        );
    }
}
