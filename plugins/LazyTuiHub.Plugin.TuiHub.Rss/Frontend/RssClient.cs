using LazyTuiHub.Plugin.TuiHub.Rss.Api;
using LazyTuiHub.Plugin.TuiHub.Rss.Frontend;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Rss;

internal sealed class RssClient : IPluginFrontend
{
    public void Configure(PluginServices registration)
    {
        registration.Services.AddTransient<IRssApi, RssHttpClient>();
        registration.AddCapabilities<FeedOperations>("rss");
    }
}
