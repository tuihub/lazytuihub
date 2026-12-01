using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Ui;

public sealed partial class WorkspaceSession
{
    public IWorkspacePage? CurrentPage => State.Page is { } page ? router.Resolve(page) : null;

    public WorkspaceRouter CreateWindowRouter(string page, string key, string title)
    {
        if (!string.Equals(page, State.Page, StringComparison.Ordinal) || CurrentPage is not IWorkspaceWindows)
            throw new InvalidOperationException("This page does not provide a secondary window.");
        return new WorkspaceRouter(() =>
            router.Contains(page) && router.Resolve(page) is IWorkspaceWindows windows
                ? [new WorkspaceDestination(key, title, null, () => windows.OpenWindow(key))]
                : []
        );
    }

    private UiAction? FindComponentAction(string id, string item)
    {
        var components = State.Content.Document?.Sections.SelectMany(section =>
            section.Content.Concat(section.Controls ?? []).SelectMany(component => component.DescendantsAndSelf())
        )
            ?? [];
        foreach (var component in components)
        {
            IEnumerable<UiAction> actions = component switch
            {
                UiToast { Retry: { } retry } when item.Length == 0 => [retry],
                UiNotice { Action: { } notice } when item.Length == 0 => [notice],
                UiEmptyState empty when item.Length == 0 => new[]
                {
                    empty.Action,
                    empty.SecondaryAction,
                }.OfType<UiAction>(),
                UiButton button when item.Length == 0 => [button.Action],
                UiMenu menu when item.Length == 0 => menu.Actions,
                UiActionGroup group when item.Length == 0 => GroupActions(group),
                UiRecordCard card when string.Equals(item, card.Record.Id, StringComparison.Ordinal) =>
                    card.Record.Actions ?? [],
                _ => [],
            };
            var action = actions.FirstOrDefault(candidate => string.Equals(candidate.Id, id, StringComparison.Ordinal));
            if (action is not null)
                return action;
        }
        return State.Detail?.Inspector is { } inspector && string.Equals(item, SelectedItem, StringComparison.Ordinal)
            ? GroupActions(inspector.Actions)
                .FirstOrDefault(action => string.Equals(action.Id, id, StringComparison.Ordinal))
            : null;
    }

    private static IEnumerable<UiAction> GroupActions(UiActionGroup group)
    {
        if (group.Primary is not null)
            yield return group.Primary;
        if (group.Frequent is not null)
            yield return group.Frequent;
        foreach (var action in group.More)
            yield return action;
    }
}
