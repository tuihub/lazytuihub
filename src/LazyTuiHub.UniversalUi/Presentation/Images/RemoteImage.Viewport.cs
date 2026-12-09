using Avalonia;
using Avalonia.Layout;

namespace LazyTuiHub.UniversalUi;

public sealed partial class RemoteImage
{
    private void ViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        var visible = IsEffectivelyVisible && new Rect(Bounds.Size).Intersects(e.EffectiveViewport);
        if (visible == inViewport)
            return;
        inViewport = visible;
        if (!visible)
        {
            Cancel();
            if (IsLoading)
                SetState(ImageLoadState.Empty);
        }
        else if (LoadState == ImageLoadState.Empty)
            _ = LoadAsync();
    }
}
