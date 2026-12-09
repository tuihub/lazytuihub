using Avalonia.Controls;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed partial class ArticleDetailView : UserControl
{
    private string? displayedArticle;

    public ArticleDetailView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => ResetScroll();
        ArticleScroll.LayoutUpdated += (_, _) => ResetForSelection();
    }

    public void PageContent(bool backwards) => UniversalMotion.Page(ArticleScroll, backwards);

    private void ResetForSelection()
    {
        var name = (DataContext as ArticleDetailViewModel)?.SelectedArticle?.Article.Name;
        if (string.Equals(name, displayedArticle, StringComparison.Ordinal))
            return;
        displayedArticle = name;
        ResetScroll();
    }

    private void ResetScroll()
    {
        UniversalMotion.CancelPage(ArticleScroll);
        ArticleScroll.Offset = default;
    }
}
