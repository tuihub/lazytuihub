namespace LazyTuiHub.Sdk.Avalonia;

public interface IDesktopPlatformService
{
    Task OpenExternalUriAsync(Uri uri);
    Task SetClipboardTextAsync(string text);
    Task<string?> PickFolderAsync(string? title = null);
    Task<string?> PickFileAsync(
        string? title = null,
        IReadOnlyList<string>? extensions = null,
        CancellationToken cancellationToken = default
    );
    Task<string?> SaveFileAsync(
        string? title = null,
        string? suggestedName = null,
        IReadOnlyList<string>? extensions = null,
        CancellationToken cancellationToken = default
    );
}
