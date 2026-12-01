using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed partial class WorkspaceSession
{
    public void Perform(string actionId, string item)
    {
        if (State.Form is not null || State.Submitting)
            return;
        var actions = item.Length == 0 ? State.Content.Actions : State.Detail?.Actions;
        if (item.Length > 0 && !item.Equals(SelectedItem, StringComparison.Ordinal))
            actions = State
                .Detail?.Sections?.SelectMany(s => s.Records)
                .FirstOrDefault(r => r.Id.Equals(item, StringComparison.Ordinal))
                ?.Actions;
        var action = actions?.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, actionId, StringComparison.Ordinal)
        );
        var rowAction = State
            .Content.Sections?.SelectMany(s => s.Records)
            .FirstOrDefault(r => r.Id.Equals(item, StringComparison.Ordinal))
            ?.Actions?.FirstOrDefault(a => a.Id.Equals(actionId, StringComparison.Ordinal));
        action = rowAction ?? action ?? FindComponentAction(actionId, item);
        if (action is not { Enabled: true })
            return;
        if (action.Fields is { Count: > 0 } || action.DataLossNotice is not null)
        {
            State = State with { Form = new(++formId, action, item), FormError = "" };
            Publish();
        }
        else
            Invoke(action, item, State.Choices);
    }

    public void Lookup(IReadOnlyDictionary<string, string> fields)
    {
        if (State.Form is not { } form || State.Page is not { } id || router.Resolve(id) is not IWorkspaceLookup plugin)
            return;
        State = State with { Form = form with { Searching = true, Candidates = [] }, FormError = "" };
        Publish();
        jobs.Run(
            "lookup",
            ct => plugin.LookupAsync(form.Action.Id, form.Item, fields, ct),
            items =>
            {
                if (State.Form?.Id != form.Id)
                    return;
                State = State with { Form = form with { Candidates = items } };
                Publish();
            },
            error =>
            {
                if (State.Form?.Id == form.Id)
                {
                    State = State with { Form = form with { Candidates = [] }, FormError = error };
                    Publish();
                }
            }
        );
    }

    public void Dismiss()
    {
        jobs.Cancel("lookup");
        jobs.Cancel("invoke");
        State = State with
        {
            Form = null,
            FormError = "",
            Submitting = false,
            ReturnToList = State.ReturnToList + (State.Form?.Action.Role is "edit" ? 1 : 0),
        };
        Publish();
    }

    public void Submit(IReadOnlyDictionary<string, string> values)
    {
        if (State.Form is not { } form || State.Submitting)
            return;
        var fields = new Dictionary<string, string>(State.Choices, StringComparer.Ordinal);
        fields["search"] = State.Search;
        foreach (var field in values)
            fields[field.Key] = field.Value;
        Invoke(form.Action, form.Item, fields);
    }

    private async Task<UiActionResult> ExecuteAsync(
        IWorkspacePage plugin,
        UiAction action,
        string item,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken ct
    ) =>
        plugin is IInteractiveWorkspaceAction interactive
            ? new UiActionResult(
                await interactive.RunAsync(
                    action.Id,
                    item,
                    fields,
                    uri =>
                        dispatch(() =>
                        {
                            if (!ct.IsCancellationRequested)
                                openBrowser?.Invoke(uri);
                        }),
                    ct
                )
            )
            : await plugin.ExecuteAsync(action.Id, item, fields, ct);

    private void Invoke(UiAction action, string item, IReadOnlyDictionary<string, string> fields)
    {
        if (State.Page is not { } id)
            return;
        var plugin = router.Resolve(id);
        var selection = selectionRevision;
        var origin = SelectedItem;
        State = State with { Submitting = true, FormError = "" };
        Publish();
        jobs.Run(
            "invoke",
            ct => ExecuteAsync(plugin, action, item, fields, ct),
            result =>
            {
                var restore =
                    State.Form is not null
                    && selectionRevision == selection
                    && string.Equals(origin, SelectedItem, StringComparison.Ordinal);
                State = State with
                {
                    Submitting = false,
                    Form = null,
                    ReturnToList = State.ReturnToList + (restore ? 1 : 0),
                };
                if (router.DisplaysActionResult(id))
                {
                    State = State with
                    {
                        Notice = "Completed.",
                        ResultText = string.Equals(SelectedItem, item, StringComparison.Ordinal) ? result.Notice : null,
                    };
                    Publish();
                }
                else
                {
                    State = State with { Notice = result.Notice, Choices = result.Filters ?? State.Choices };
                    if (result.Filters is not null)
                        State = State with { Selection = [], Detail = null };
                    if (result.SelectItem is { } selected && selectionRevision == selection)
                        State = State with { Selection = [selected], Detail = null, Search = "" };
                    Load(retainDetail: action.RetainDetail && selectionRevision == selection);
                }
                ActionCompleted?.Invoke(this, EventArgs.Empty);
            },
            error =>
            {
                State = State.Form is null
                    ? State with
                    {
                        Submitting = false,
                        Notice = error,
                    }
                    : State with
                    {
                        Submitting = false,
                        FormError = error,
                    };
                Publish();
            }
        );
    }
}
