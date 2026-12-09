using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace LazyTuiHub.UniversalUi;

/// <summary>Keeps an image alive for one consumer. Dispose after removing it from the visual control.</summary>
public sealed class UniversalImageLease : IDisposable
{
    private Action? release;

    public UniversalImageLease(Bitmap image)
        : this(image, image.Dispose) { }

    public UniversalImageLease(IImage image, Action release)
    {
        Image = image;
        this.release = release;
    }

    public IImage Image { get; }

    public void Dispose() => Interlocked.Exchange(ref release, null)?.Invoke();
}
