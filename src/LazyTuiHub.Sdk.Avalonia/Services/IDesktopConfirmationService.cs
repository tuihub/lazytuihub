namespace LazyTuiHub.Sdk.Avalonia;

public interface IDesktopConfirmationService
{
    Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText = "Continue",
        bool destructive = false,
        CancellationToken cancellationToken = default
    );
}
