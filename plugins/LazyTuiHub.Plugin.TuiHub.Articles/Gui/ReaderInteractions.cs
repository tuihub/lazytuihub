using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Feed;
using LazyTuiHub.Plugin.TuiHub.Articles.Desktop.Reading;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal static class ReaderInteractions
{
    public static void Handle(
        ReaderWorkspaceViewModel model,
        ArticleListView feed,
        ArticleDetailView detail,
        WorkspaceScaffold workspace,
        KeyEventArgs e
    )
    {
        if (e.Handled || e.Key == Key.ImeProcessed || model.IsDrawerOpen)
            return;
        var focused = TopLevel.GetTopLevel(feed)?.FocusManager?.GetFocusedElement();
        if (focused is TextBox { IsReadOnly: false })
        {
            HandleSearchInput(model, feed, e);
            return;
        }
        var commandModifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if (e.Key == Key.B && e.KeyModifiers == (commandModifier | KeyModifiers.Shift))
        {
            Execute(model.Detail.OpenOriginalCommand);
            e.Handled = true;
        }
        else if (e.Key == Key.M && e.KeyModifiers == KeyModifiers.None)
        {
            Execute(model.Detail.ToggleReadCommand);
            e.Handled = true;
        }
        else if (
            e.Key == Key.Space
            && focused is not (Button or MenuItem)
            && (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None
        )
        {
            detail.PageContent(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }
        else if (
            e.Key == Key.Escape
            && workspace.SizeClass is WindowSizeClass.Compact or WindowSizeClass.Medium
            && model.IsInspectorOpen
        )
        {
            model.IsInspectorOpen = false;
            e.Handled = true;
        }
    }

    private static void HandleSearchInput(ReaderWorkspaceViewModel model, ArticleListView feed, KeyEventArgs e)
    {
        if (!feed.IsSearchFocused || feed.IsSearchComposing)
            return;
        if (e.Key == Key.Enter)
        {
            model.Feed.SearchCommand.Cancel();
            model.Feed.ReloadCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && model.Feed.SearchText.Length > 0)
        {
            model.Feed.SearchText = string.Empty;
            e.Handled = true;
        }
    }

    public static void ActivateArticle(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left || e.Source is not Control control)
            return;
        if (control.GetSelfAndVisualAncestors().OfType<ScrollBar>().Any())
            return;
        if (
            control.GetSelfAndVisualAncestors().OfType<ListBoxItem>().FirstOrDefault()?.DataContext
            is ArticleCardModel article
        )
            article.OpenCommand.Execute(null);
    }

    private static void Execute(ICommand command)
    {
        if (command.CanExecute(null))
            command.Execute(null);
    }
}
