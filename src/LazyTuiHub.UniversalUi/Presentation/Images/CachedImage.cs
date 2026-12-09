using Avalonia.Media.Imaging;

namespace LazyTuiHub.UniversalUi;

internal sealed class CachedImage
{
    private const int BytesPerPixel = 4;
    private readonly Lock gate = new();
    private int references = 1;
    private Bitmap? image;

    internal CachedImage(Bitmap bitmap)
    {
        image = bitmap;
        ByteSize = (long)bitmap.PixelSize.Width * bitmap.PixelSize.Height * BytesPerPixel;
    }

    internal long ByteSize { get; }

    internal UniversalImageLease Lease() => new(image!, Release);

    internal bool TryRetain()
    {
        lock (gate)
        {
            if (image is null)
                return false;
            references++;
            return true;
        }
    }

    internal void RetainCache()
    {
        lock (gate)
            references++;
    }

    internal void Release()
    {
        Bitmap? dispose = null;
        lock (gate)
        {
            if (--references == 0)
            {
                dispose = image;
                image = null;
            }
        }
        dispose?.Dispose();
    }
}
