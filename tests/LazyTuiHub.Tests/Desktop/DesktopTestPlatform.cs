using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Tests;

internal sealed class DesktopTestPlatform : IDesktopPlatformService, IDesktopNavigationService
{
    internal List<Uri> OpenedUris { get; } = [];
    internal string? Clipboard { get; private set; }
    internal string? PickedFolder { get; set; }

    public Task OpenExternalUriAsync(Uri uri)
    {
        OpenedUris.Add(uri);
        return Task.CompletedTask;
    }

    public Task SetClipboardTextAsync(string text)
    {
        Clipboard = text;
        return Task.CompletedTask;
    }

    public Task<string?> PickFolderAsync(string? title = null) => Task.FromResult(PickedFolder);

    public Task<string?> PickFileAsync(
        string? title = null,
        IReadOnlyList<string>? extensions = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<string?>(null);

    public Task<string?> SaveFileAsync(
        string? title = null,
        string? suggestedName = null,
        IReadOnlyList<string>? extensions = null,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<string?>(null);

    public Task<bool> NavigateAsync(string moduleId) => Task.FromResult(false);
}
