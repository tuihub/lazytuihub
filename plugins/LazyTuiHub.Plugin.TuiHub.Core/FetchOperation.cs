using System.Net;
using System.Net.Http.Headers;
using LazyTuiHub.Framework;
using LazyTuiHub.Nodes;

namespace LazyTuiHub.Plugin.TuiHub.Core;

internal sealed class FetchOperation(HttpClient client, IReadOnlySet<string>? allowedOrigins)
{
    public async Task<HttpDocument> ExecuteAsync(FetchRequest request, CancellationToken token)
    {
        if (
            allowedOrigins is not null
            && (
                !request.Uri.IsAbsoluteUri
                || request.Uri.Scheme is not ("http" or "https")
                || !allowedOrigins.Contains(request.Uri.GetLeftPart(UriPartial.Authority))
            )
        )
            throw new InstanceUnavailableException("This instance does not serve that HTTP origin.");
        try
        {
            using var message = BuildRequest(request);
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseContentRead, token);
            if (!response.IsSuccessStatusCode && response.Headers.RetryAfter is { } retry)
                throw new PacketRejectedException(
                    $"The upstream source returned HTTP {(int)response.StatusCode}. Retry-After: {retry}.",
                    new HttpRequestException(response.ReasonPhrase, null, response.StatusCode)
                );
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsByteArrayAsync(token);
            return new(
                request.Uri,
                content,
                request.Source,
                (int)response.StatusCode,
                response.Content.Headers.ContentType?.ToString(),
                CollectHeaders(response)
            );
        }
        catch (HttpRequestException error)
            when (error.StatusCode is null or HttpStatusCode.RequestTimeout or >= HttpStatusCode.InternalServerError)
        {
            throw new InstanceUnavailableException(error.Message, error);
        }
        catch (HttpRequestException error) when (error.StatusCode is { } status)
        {
            throw new PacketRejectedException($"The upstream source returned HTTP {(int)status}.", error);
        }
        catch (OperationCanceledException error) when (!token.IsCancellationRequested)
        {
            throw new InstanceUnavailableException("HTTP fetch timed out.", error);
        }
    }

    private static HttpRequestMessage BuildRequest(FetchRequest request)
    {
        var method = string.IsNullOrWhiteSpace(request.Method) ? HttpMethod.Get : new HttpMethod(request.Method.Trim());
        var contentType = string.IsNullOrWhiteSpace(request.ContentType)
            ? null
            : MediaTypeHeaderValue.Parse(request.ContentType);
        var message = new HttpRequestMessage(method, request.Uri);
        if (!request.Body.IsEmpty || contentType is not null)
        {
            var body = new ByteArrayContent(request.Body.ToArray());
            if (contentType is not null)
                body.Headers.ContentType = contentType;
            message.Content = body;
        }
        if (request.Headers is not null)
        {
            foreach (var (name, value) in request.Headers)
            {
                if (!message.Headers.TryAddWithoutValidation(name, value))
                    message.Content?.Headers.TryAddWithoutValidation(name, value);
            }
        }
        return message;
    }

    private static Dictionary<string, string> CollectHeaders(HttpResponseMessage response)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in response.Headers)
            headers[name] = string.Join(", ", values);
        foreach (var (name, values) in response.Content.Headers)
            headers[name] = string.Join(", ", values);
        return headers;
    }
}
