using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;
using LazyTuiHub.Sdk.Avalonia;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Subscriptions;

internal sealed partial class SubscriptionFormViewModel : DesktopViewModel
{
    private readonly IArticleSources sources;
    private readonly Func<string, bool, Task> onSaved;
    private readonly Action onClose;
    private readonly FeedItemModel? source;

    public SubscriptionFormViewModel(
        IArticleSources sources,
        RunDesktopOperation run,
        ILogger logger,
        Func<string, bool, Task> onSaved,
        Action onClose,
        FeedItemModel? source = null
    )
        : base(run, logger)
    {
        this.sources = sources;
        this.onSaved = onSaved;
        this.onClose = onClose;
        this.source = source;
        FeedUrl = source?.Source?.Uri ?? string.Empty;
        DisplayName = source?.Title ?? string.Empty;
    }

    public bool IsRename => source is not null;
    public string Title => IsRename ? "Rename subscription" : "Add subscription";
    public string Description =>
        IsRename
            ? "Change how this subscription appears in your Reader sidebar."
            : "Follow a site by adding its RSS or Atom feed address.";
    public string FeedUrlDescription =>
        IsRename ? "The subscribed RSS or Atom feed address." : "Paste an RSS or Atom feed address (HTTP or HTTPS).";
    public string SubmitText => IsRename ? "Save" : "Subscribe";

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    private string feedUrl = string.Empty;

    [ObservableProperty]
    private string displayName = string.Empty;

    [ObservableProperty]
    private string? urlError;

    private bool CanSubmit() => IsRename || !string.IsNullOrWhiteSpace(FeedUrl);

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            UrlError = null;
            if (IsRename)
            {
                await sources.RenameAsync(source!.Name, DisplayName.Trim(), token);
                await onSaved(source.Name, false);
            }
            else
            {
                if (HtmlArticleSanitizer.HttpUri(FeedUrl.Trim()) is not { } uri)
                {
                    UrlError = "Enter a valid HTTP or HTTPS feed URL.";
                    return;
                }
                var name = await sources.SubscribeAsync(uri.AbsoluteUri, DisplayName.Trim(), token);
                await onSaved(name, true);
            }
        });

    [RelayCommand]
    private void Close()
    {
        if (!IsBusy)
            onClose();
    }
}
