namespace LazyTuiHub.Sdk.Avalonia;

/// <summary>Refreshes already-open workspace views after a write, including a write that completed partially.</summary>
public interface IDesktopWorkspaceNotifications
{
    Task NotifyChangedAsync(IReadOnlySet<string> changedGroups);
}
