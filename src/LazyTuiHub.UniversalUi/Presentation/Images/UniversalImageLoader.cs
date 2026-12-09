using Avalonia.Media.Imaging;
using Microsoft.Extensions.Caching.Memory;

namespace LazyTuiHub.UniversalUi;

/// <summary>Loads assets, local files and HTTP images. A supplied HTTP client remains caller-owned.</summary>
public sealed partial class UniversalImageLoader : IUniversalImageLoader, IDisposable
{
    private const long DefaultCacheBytes = 16 * 1024 * 1024;
    private readonly HttpClient? client;
    private readonly MemoryCache cache;
    private readonly long cacheByteLimit;
    private int disposed;

    /// <param name="client">The application's identified HTTP client. Without it, only local files and assets load.</param>
    /// <param name="cacheByteLimit">Decoded-image retention budget; larger images still display without being retained.</param>
    public UniversalImageLoader(HttpClient? client = null, long cacheByteLimit = DefaultCacheBytes)
    {
        this.client = client;
        this.cacheByteLimit = cacheByteLimit;
        cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = cacheByteLimit });
    }

    public async Task<UniversalImageLease> LoadAsync(
        string source,
        int decodeWidth,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(decodeWidth);
        cancellationToken.ThrowIfCancellationRequested();
        var uri = Uri.TryCreate(source, UriKind.Absolute, out var absolute)
            ? absolute
            : new Uri(Path.GetFullPath(source));
        var key = (uri, decodeWidth);
        if (cache.TryGetValue(key, out CachedImage? existing) && existing is not null && existing.TryRetain())
            return existing.Lease();
        return await Task.Run(() => LoadSourceAsync(uri, decodeWidth, key, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<UniversalImageLease> DecodeAsync(
        Stream source,
        int width,
        (Uri, int) key,
        bool cacheable,
        DateTimeOffset? expires,
        CancellationToken token
    )
    {
        await using var buffered = source.CanSeek ? null : new MemoryStream();
        var stream = source;
        if (buffered is not null)
        {
            await source.CopyToAsync(buffered, token).ConfigureAwait(false);
            buffered.Position = 0;
            stream = buffered;
        }
        token.ThrowIfCancellationRequested();
        var bitmap = Bitmap.DecodeToWidth(stream, width);
        if (token.IsCancellationRequested)
        {
            bitmap.Dispose();
            token.ThrowIfCancellationRequested();
        }
        var image = new CachedImage(bitmap);
        var lease = image.Lease();
        if (cacheable && image.ByteSize <= cacheByteLimit && (expires is null || expires > DateTimeOffset.UtcNow))
        {
            image.RetainCache();
            try
            {
                cache.Set(
                    key,
                    image,
                    new MemoryCacheEntryOptions
                    {
                        Size = image.ByteSize,
                        AbsoluteExpiration = expires,
                    }.RegisterPostEvictionCallback(static (_, value, _, _) => ((CachedImage)value!).Release())
                );
            }
            catch
            {
                image.Release();
                lease.Dispose();
                throw;
            }
        }
        return lease;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        cache.Clear();
        cache.Dispose();
    }
}
