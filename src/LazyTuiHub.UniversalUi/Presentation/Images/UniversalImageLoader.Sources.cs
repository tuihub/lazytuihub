using Avalonia.Platform;

namespace LazyTuiHub.UniversalUi;

public sealed partial class UniversalImageLoader
{
    private async Task<UniversalImageLease> LoadSourceAsync(
        Uri source,
        int width,
        (Uri, int) key,
        CancellationToken token
    )
    {
        if (source.IsFile)
        {
            await using var local = File.OpenRead(source.LocalPath);
            return await DecodeAsync(local, width, key, true, null, token).ConfigureAwait(false);
        }
        if (string.Equals(source.Scheme, "avares", StringComparison.Ordinal))
        {
            await using var asset = AssetLoader.Open(source);
            return await DecodeAsync(asset, width, key, true, null, token).ConfigureAwait(false);
        }
        if (source.Scheme is not ("http" or "https"))
            throw new NotSupportedException($"The image source scheme '{source.Scheme}' is not supported.");
        if (client is null)
            throw new InvalidOperationException(
                "Configure RemoteImage.DefaultLoader with the application's identified HTTP client before loading remote images."
            );
        using var response = await client
            .GetAsync(source, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var policy = response.Headers.CacheControl;
        var expires = policy?.MaxAge is { } lifetime
            ? (response.Headers.Date ?? DateTimeOffset.UtcNow) + lifetime
            : response.Content.Headers.Expires;
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return await DecodeAsync(
                stream,
                width,
                key,
                policy is not { NoStore: true } and not { NoCache: true },
                expires,
                token
            )
            .ConfigureAwait(false);
    }
}
