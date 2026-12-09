using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Humanizer;
using LazyTuiHub.Api.Articles.V1;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;

internal sealed partial class ArticleCardModel(Article article, string sourceTitle, IMessenger messenger)
    : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsUnread))]
    private Article article = article;
    public string Title { get; } =
        HtmlArticleSanitizer.PlainText(article.Title) is { Length: > 0 } title ? title : "Untitled article";
    public string Summary { get; } = HtmlArticleSanitizer.PlainText(article.Content);
    public string SourceTitle { get; } = sourceTitle;
    public bool IsUnread => !Article.Read;

    public bool HasName(string? name) => string.Equals(Article.Name, name, StringComparison.Ordinal);

    [RelayCommand]
    private void Open() => messenger.Send(new ArticleActivated(this));

    public string Byline =>
        Article.PublishTime is { } published ? $"{SourceTitle} · {DateLabel(published.ToDateTime())}" : SourceTitle;

    private static string DateLabel(DateTime published) =>
        DateTime.UtcNow - published < TimeSpan.FromDays(7)
            ? published.Humanize(culture: CultureInfo.CurrentCulture)
            : published.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
}
