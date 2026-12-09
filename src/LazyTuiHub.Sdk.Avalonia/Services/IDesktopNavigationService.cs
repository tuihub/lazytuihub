namespace LazyTuiHub.Sdk.Avalonia;

public interface IDesktopNavigationService
{
    Task<bool> NavigateAsync(string moduleId);
}
