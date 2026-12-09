using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using LazyTuiHub.Sdk.Avalonia;

namespace LazyTuiHub.Desktop;

public sealed class DesktopPlatformService(Window owner) : IDesktopPlatformService
{
    public async Task OpenExternalUriAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (
            !uri.IsAbsoluteUri
            || (
                !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            )
        )
            throw new ArgumentException("Only HTTP and HTTPS links can be opened.", nameof(uri));
        var opened = await Dispatcher.UIThread.InvokeAsync(() => owner.Launcher.LaunchUriAsync(uri));
        if (!opened)
            throw new InvalidOperationException("The system could not open the link.");
    }

    public async Task SetClipboardTextAsync(string text) =>
        await Dispatcher.UIThread.InvokeAsync(() =>
            owner.Clipboard?.SetTextAsync(text)
            ?? throw new InvalidOperationException("The system clipboard is unavailable.")
        );

    public async Task<string?> PickFolderAsync(string? title = null) =>
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var items = await owner.StorageProvider.OpenFolderPickerAsync(
                new() { Title = title, AllowMultiple = false }
            );
            try
            {
                return items.Count == 0 ? null : items[0].TryGetLocalPath();
            }
            finally
            {
                foreach (var item in items)
                    item.Dispose();
            }
        });

    public async Task<string?> PickFileAsync(
        string? title = null,
        IReadOnlyList<string>? extensions = null,
        CancellationToken cancellationToken = default
    ) =>
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var items = await owner.StorageProvider.OpenFilePickerAsync(
                new()
                {
                    Title = title,
                    AllowMultiple = false,
                    FileTypeFilter = FileTypes(extensions),
                }
            );
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                return items.Count == 0 ? null : items[0].TryGetLocalPath();
            }
            finally
            {
                foreach (var item in items)
                    item.Dispose();
            }
        });

    public async Task<string?> SaveFileAsync(
        string? title = null,
        string? suggestedName = null,
        IReadOnlyList<string>? extensions = null,
        CancellationToken cancellationToken = default
    ) =>
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var item = await owner.StorageProvider.SaveFilePickerAsync(
                new()
                {
                    Title = title,
                    SuggestedFileName = suggestedName,
                    FileTypeChoices = FileTypes(extensions),
                    DefaultExtension = extensions is { Count: > 0 } ? extensions[0].TrimStart('*', '.') : null,
                }
            );
            cancellationToken.ThrowIfCancellationRequested();
            return item?.TryGetLocalPath();
        });

    private static IReadOnlyList<FilePickerFileType>? FileTypes(IReadOnlyList<string>? extensions) =>
        extensions is { Count: > 0 }
            ?
            [
                new("Supported files")
                {
                    Patterns = extensions
                        .Select(extension => extension.StartsWith('*') ? extension : "*." + extension.TrimStart('.'))
                        .ToArray(),
                },
            ]
            : null;
}
