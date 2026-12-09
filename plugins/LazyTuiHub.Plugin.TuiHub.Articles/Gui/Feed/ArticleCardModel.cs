using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Humanizer;
using LazyTuiHub.Api.Articles.V1;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;

internal sealed partial class ArticleCardModel(
    Article article,
    string sourceTitle,
    string title,
    string summary,
    Action<ArticleCardModel> onOpen
) : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsUnread))]
    private Article article = article;
    public string Title { get; } = title;
    public string Summary { get; } = summary;
    public string SourceTitle { get; } = sourceTitle;
    public bool IsUnread => !Article.Read;

    public bool HasName(string? name) => string.Equals(Article.Name, name, StringComparison.Ordinal);

    [RelayCommand]
    private void Open() => onOpen(this);

    public string Byline =>
        Article.PublishTime is { } published ? $"{SourceTitle} · {DateLabel(published.ToDateTime())}" : SourceTitle;

    private static string DateLabel(DateTime published) =>
        DateTime.UtcNow - published < TimeSpan.FromDays(7)
            ? published.Humanize(culture: CultureInfo.CurrentCulture)
            : published.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
}
