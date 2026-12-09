using System.ComponentModel;
using Avalonia.Controls;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;

internal sealed partial class ArticleDetailView : UserControl
{
    private ArticleDetailViewModel? observedModel;
    private string? displayedArticle;

    public ArticleDetailView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    public void PageContent(bool backwards) => UniversalMotion.Page(ArticleScroll, backwards);

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (observedModel is not null)
            observedModel.PropertyChanged -= ModelPropertyChanged;
        observedModel = DataContext as ArticleDetailViewModel;
        if (observedModel is not null)
            observedModel.PropertyChanged += ModelPropertyChanged;
        displayedArticle = observedModel?.SelectedArticle?.Article.Name;
        ResetScroll();
    }

    private void ModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ArticleDetailViewModel.SelectedArticle) or null))
            return;
        var name = observedModel?.SelectedArticle?.Article.Name;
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
