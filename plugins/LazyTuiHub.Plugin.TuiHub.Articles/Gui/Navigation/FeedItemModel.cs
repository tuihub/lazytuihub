using CommunityToolkit.Mvvm.ComponentModel;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Navigation;

internal sealed partial class FeedItemModel(
    string name,
    string title,
    ReaderScopeKind kind,
    ArticleSource? source = null
) : ObservableObject
{
    public string Name { get; } = name;
    public ReaderScopeKind Kind { get; } = kind;
    public ArticleSource? Source { get; private set; } = source;
    public bool CanManage => Source?.CanManage == true;
    public bool HasUri => !string.IsNullOrEmpty(Source?.Uri);
    public string UnsubscribeTitle => $"Unsubscribe from {Title}?";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(UnsubscribeTitle))]
    private string title = title;

    public override string ToString() => Title;

    internal void Update(ArticleSource updated, int unread)
    {
        Source = updated;
        Title = updated.Title;
        UnreadCount = unread;
        OnPropertyChanged(nameof(CanManage));
        OnPropertyChanged(nameof(HasUri));
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Badge))]
    private int unreadCount;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Icon))]
    private bool refreshFailed;
    public string? Badge =>
        UnreadCount > 0 ? UnreadCount.ToString(System.Globalization.CultureInfo.CurrentCulture) : null;
    public UniversalSymbol Icon =>
        RefreshFailed
            ? UniversalSymbol.Warning
            : Kind switch
            {
                ReaderScopeKind.Unread => UniversalSymbol.MailUnread,
                ReaderScopeKind.Today => UniversalSymbol.Reader,
                ReaderScopeKind.All => UniversalSymbol.Reader,
                _ => UniversalSymbol.RssFeed,
            };
}
