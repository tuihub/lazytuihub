using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;

namespace LazyTuiHub.Tests.UniversalUi;

internal sealed class ImageResponseHandler(byte[] content, bool noStore = false) : HttpMessageHandler
{
    internal ConcurrentQueue<string> UserAgents { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        UserAgents.Enqueue(request.Headers.UserAgent.ToString());
        return Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(content),
                Headers =
                {
                    CacheControl = new CacheControlHeaderValue { NoStore = noStore, MaxAge = TimeSpan.FromMinutes(10) },
                },
            }
        );
    }
}
