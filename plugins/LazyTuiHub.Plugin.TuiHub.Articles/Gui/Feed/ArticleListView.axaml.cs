using Avalonia.Controls;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;

internal sealed partial class ArticleListView : UserControl
{
    public ArticleListView()
    {
        InitializeComponent();
        Articles.AddHandler(PointerReleasedEvent, ReaderInteractions.ActivateArticle, handledEventsToo: true);
    }

    public bool IsSearchFocused => ArticleSearch.IsFocused;
    public bool IsSearchComposing => ArticleSearch.IsComposing;

    public void FocusSearch()
    {
        ArticleSearch.Focus();
        ArticleSearch.SelectAll();
    }

    private void ListScrolled(object? sender, ScrollChangedEventArgs e)
    {
        if (
            e.Source is ScrollViewer scroll
            && scroll.Extent.Height - scroll.Offset.Y - scroll.Viewport.Height < scroll.Viewport.Height
            && DataContext is ArticleListViewModel { CanLoadMore: true } model
        )
            model.LoadMoreCommand.Execute(null);
    }
}
