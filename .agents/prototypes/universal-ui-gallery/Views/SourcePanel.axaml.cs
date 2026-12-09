using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace LazyTuiHub.UniversalUi.Gallery.Views;

public partial class SourcePanel : UserControl
{
    public SourcePanel() => InitializeComponent();

    private async void CopySource(object? sender, RoutedEventArgs args)
    {
        if (sender is Button { Tag: string source } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(source);
    }
}
