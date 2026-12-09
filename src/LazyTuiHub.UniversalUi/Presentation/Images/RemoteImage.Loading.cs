using Avalonia.Threading;

namespace LazyTuiHub.UniversalUi;

public sealed partial class RemoteImage
{
    private async Task LoadAsync()
    {
        Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        var source = Source;
        var width = DecodeWidth;
        var loader = Loader ?? DefaultLoader;
        SetImage(null);
        SetAndRaise(ErrorProperty, ref error, null);
        if (!ReferenceEquals(pending, request))
            return;
        if (string.IsNullOrWhiteSpace(source) || !inViewport || !IsEffectivelyVisible)
        {
            pending = null;
            SetState(ImageLoadState.Empty);
            return;
        }
        SetState(ImageLoadState.Loading);
        if (!ReferenceEquals(pending, request))
            return;
        UniversalImageLease? loaded = null;
        Exception? failure = null;
        try
        {
            loaded = await loader.LoadAsync(source, width, request.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            return;
        }
        catch (Exception caught)
        {
            failure = caught;
        }
        try
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (!ReferenceEquals(pending, request))
                    return;
                if (failure is not null)
                {
                    SetAndRaise(ErrorProperty, ref error, failure);
                    if (ReferenceEquals(pending, request))
                        SetState(ImageLoadState.Failed);
                }
                else if (!request.IsCancellationRequested && loaded is not null)
                {
                    var accepted = loaded;
                    loaded = null;
                    SetImage(accepted);
                    if (ReferenceEquals(pending, request))
                        SetState(ImageLoadState.Loaded);
                }
                if (ReferenceEquals(pending, request))
                    pending = null;
            });
        }
        finally
        {
            loaded?.Dispose();
        }
    }

    private void Cancel()
    {
        var previous = pending;
        pending = null;
        previous?.Cancel();
    }

    private void SetImage(UniversalImageLease? next)
    {
        var hadImage = HasImage;
        var previous = image;
        image = next;
        UpdatePresentation();
        if (hadImage != HasImage)
            RaisePropertyChanged(HasImageProperty, hadImage, HasImage);
        previous?.Dispose();
    }

    private void SetState(ImageLoadState next)
    {
        var wasLoading = IsLoading;
        SetAndRaise(LoadStateProperty, ref loadState, next);
        if (wasLoading != IsLoading)
            RaisePropertyChanged(IsLoadingProperty, wasLoading, IsLoading);
        UpdatePresentation();
    }

    private void UpdatePresentation()
    {
        if (imageControl is not null)
        {
            imageControl.Source = image?.Image;
            imageControl.IsVisible = HasImage;
        }
        if (placeholderControl is not null)
        {
            fallback.Text = AlternativeText ?? (LoadState == ImageLoadState.Failed ? "Image unavailable" : null);
            placeholderControl.Content = HasImage ? null : Placeholder ?? fallback;
            placeholderControl.IsVisible = !HasImage;
        }
    }
}
