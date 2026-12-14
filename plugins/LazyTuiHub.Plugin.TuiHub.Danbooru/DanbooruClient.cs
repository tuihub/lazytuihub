using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Meziantou.Framework.RobotsTxt;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Danbooru;

internal sealed class DanbooruClient : IDisposable
{
    private const string DefaultEndpoint = "https://danbooru.donmai.us";
    private const char Slash = '/';
    private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(500);

    private readonly HttpClient httpClient;
    private readonly Uri baseUri;
    private readonly SemaphoreSlim throttle = new(1, 1);
    private RobotsFile? cachedRobots;
    private DateTimeOffset robotsExpiry;
    private DateTimeOffset previousCall;

    public DanbooruClient(
        [FromKeyedServices(PluginProject.Id)] HttpMessageHandler transport,
        IConfiguration configuration
    )
    {
        var raw = configuration["Gallery:danbooru:Endpoint"];
        var normalized = string.IsNullOrWhiteSpace(raw) ? DefaultEndpoint : raw.Trim().TrimEnd(Slash);
        baseUri = new Uri($"{normalized}/");
        httpClient = new HttpClient(transport, disposeHandler: false);
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public string EndpointBase => baseUri.AbsoluteUri.TrimEnd('/');

    public async Task<JsonElement> GetJsonAsync(
        string relativePathAndQuery,
        string? basicCredentials,
        CancellationToken token
    )
    {
        var target = new Uri(baseUri, relativePathAndQuery.TrimStart('/'));
        await throttle.WaitAsync(token);
        try
        {
            if (!target.IsLoopback)
                await EnforceRemotePolicyAsync(target, token);

            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            if (!string.IsNullOrWhiteSpace(basicCredentials))
                request.Headers.Authorization = BuildBasicAuth(basicCredentials);

            using var response = await httpClient.SendAsync(request, token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new KeyNotFoundException($"Danbooru resource '{target.AbsolutePath}' was not found.");
            if (!response.IsSuccessStatusCode)
                throw MapHttpFailure(response);

            await using var stream = await response.Content.ReadAsStreamAsync(token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: token);
            return doc.RootElement.Clone();
        }
        finally
        {
            throttle.Release();
        }
    }

    private async Task EnforceRemotePolicyAsync(Uri target, CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow;
        if (cachedRobots is null || now >= robotsExpiry)
            await FetchRobotsAsync(token);

        if (cachedRobots is not null && !cachedRobots.IsAllowed(PluginHttpIdentity.Product, target.PathAndQuery))
            throw new PacketRejectedException(
                $"Danbooru robots.txt disallows {target.AbsolutePath}.",
                new HttpRequestException("Disallowed by robots.txt", null, HttpStatusCode.Forbidden)
            );

        var delay = previousCall + MinInterval - DateTimeOffset.UtcNow;
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay, token);
        previousCall = DateTimeOffset.UtcNow;
    }

    private async Task FetchRobotsAsync(CancellationToken token)
    {
        try
        {
            using var response = await httpClient.GetAsync(new Uri(baseUri, "robots.txt"), token);
            var text = response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(token) : string.Empty;
            cachedRobots = RobotsFile.Parse(text);
        }
        catch (HttpRequestException)
        {
            cachedRobots = RobotsFile.Parse(string.Empty);
        }
        robotsExpiry = DateTimeOffset.UtcNow + TimeSpan.FromHours(12);
    }

    private static AuthenticationHeaderValue BuildBasicAuth(string rawCredentials)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawCredentials));
        return new AuthenticationHeaderValue("Basic", encoded);
    }

    private static Exception MapHttpFailure(HttpResponseMessage response)
    {
        var httpError = new HttpRequestException(
            $"Danbooru returned HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
            null,
            response.StatusCode
        );
        return response.StatusCode is HttpStatusCode.RequestTimeout or >= HttpStatusCode.InternalServerError
            ? new InstanceUnavailableException(httpError.Message, httpError)
            : new PacketRejectedException(httpError.Message, httpError);
    }

    public void Dispose()
    {
        httpClient.Dispose();
        throttle.Dispose();
    }
}
