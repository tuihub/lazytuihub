using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace LazyTuiHub.Tests;

internal sealed class GamePlatformFixture : HttpMessageHandler
{
    internal bool HidePlaytime { get; set; }
    internal bool Empty { get; set; }
    internal bool Interrupt { get; set; }
    internal List<string> StorePaths { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var uri = request.RequestUri!;
        if (uri.Host == "store.steampowered.com")
        {
            if (uri.AbsolutePath == "/feeds/news/app/324160/")
            {
                Assert.Equal("?l=english", uri.Query);
                Assert.False(request.Headers.Contains("x-webapi-key"));
                return new(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """<rss version="2.0"><channel><title>Steam</title><item><title>Update</title><link>https://store.steampowered.com/news/app/324160/view/123</link><guid>123</guid><description>Release notes</description></item></channel></rss>"""
                    ),
                };
            }
            Assert.Contains("(compatible; LazyTuiHub;", request.Headers.UserAgent.ToString());
            StorePaths.Add(uri.AbsolutePath);
            if (uri.AbsolutePath == "/robots.txt")
                return new(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "User-agent: *\nDisallow: /\n\nUser-agent: LazyTuiHub\nDisallow: /api/\nAllow: /api/storesearch/"
                    ),
                };
            Assert.Equal("/api/storesearch/", uri.AbsolutePath);
            if (Interrupt)
                return new(HttpStatusCode.TooManyRequests) { Headers = { RetryAfter = new(TimeSpan.FromMinutes(1)) } };
            return Json("""{"items":[{"type":"app","id":324160,"name":"CLANNAD"}]}""");
        }
        if (uri.Host == "steamcommunity.com")
        {
            Assert.Contains(
                "openid.mode=check_authentication",
                await request.Content!.ReadAsStringAsync(cancellationToken)
            );
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("ns:http://specs.openid.net/auth/2.0\nis_valid:true\n"),
            };
        }
        if (uri.Host == "api.steampowered.com")
        {
            Assert.Equal("steam-test", Assert.Single(request.Headers.GetValues("x-webapi-key")));
            if (uri.AbsolutePath.Contains("GetPlayerSummaries", StringComparison.Ordinal))
                return Json(
                    """{"response":{"players":[{"steamid":"76561198000000000","personaname":"Test player"}]}}"""
                );
            Assert.Equal("/IPlayerService/GetOwnedGames/v1/", uri.AbsolutePath);
            return Json(
                Empty ? """{"response":{"game_count":0}}"""
                : Interrupt ? """{"response":{}}"""
                : HidePlaytime ? """{"response":{"game_count":1,"games":[{"appid":324160,"name":"CLANNAD"}]}}"""
                : """{"response":{"game_count":1,"games":[{"appid":324160,"name":"CLANNAD","playtime_forever":489,"playtime_2weeks":37,"rtime_last_played":1700000000,"playtime_windows_forever":400,"playtime_deck_forever":89,"img_icon_url":"abc"}]}}"""
            );
        }
        if (uri.Host == "api.bgm.tv")
        {
            Assert.Equal("Bearer bgm-test", request.Headers.Authorization!.ToString());
            if (uri.AbsolutePath == "/v0/me")
                return Json("""{"id":42,"username":"alice","nickname":"Alice"}""");
            Assert.Equal("/v0/users/alice/collections", uri.AbsolutePath);
            if (Empty)
                return Json("""{"total":0,"data":[]}""");
            if (Interrupt && uri.Query.Contains("offset=1", StringComparison.Ordinal))
                return new(HttpStatusCode.BadGateway);
            var count = Interrupt ? 2 : 1;
            return Json(
                $$$"""{"total":{{{count}}},"data":[{"subject_id":13,"type":3,"subject":{"name":"CLANNAD"}}]}"""
            );
        }
        Assert.Equal("Token vn-test", request.Headers.Authorization!.ToString());
        if (uri.AbsolutePath.EndsWith("authinfo", StringComparison.Ordinal))
            return Json("""{"id":"u123","username":"Alice","permissions":["listread"]}""");
        var query = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("u123", query.GetProperty("user").GetString());
        return Json(
            """{"more":false,"results":[{"id":"v4","vn":{"title":"CLANNAD"},"labels":[{"label":"Finished"}]}]}"""
        );
    }

    private static HttpResponseMessage Json(string text) =>
        new(HttpStatusCode.OK) { Content = new StringContent(text, System.Text.Encoding.UTF8, "application/json") };
}
