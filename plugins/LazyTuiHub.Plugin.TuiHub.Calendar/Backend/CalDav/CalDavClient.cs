using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using LazyTuiHub.Api.Calendar.V1;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

internal sealed class CalDavClient : IDisposable
{
    private const int MaxRedirects = 5;
    private const int MultiGetBatchSize = 50;
    private const int TimeoutSeconds = 60;
    private const int ReadChunkBytes = 16 * 1024;
    private const int HttpSuccessMin = 200;
    private const int HttpSuccessMax = 299;
    private const string DiscoveryFailedReason = "CALDAV_DISCOVERY_FAILED";
    private const string SyncFailedReason = "CALDAV_SYNC_FAILED";
    private const string WriteFailedReason = "CALDAV_WRITE_FAILED";
    private static readonly HttpMethod PropfindMethod = new("PROPFIND");
    private static readonly HttpMethod ReportMethod = new("REPORT");
    private static readonly MediaTypeHeaderValue XmlMediaType = new("application/xml") { CharSet = "utf-8" };
    private static readonly MediaTypeHeaderValue IcsMediaType = new("text/calendar") { CharSet = "utf-8" };

    private readonly HttpClient client;

    public CalDavClient([FromKeyedServices(PluginProject.Id)] HttpMessageHandler transport)
    {
        client = new HttpClient(transport, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
    }

    public void Dispose() => client.Dispose();

    public async Task<CalDavDiscoveryResult> DiscoverAsync(
        Uri serverUri,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var initial = await ProbeInitialEndpointAsync(serverUri, credentials, token);
        var initialDoc = CalDavXml.ParseMultiStatus(initial.Body);

        var directCalendars = CalDavXml.ExtractCalendars(initialDoc, initial.EffectiveUri);
        if (directCalendars.Count > 0)
            return new(initial.EffectiveUri.AbsoluteUri, directCalendars);

        var homeUriText = await ResolveCalendarHomeUriAsync(initialDoc, initial.EffectiveUri, credentials, token);
        var listResp = await SendXmlAsync(
            PropfindMethod,
            new Uri(homeUriText),
            CalDavXml.CalendarListPropfindBody,
            "1",
            credentials,
            token
        );
        RequireMultiStatus(listResp.StatusCode, DiscoveryFailedReason, "Calendar home endpoint");

        var listDoc = CalDavXml.ParseMultiStatus(listResp.Body);
        var calendars = CalDavXml.ExtractCalendars(listDoc, listResp.EffectiveUri);
        return new(listResp.EffectiveUri.AbsoluteUri, calendars);
    }

    public async Task<CalDavDiscoveredCalendar> FetchCalendarMetadataAsync(
        Uri calendarUri,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var resp = await SendXmlAsync(
            PropfindMethod,
            calendarUri,
            CalDavXml.CalendarListPropfindBody,
            "0",
            credentials,
            token
        );
        RequireMultiStatus(resp.StatusCode, DiscoveryFailedReason, "Calendar collection");
        var doc = CalDavXml.ParseMultiStatus(resp.Body);
        var calendars = CalDavXml.ExtractCalendars(doc, resp.EffectiveUri);
        return calendars.Count > 0
            ? calendars[0]
            : throw CalendarException.Unavailable(
                DiscoveryFailedReason,
                "CalDAV endpoint is no longer a valid VEVENT calendar collection."
            );
    }

    public async Task<IReadOnlyList<CalDavEventMetadata>> ListEventEtagsAsync(
        Uri calendarUri,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var resp = await SendXmlAsync(
            ReportMethod,
            calendarUri,
            CalDavXml.CalendarQueryEtagsBody,
            "1",
            credentials,
            token
        );
        RequireMultiStatus(resp.StatusCode, SyncFailedReason, "CalDAV calendar-query REPORT");
        var doc = CalDavXml.ParseMultiStatus(resp.Body);
        return CalDavXml.ExtractEventMetadata(doc, resp.EffectiveUri);
    }

    public async Task<IReadOnlyList<CalDavEventResource>> MultiGetEventsAsync(
        Uri calendarUri,
        IReadOnlyList<string> remoteHrefs,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        if (remoteHrefs.Count == 0)
            return [];

        var results = new List<CalDavEventResource>(remoteHrefs.Count);
        for (var offset = 0; offset < remoteHrefs.Count; offset += MultiGetBatchSize)
        {
            var chunk = remoteHrefs
                .Skip(offset)
                .Take(MultiGetBatchSize)
                .Select(href => Uri.TryCreate(href, UriKind.Absolute, out var u) ? u.AbsolutePath : href)
                .ToArray();
            var body = CalDavXml.BuildMultiGetBody(chunk);
            var resp = await SendXmlAsync(ReportMethod, calendarUri, body, "1", credentials, token);
            RequireMultiStatus(resp.StatusCode, SyncFailedReason, "CalDAV calendar-multiget REPORT");
            var doc = CalDavXml.ParseMultiStatus(resp.Body);
            results.AddRange(CalDavXml.ExtractEventResources(doc, resp.EffectiveUri));
        }
        return results;
    }

    public async Task<CalDavPutResult> PutEventAsync(
        Uri targetUri,
        string icsContent,
        string? ifMatchEtag,
        bool ifNoneMatchAny,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var resp = await SendCoreAsync(
            new DavRequest(
                HttpMethod.Put,
                targetUri,
                Encoding.UTF8.GetBytes(icsContent),
                IcsMediaType,
                Depth: null,
                IfMatch: ifMatchEtag,
                IfNoneMatch: ifNoneMatchAny ? "*" : null
            ),
            credentials,
            token
        );
        ThrowIfAuthFailed(resp.StatusCode);
        if (resp.StatusCode == HttpStatusCode.PreconditionFailed)
            throw CalendarException.Aborted(
                "CALDAV_CONFLICT",
                "The event was modified on the CalDAV server (HTTP 412 Precondition Failed). Sync and retry."
            );
        if (!IsSuccessStatus(resp.StatusCode))
            throw CalendarException.Unavailable(
                WriteFailedReason,
                $"CalDAV PUT failed with HTTP {(int)resp.StatusCode}."
            );
        return new(resp.EffectiveUri.AbsoluteUri, resp.Etag);
    }

    public async Task DeleteEventAsync(
        Uri eventUri,
        string? ifMatchEtag,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var resp = await SendCoreAsync(
            new DavRequest(
                HttpMethod.Delete,
                eventUri,
                BodyBytes: null,
                ContentType: null,
                Depth: null,
                IfMatch: ifMatchEtag,
                IfNoneMatch: null
            ),
            credentials,
            token
        );
        ThrowIfAuthFailed(resp.StatusCode);
        if (resp.StatusCode == HttpStatusCode.PreconditionFailed)
            throw CalendarException.Aborted(
                "CALDAV_CONFLICT",
                "The event changed on the CalDAV server before deletion (HTTP 412 Precondition Failed)."
            );
        if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            return;
        if (!IsSuccessStatus(resp.StatusCode))
            throw CalendarException.Unavailable(
                WriteFailedReason,
                $"CalDAV DELETE failed with HTTP {(int)resp.StatusCode}."
            );
    }

    private async Task<DavResponse> ProbeInitialEndpointAsync(
        Uri serverUri,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        if (
            string.IsNullOrEmpty(serverUri.AbsolutePath)
            || string.Equals(serverUri.AbsolutePath, "/", StringComparison.Ordinal)
        )
        {
            var wellKnown = new Uri(serverUri, "/.well-known/caldav");
            var wellKnownResp = await SendXmlAsync(
                PropfindMethod,
                wellKnown,
                CalDavXml.DiscoveryPropfindBody,
                "0",
                credentials,
                token
            );
            ThrowIfAuthFailed(wellKnownResp.StatusCode);
            if (wellKnownResp.StatusCode == HttpStatusCode.MultiStatus)
                return wellKnownResp;
        }

        var direct = await SendXmlAsync(
            PropfindMethod,
            serverUri,
            CalDavXml.DiscoveryPropfindBody,
            "0",
            credentials,
            token
        );
        RequireMultiStatus(direct.StatusCode, DiscoveryFailedReason, "CalDAV endpoint");
        return direct;
    }

    private async Task<string> ResolveCalendarHomeUriAsync(
        XDocument initialDoc,
        Uri initialUri,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var homeUriText = CalDavXml.ExtractHrefFromProperty(
            initialDoc,
            CalDavXml.CalDav + "calendar-home-set",
            initialUri
        );
        if (!string.IsNullOrEmpty(homeUriText))
            return homeUriText;

        var principalText = CalDavXml.ExtractHrefFromProperty(
            initialDoc,
            CalDavXml.Dav + "current-user-principal",
            initialUri
        );
        if (string.IsNullOrEmpty(principalText))
            throw CalendarException.Unavailable(
                DiscoveryFailedReason,
                "CalDAV server did not advertise a current-user-principal, calendar-home-set, or calendar collection."
            );

        var principalResp = await SendXmlAsync(
            PropfindMethod,
            new Uri(principalText),
            CalDavXml.HomePropfindBody,
            "0",
            credentials,
            token
        );
        RequireMultiStatus(principalResp.StatusCode, DiscoveryFailedReason, "Principal endpoint");

        var principalDoc = CalDavXml.ParseMultiStatus(principalResp.Body);
        return CalDavXml.ExtractHrefFromProperty(
            principalDoc,
            CalDavXml.CalDav + "calendar-home-set",
            principalResp.EffectiveUri
        )
            ?? throw CalendarException.Unavailable(
                DiscoveryFailedReason,
                "CalDAV principal did not advertise a calendar-home-set."
            );
    }

    private Task<DavResponse> SendXmlAsync(
        HttpMethod method,
        Uri uri,
        string xmlBody,
        string depth,
        CalDavCredentials credentials,
        CancellationToken token
    ) =>
        SendCoreAsync(
            new DavRequest(
                method,
                uri,
                Encoding.UTF8.GetBytes(xmlBody),
                XmlMediaType,
                depth,
                IfMatch: null,
                IfNoneMatch: null
            ),
            credentials,
            token
        );

    private async Task<DavResponse> SendCoreAsync(
        DavRequest spec,
        CalDavCredentials credentials,
        CancellationToken token
    )
    {
        var currentUri = spec.Uri;
        var sendAuth = true;
        var startedHttps = spec.Uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase);

        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            using var request = BuildHttpRequest(spec, currentUri, credentials, sendAuth);
            using var response = await SendSingleAsync(request, token);
            if (TryResolveRedirect(response, currentUri, hop, startedHttps, ref sendAuth, out var nextUri))
            {
                currentUri = nextUri;
                continue;
            }

            var bytes = await ReadBoundedBytesAsync(response.Content, token);
            var etag = ExtractEtag(response);
            return new(response.StatusCode, currentUri, bytes, etag);
        }

        throw CalendarException.Unavailable(DiscoveryFailedReason, "CalDAV redirect loop aborted.");
    }

    private static HttpRequestMessage BuildHttpRequest(
        DavRequest spec,
        Uri targetUri,
        CalDavCredentials credentials,
        bool sendAuth
    )
    {
        var request = new HttpRequestMessage(spec.Method, targetUri);
        if (sendAuth)
            request.Headers.Authorization = BuildAuthorization(credentials);
        if (!string.IsNullOrEmpty(spec.Depth))
            request.Headers.TryAddWithoutValidation("Depth", spec.Depth);
        if (!string.IsNullOrEmpty(spec.IfMatch))
            request.Headers.TryAddWithoutValidation("If-Match", spec.IfMatch);
        if (!string.IsNullOrEmpty(spec.IfNoneMatch))
            request.Headers.TryAddWithoutValidation("If-None-Match", spec.IfNoneMatch);
        if (spec.BodyBytes is not null)
        {
            var content = new ByteArrayContent(spec.BodyBytes);
            content.Headers.ContentType = spec.ContentType;
            request.Content = content;
        }
        return request;
    }

    private async Task<HttpResponseMessage> SendSingleAsync(HttpRequestMessage request, CancellationToken token)
    {
        try
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        }
        catch (HttpRequestException error)
        {
            throw CalendarException.Unavailable(
                DiscoveryFailedReason,
                $"Unable to reach CalDAV server: {error.Message}",
                error
            );
        }
        catch (TaskCanceledException error) when (!token.IsCancellationRequested)
        {
            throw CalendarException.Unavailable(DiscoveryFailedReason, "CalDAV request timed out.", error);
        }
    }

    private static bool TryResolveRedirect(
        HttpResponseMessage response,
        Uri currentUri,
        int hop,
        bool startedHttps,
        ref bool sendAuth,
        out Uri nextUri
    )
    {
        if (!IsRedirect(response.StatusCode) || response.Headers.Location is not { } location)
        {
            nextUri = currentUri;
            return false;
        }
        if (hop == MaxRedirects)
            throw CalendarException.Unavailable(
                DiscoveryFailedReason,
                "CalDAV server exceeded maximum redirect limit."
            );

        nextUri =
            location.IsAbsoluteUri && location.Scheme is "http" or "https"
                ? location
                : new Uri(currentUri, location.OriginalString);
        if (nextUri.Scheme is not ("http" or "https"))
            throw CalendarException.Unavailable(DiscoveryFailedReason, "CalDAV redirect targeted a non-HTTP scheme.");
        if (startedHttps && nextUri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase))
            sendAuth = false;
        return true;
    }

    private static string ExtractEtag(HttpResponseMessage response) =>
        response.Headers.ETag?.ToString()
        ?? (response.Headers.TryGetValues("ETag", out var vals) ? vals.FirstOrDefault() : null)
        ?? string.Empty;

    private static async Task<byte[]> ReadBoundedBytesAsync(HttpContent content, CancellationToken token)
    {
        if (content.Headers.ContentLength is > IcsCodec.MaxPayloadBytes)
            throw CalendarException.InvalidArgument(
                "ICS_PAYLOAD_TOO_LARGE",
                $"CalDAV response exceeds the {IcsCodec.MaxPayloadBytes} byte limit."
            );

        await using var stream = await content.ReadAsStreamAsync(token);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        var total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(chunk, token);
            if (read == 0)
                break;
            total += read;
            if (total > IcsCodec.MaxPayloadBytes)
                throw CalendarException.InvalidArgument(
                    "ICS_PAYLOAD_TOO_LARGE",
                    $"CalDAV response exceeds the {IcsCodec.MaxPayloadBytes} byte limit."
                );
            await buffer.WriteAsync(chunk.AsMemory(0, read), token);
        }
        return buffer.ToArray();
    }

    private static AuthenticationHeaderValue BuildAuthorization(CalDavCredentials credentials)
    {
        if (credentials.AuthMode == CalDavAuthMode.Bearer)
            return new AuthenticationHeaderValue("Bearer", credentials.Secret);
        var raw = Encoding.UTF8.GetBytes($"{credentials.Username}:{credentials.Secret}");
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(raw));
    }

    private static bool IsRedirect(HttpStatusCode status) =>
        status
            is HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found
                or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect;

    private static bool IsSuccessStatus(HttpStatusCode status) =>
        (int)status is >= HttpSuccessMin and <= HttpSuccessMax;

    private static void RequireMultiStatus(HttpStatusCode status, string reason, string label)
    {
        ThrowIfAuthFailed(status);
        if (status != HttpStatusCode.MultiStatus)
            throw CalendarException.Unavailable(reason, $"{label} returned HTTP {(int)status}.");
    }

    private static void ThrowIfAuthFailed(HttpStatusCode status)
    {
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw CalendarException.Unauthenticated(
                "CALDAV_AUTH_FAILED",
                $"CalDAV authentication failed with HTTP {(int)status}."
            );
    }

    private sealed record DavRequest(
        HttpMethod Method,
        Uri Uri,
        byte[]? BodyBytes,
        MediaTypeHeaderValue? ContentType,
        string? Depth,
        string? IfMatch,
        string? IfNoneMatch
    );

    private sealed record DavResponse(HttpStatusCode StatusCode, Uri EffectiveUri, byte[] Body, string Etag);
}
