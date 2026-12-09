using LazyTuiHub.Sdk;
using LazyTuiHub.UniversalUi;

namespace LazyTuiHub.Desktop;

internal sealed class DesktopImages : IDisposable
{
    private readonly HttpClientHandler handler = new() { UseCookies = false, CheckCertificateRevocationList = true };
    private readonly HttpClient client;
    private readonly UniversalImageLoader loader;
    private readonly IUniversalImageLoader previous;

    internal DesktopImages()
    {
        client = new HttpClient(handler, disposeHandler: false);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        loader = new UniversalImageLoader(client);
        previous = RemoteImage.DefaultLoader;
        RemoteImage.DefaultLoader = loader;
    }

    public void Dispose()
    {
        if (ReferenceEquals(RemoteImage.DefaultLoader, loader))
            RemoteImage.DefaultLoader = previous;
        loader.Dispose();
        client.Dispose();
        handler.Dispose();
    }
}
