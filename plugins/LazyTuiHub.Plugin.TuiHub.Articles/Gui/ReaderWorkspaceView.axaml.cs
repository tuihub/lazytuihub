using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace LazyTuiHub.Plugin.TuiHub.Articles.Desktop;

internal sealed partial class ReaderWorkspaceView : UserControl
{
    public ReaderWorkspaceView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, HandleKey, RoutingStrategies.Tunnel);
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (DataContext is ReaderWorkspaceViewModel model)
            ReaderInteractions.Handle(model, FeedView, DetailView, Workspace, e);
    }
}
