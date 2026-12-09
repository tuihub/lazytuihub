namespace LazyTuiHub.Sdk.Avalonia;

public interface IWorkspaceViewModel : IWorkspaceRefreshable
{
    Task InitializeAsync();
}
