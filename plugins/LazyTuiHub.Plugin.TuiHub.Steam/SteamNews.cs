using System.Globalization;
using LazyTuiHub.Plugin.TuiHub.Games;
using LazyTuiHub.Plugin.TuiHub.Rss;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Steam;

internal sealed class SteamNews(IConfiguration configuration, IPluginAvailability plugins, IServiceProvider services)
    : IGameNewsProvider
{
    public string Id => "steam";
    public bool Available => plugins.IsActive(PluginProject.Rss) && plugins.IsActive(PluginProject.Articles);

    public Task<string> FollowAsync(string sourceId, string title, bool refresh, CancellationToken token)
    {
        var id = uint.Parse(sourceId, NumberStyles.None, CultureInfo.InvariantCulture);
        var language = Uri.EscapeDataString(configuration["Games:steam:Language"] ?? "english");
        var url = new Uri(
            $"https://store.steampowered.com/feeds/news/app/{id.ToString(CultureInfo.InvariantCulture)}/?l={language}"
        );
        return services
            .GetRequiredService<FeedSubscriptions>()
            .FollowAsync(url, title + " · Steam News", refresh, token);
    }
}
