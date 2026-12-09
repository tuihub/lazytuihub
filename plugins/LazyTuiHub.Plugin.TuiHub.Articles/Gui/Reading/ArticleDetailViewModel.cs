using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;
using LazyTuiHub.Plugin.TuiHub.Articles.Frontend;
using LazyTuiHub.Sdk.Avalonia;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed partial class ArticleDetailViewModel : DesktopViewModel
{
    private readonly ArticleOperations articles;
    private readonly IDesktopPlatformService platform;
    private readonly IToastService toasts;
    private readonly IMessenger messenger;

    public ArticleDetailViewModel(
        ArticleOperations articles,
        IDesktopPlatformService platform,
        IToastService toasts,
        IMessenger messenger,
        RunDesktopOperation run,
        ILogger logger
    )
        : base(run, logger)
    {
        this.articles = articles;
        this.platform = platform;
        this.toasts = toasts;
        this.messenger = messenger;
        messenger.Register<ArticleSelected>(this, (recipient, message) =>
            ((ArticleDetailViewModel)recipient).Select(message.Article)
        );
        messenger.Register<ArticleReadStateChanged>(this, (recipient, message) =>
        {
            var model = (ArticleDetailViewModel)recipient;
            if (string.Equals(model.SelectedArticle?.Article.Name, message.Article.Name, StringComparison.Ordinal))
            {
                model.SelectedArticle!.Article = message.Article;
                model.NotifyArticleState();
            }
        });
    }

    [
        ObservableProperty,
        NotifyPropertyChangedFor(nameof(HasSelection)),
        NotifyPropertyChangedFor(nameof(SourceTitle)),
        NotifyPropertyChangedFor(nameof(Title)),
        NotifyPropertyChangedFor(nameof(PublishedAt))
    ]
    private ArticleCardModel? selectedArticle;

    [ObservableProperty]
    private IReadOnlyList<ArticleBlock> blocks = [];
    public bool HasSelection => SelectedArticle is not null;
    public string SourceTitle => SelectedArticle?.SourceTitle ?? string.Empty;
    public string Title => SelectedArticle?.Title ?? string.Empty;
    public string PublishedAt =>
        SelectedArticle?.Article.PublishTime?.ToDateTime().ToLocalTime().ToString("f", CultureInfo.CurrentCulture)
        ?? string.Empty;
    public string ReadAction => SelectedArticle?.IsUnread == true ? "Mark read" : "Mark unread";
    public UniversalSymbol ReadIcon =>
        SelectedArticle?.IsUnread == true ? UniversalSymbol.MailRead : UniversalSymbol.MailUnread;

    private bool CanToggleRead() => SelectedArticle?.Article.CanChangeReadState == true;

    private bool CanOpenOriginal() => HtmlArticleSanitizer.HttpUri(SelectedArticle?.Article.Uri) is not null;

    private void Select(ArticleCardModel? article)
    {
        var changed =
            !string.Equals(SelectedArticle?.Article.Name, article?.Article.Name, StringComparison.Ordinal)
            || !string.Equals(SelectedArticle?.Article.Content, article?.Article.Content, StringComparison.Ordinal);
        SelectedArticle = article;
        if (changed)
            Blocks = article is null ? [] : HtmlArticleSanitizer.Project(article.Article.Content, article.Article.Uri);
        NotifyArticleState();
    }

    private void NotifyArticleState()
    {
        OnPropertyChanged(nameof(ReadAction));
        OnPropertyChanged(nameof(ReadIcon));
        ToggleReadCommand.NotifyCanExecuteChanged();
        OpenOriginalCommand.NotifyCanExecuteChanged();
        CopyLinkCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanToggleRead))]
    private Task ToggleReadAsync() =>
        ExecuteTrackedAsync(async token =>
        {
            if (SelectedArticle is not { } selected)
                return;
            var updated = selected.IsUnread
                ? await articles.Read(selected.Article.Name, token)
                : await articles.Unread(selected.Article.Name, token);
            messenger.Send(new ArticleReadStateChanged(updated));
            messenger.Send(new ReaderCatalogChanged());
        });

    [RelayCommand(CanExecute = nameof(CanOpenOriginal))]
    private Task OpenOriginalAsync() => OpenLinkAsync(HtmlArticleSanitizer.HttpUri(SelectedArticle?.Article.Uri));

    [RelayCommand]
    private Task OpenLinkAsync(Uri? uri) =>
        ExecuteTrackedAsync(async _ =>
        {
            if (HtmlArticleSanitizer.HttpUri(uri?.AbsoluteUri) is { } valid)
                await platform.OpenExternalUriAsync(valid);
        });

    [RelayCommand(CanExecute = nameof(CanOpenOriginal))]
    private Task CopyLinkAsync() => CopyCodeAsync(SelectedArticle?.Article.Uri ?? string.Empty);

    [RelayCommand]
    private Task CopyCodeAsync(string text) =>
        ExecuteTrackedAsync(async _ =>
        {
            await platform.SetClipboardTextAsync(text);
            toasts.Show("Copied to clipboard");
        });
}
