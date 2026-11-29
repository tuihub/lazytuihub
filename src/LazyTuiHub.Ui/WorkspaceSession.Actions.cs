using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed partial class WorkspaceSession
{
    public void Perform(string actionId, string item)
    {
        if (State.Form is not null || State.Submitting)
            return;
        var actions = item.Length == 0 ? State.Content.Actions : State.Detail?.Actions;
        var action = actions?.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, actionId, StringComparison.Ordinal)
        );
        if (action is null)
            return;
        if (action.Fields is { Count: > 0 } || action.DataLossNotice is not null)
        {
            State = State with { Form = new(++formId, action, item), FormError = "" };
            Publish();
        }
        else
            Invoke(action, item, State.Choices);
    }

    public void Dismiss()
    {
        jobs.Cancel("invoke");
        State = State with { Form = null, FormError = "", Submitting = false };
        Publish();
    }

    public void Submit(IReadOnlyDictionary<string, string> values)
    {
        if (State.Form is not { } form || State.Submitting)
            return;
        var fields = new Dictionary<string, string>(State.Choices, StringComparer.Ordinal);
        foreach (var field in values)
            fields[field.Key] = field.Value;
        Invoke(form.Action, form.Item, fields);
    }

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
            ct => plugin.InvokeAsync(action.Id, item, fields, ct),
            message =>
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
                        ResultText = string.Equals(SelectedItem, item, StringComparison.Ordinal) ? message : null,
                    };
                    Publish();
                }
                else
                {
                    State = State with { Notice = message };
                    Load();
                }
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
