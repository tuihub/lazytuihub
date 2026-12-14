using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Meziantou.Framework.RobotsTxt;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.MusicBrainz;

internal sealed class MusicBrainzClient : IDisposable
{
    private const string DefaultHost = "https://musicbrainz.org";
    private const char Slash = '/';
    private const int RobotsTtlHours = 12;
    private static readonly TimeSpan OfficialRateSpacing = TimeSpan.FromMilliseconds(1100);

    private readonly HttpClient client;
    private readonly Uri rootUri;
    private readonly SemaphoreSlim rateLock = new(1, 1);
    private RobotsFile? robotsRules;
    private DateTimeOffset robotsExpiresAt;
    private DateTimeOffset lastCallUtc;

    public MusicBrainzClient(
        [FromKeyedServices(PluginProject.Id)] HttpMessageHandler handler,
        IConfiguration configuration
    )
    {
        var configured = configuration["Audio:musicbrainz:Endpoint"];
        var clean = string.IsNullOrWhiteSpace(configured) ? DefaultHost : configured.Trim().TrimEnd(Slash);
        rootUri = new Uri($"{clean}/");
        client = new HttpClient(handler, disposeHandler: false);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public static string ReleasePageUri(string mbid) => $"https://musicbrainz.org/release/{mbid}";

    public async Task<JsonElement> QueryWs2Async(string relativeWs2Path, string? bearerToken, CancellationToken token)
    {
        var uri = new Uri(rootUri, "ws/2/" + relativeWs2Path.TrimStart('/'));
        await rateLock.WaitAsync(token);
        try
        {
            if (!uri.IsLoopback)
                await RespectRobotsAndRateLimitAsync(uri, token);

            using var message = new HttpRequestMessage(HttpMethod.Get, uri);
            if (!string.IsNullOrWhiteSpace(bearerToken))
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken.Trim());

            using var reply = await client.SendAsync(message, token);
            if (reply.StatusCode == HttpStatusCode.NotFound)
                throw new KeyNotFoundException($"MusicBrainz entity '{uri.AbsolutePath}' was not found.");
            if (!reply.IsSuccessStatusCode)
                throw TranslateStatus(reply.StatusCode, reply.ReasonPhrase);

            await using var body = await reply.Content.ReadAsStreamAsync(token);
            using var parsed = await JsonDocument.ParseAsync(body, cancellationToken: token);
            return parsed.RootElement.Clone();
        }
        finally
        {
            rateLock.Release();
        }
    }

    private async Task RespectRobotsAndRateLimitAsync(Uri target, CancellationToken token)
    {
        if (robotsRules is null || DateTimeOffset.UtcNow >= robotsExpiresAt)
        {
            robotsRules = await DownloadRobotsAsync(token);
            robotsExpiresAt = DateTimeOffset.UtcNow + TimeSpan.FromHours(RobotsTtlHours);
        }

        if (!robotsRules.IsAllowed(PluginHttpIdentity.Product, target.PathAndQuery))
            throw new PacketRejectedException(
                $"MusicBrainz robots.txt disallows {target.AbsolutePath}.",
                new HttpRequestException("Disallowed by robots.txt", null, HttpStatusCode.Forbidden)
            );

        var remaining = lastCallUtc + OfficialRateSpacing - DateTimeOffset.UtcNow;
        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining, token);
        lastCallUtc = DateTimeOffset.UtcNow;
    }

    private async Task<RobotsFile> DownloadRobotsAsync(CancellationToken token)
    {
        try
        {
            using var resp = await client.GetAsync(new Uri(rootUri, "robots.txt"), token);
            var content = resp.IsSuccessStatusCode ? await resp.Content.ReadAsStringAsync(token) : string.Empty;
            return RobotsFile.Parse(content);
        }
        catch (HttpRequestException)
        {
            return RobotsFile.Parse(string.Empty);
        }
    }

    private static Exception TranslateStatus(HttpStatusCode code, string? reason)
    {
        var detail = new HttpRequestException($"MusicBrainz returned HTTP {(int)code} ({reason}).", null, code);
        return
            code
                is HttpStatusCode.ServiceUnavailable
                    or HttpStatusCode.RequestTimeout
                    or >= HttpStatusCode.InternalServerError
            ? new InstanceUnavailableException(detail.Message, detail)
            : new PacketRejectedException(detail.Message, detail);
    }

    public void Dispose()
    {
        client.Dispose();
        rateLock.Dispose();
    }
}
