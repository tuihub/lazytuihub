namespace LazyTuiHub.Sdk.Avalonia;

public interface IWorkspaceRefreshable
{
    Task RefreshAsync(IReadOnlySet<string> changedGroups);
}
