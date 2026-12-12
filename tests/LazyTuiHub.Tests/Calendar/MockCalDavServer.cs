using System.Collections.Concurrent;
using System.Net;
using System.Security;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Tests.Calendar;

internal sealed class MockCalDavServer : IAsyncDisposable
{
    private readonly WebApplication app;
    public string ExpectedUsername { get; set; } = "alice";
    public string ExpectedPassword { get; set; } = "app-secret-123";
    public string? ExpectedBearerToken { get; set; }
    public bool FailNextReport { get; set; }
    public int ReportQueryCount { get; private set; }
    public int ReportMultiGetCount { get; private set; }
    public int PropfindCount { get; private set; }
    public List<string> ObservedMultiGetHrefs { get; } = [];
    public bool ObservedWellKnownRedirectWithAuth { get; private set; }

    public ConcurrentDictionary<string, MockCalendar> Calendars { get; } = new(StringComparer.Ordinal);

    private MockCalDavServer(WebApplication app) => this.app = app;

    public Uri BaseUri => new(app.Urls.Single());

    public static async Task<MockCalDavServer> StartAsync(CancellationToken token)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var server = new MockCalDavServer(app);
        server.MapRoutes(app);
        await app.StartAsync(token);
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync(CancellationToken.None);
        await app.DisposeAsync();
    }

    private void MapRoutes(WebApplication web)
    {
        web.Map("/.well-known/caldav", (HttpContext ctx) =>
        {
            if (IsAuthorized(ctx))
                ObservedWellKnownRedirectWithAuth = true;
            ctx.Response.StatusCode = (int)HttpStatusCode.MovedPermanently;
            ctx.Response.Headers.Location = "/dav/root/";
            return Task.CompletedTask;
        });

        web.Map("/dav/{**rest}", HandleDavAsync);
    }

    private async Task HandleDavAsync(HttpContext ctx)
    {
        if (!IsAuthorized(ctx))
        {
            ctx.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
            ctx.Response.Headers.WWWAuthenticate = "Basic realm=\"MockCalDAV\"";
            return;
        }

        var path = ctx.Request.Path.Value ?? "/";
        var method = ctx.Request.Method.ToUpperInvariant();
        var depth = ctx.Request.Headers["Depth"].FirstOrDefault() ?? "0";
        var body = await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync();

        if (method == "PROPFIND")
        {
            PropfindCount++;
            if (path.TrimEnd('/') == "/dav/root")
            {
                await WriteMultiStatusAsync(
                    ctx,
                    """
                    <D:response>
                      <D:href>/dav/root/</D:href>
                      <D:propstat>
                        <D:prop>
                          <D:current-user-principal><D:href>/dav/principals/alice/</D:href></D:current-user-principal>
                        </D:prop>
                        <D:status>HTTP/1.1 200 OK</D:status>
                      </D:propstat>
                    </D:response>
                    """
                );
                return;
            }

            if (path.TrimEnd('/') == "/dav/principals/alice")
            {
                await WriteMultiStatusAsync(
                    ctx,
                    """
                    <D:response>
                      <D:href>/dav/principals/alice/</D:href>
                      <D:propstat>
                        <D:prop>
                          <C:calendar-home-set><D:href>/dav/calendars/alice/</D:href></C:calendar-home-set>
                        </D:prop>
                        <D:status>HTTP/1.1 200 OK</D:status>
                      </D:propstat>
                    </D:response>
                    """
                );
                return;
            }

            if (path.TrimEnd('/') == "/dav/calendars/alice")
            {
                var sb = new StringBuilder();
                sb.Append(
                    """
                    <D:response>
                      <D:href>/dav/calendars/alice/</D:href>
                      <D:propstat>
                        <D:prop><D:resourcetype><D:collection /></D:resourcetype></D:prop>
                        <D:status>HTTP/1.1 200 OK</D:status>
                      </D:propstat>
                    </D:response>
                    """
                );
                if (depth != "0")
                {
                    foreach (var cal in Calendars.Values.OrderBy(c => c.Slug, StringComparer.Ordinal))
                        sb.Append(BuildCalendarPropResponse(cal));
                }
                await WriteMultiStatusAsync(ctx, sb.ToString());
                return;
            }

            if (TryMatchCalendar(path, out var singleCal))
            {
                await WriteMultiStatusAsync(ctx, BuildCalendarPropResponse(singleCal));
                return;
            }

            ctx.Response.StatusCode = (int)HttpStatusCode.NotFound;
            return;
        }

        if (method == "REPORT" && TryMatchCalendar(path, out var reportCal))
        {
            if (FailNextReport)
            {
                ctx.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                return;
            }

            if (body.Contains("calendar-multiget", StringComparison.Ordinal))
            {
                ReportMultiGetCount++;
                var doc = XDocument.Parse(body);
                XNamespace dav = "DAV:";
                var requested = doc.Descendants(dav + "href").Select(h => h.Value.Trim()).ToArray();
                ObservedMultiGetHrefs.AddRange(requested);
                var sb = new StringBuilder();
                foreach (var href in requested)
                {
                    var key = href.Split('/').Last();
                    if (!reportCal.Items.TryGetValue(key, out var item))
                        continue;
                    sb.Append(
                        $"""
                        <D:response>
                          <D:href>/dav/calendars/alice/{reportCal.Slug}/{key}</D:href>
                          <D:propstat>
                            <D:prop>
                              <D:getetag>{SecurityElement.Escape(item.Etag)}</D:getetag>
                              <C:calendar-data>{SecurityElement.Escape(item.Ics)}</C:calendar-data>
                            </D:prop>
                            <D:status>HTTP/1.1 200 OK</D:status>
                          </D:propstat>
                        </D:response>
                        """
                    );
                }
                await WriteMultiStatusAsync(ctx, sb.ToString());
                return;
            }

            ReportQueryCount++;
            var querySb = new StringBuilder();
            foreach (var (key, item) in reportCal.Items.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                querySb.Append(
                    $"""
                    <D:response>
                      <D:href>/dav/calendars/alice/{reportCal.Slug}/{key}</D:href>
                      <D:propstat>
                        <D:prop>
                          <D:getetag>{SecurityElement.Escape(item.Etag)}</D:getetag>
                        </D:prop>
                        <D:status>HTTP/1.1 200 OK</D:status>
                      </D:propstat>
                    </D:response>
                    """
                );
            }
            await WriteMultiStatusAsync(ctx, querySb.ToString());
            return;
        }

        if (TryMatchEvent(path, out var evCal, out var fileKey))
        {
            if (method == "PUT")
            {
                if (!evCal.Writable)
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                    return;
                }
                var ifNoneMatch = ctx.Request.Headers["If-None-Match"].FirstOrDefault();
                var ifMatch = ctx.Request.Headers["If-Match"].FirstOrDefault();
                var exists = evCal.Items.TryGetValue(fileKey, out var current);

                if (ifNoneMatch == "*" && exists)
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.PreconditionFailed;
                    return;
                }
                if (!string.IsNullOrEmpty(ifMatch) && (!exists || current!.Etag != ifMatch))
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.PreconditionFailed;
                    return;
                }

                var newEtag = $"\"etag-{Guid.NewGuid():N}\"";
                evCal.Items[fileKey] = new MockEventItem(body, newEtag);
                evCal.Ctag = $"ctag-{Guid.NewGuid():N}";
                ctx.Response.StatusCode = exists ? (int)HttpStatusCode.NoContent : (int)HttpStatusCode.Created;
                ctx.Response.Headers.ETag = newEtag;
                return;
            }

            if (method == "DELETE")
            {
                if (!evCal.Writable)
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                    return;
                }
                var ifMatch = ctx.Request.Headers["If-Match"].FirstOrDefault();
                if (!evCal.Items.TryGetValue(fileKey, out var current))
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.NotFound;
                    return;
                }
                if (!string.IsNullOrEmpty(ifMatch) && current.Etag != ifMatch)
                {
                    ctx.Response.StatusCode = (int)HttpStatusCode.PreconditionFailed;
                    return;
                }
                evCal.Items.TryRemove(fileKey, out _);
                evCal.Ctag = $"ctag-{Guid.NewGuid():N}";
                ctx.Response.StatusCode = (int)HttpStatusCode.NoContent;
                return;
            }
        }

        ctx.Response.StatusCode = (int)HttpStatusCode.NotFound;
    }

    private bool IsAuthorized(HttpContext ctx)
    {
        var header = ctx.Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrEmpty(header))
            return false;
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = header["Bearer ".Length..].Trim();
            return !string.IsNullOrEmpty(ExpectedBearerToken)
                && string.Equals(token, ExpectedBearerToken, StringComparison.Ordinal);
        }
        if (header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            var encoded = header["Basic ".Length..].Trim();
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            return string.Equals(decoded, $"{ExpectedUsername}:{ExpectedPassword}", StringComparison.Ordinal);
        }
        return false;
    }

    private bool TryMatchCalendar(string path, out MockCalendar calendar)
    {
        var parts = path.Trim('/').Split('/');
        if (parts is ["dav", "calendars", "alice", var slug] && Calendars.TryGetValue(slug, out var found))
        {
            calendar = found;
            return true;
        }
        calendar = null!;
        return false;
    }

    private bool TryMatchEvent(string path, out MockCalendar calendar, out string fileKey)
    {
        var parts = path.Trim('/').Split('/');
        if (parts is ["dav", "calendars", "alice", var slug, var file] && Calendars.TryGetValue(slug, out var found))
        {
            calendar = found;
            fileKey = file;
            return true;
        }
        calendar = null!;
        fileKey = string.Empty;
        return false;
    }

    private static string BuildCalendarPropResponse(MockCalendar cal)
    {
        var privXml = cal.Writable
            ? "<D:privilege><D:read /></D:privilege><D:privilege><D:write /></D:privilege>"
            : "<D:privilege><D:read /></D:privilege>";
        var compXml = cal.SupportsVEvent ? "<C:comp name=\"VEVENT\" />" : "<C:comp name=\"VTODO\" />";
        return $"""
            <D:response>
              <D:href>/dav/calendars/alice/{cal.Slug}/</D:href>
              <D:propstat>
                <D:prop>
                  <D:resourcetype><D:collection /><C:calendar /></D:resourcetype>
                  <D:displayname>{SecurityElement.Escape(cal.DisplayName)}</D:displayname>
                  <C:calendar-description>{SecurityElement.Escape(cal.Description)}</C:calendar-description>
                  <A:calendar-color>{SecurityElement.Escape(cal.Color)}</A:calendar-color>
                  <CS:getctag>{SecurityElement.Escape(cal.Ctag)}</CS:getctag>
                  <D:current-user-privilege-set>{privXml}</D:current-user-privilege-set>
                  <C:supported-calendar-component-set>{compXml}</C:supported-calendar-component-set>
                </D:prop>
                <D:status>HTTP/1.1 200 OK</D:status>
              </D:propstat>
            </D:response>
            """;
    }

    private static async Task WriteMultiStatusAsync(HttpContext ctx, string innerResponses)
    {
        ctx.Response.StatusCode = (int)HttpStatusCode.MultiStatus;
        ctx.Response.ContentType = "application/xml; charset=utf-8";
        var xml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <D:multistatus xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav" xmlns:CS="http://calendarserver.org/ns/" xmlns:A="http://apple.com/ns/ical/">
              {innerResponses}
            </D:multistatus>
            """;
        await ctx.Response.WriteAsync(xml, Encoding.UTF8);
    }

    public sealed class MockCalendar(string slug, string displayName, string color, bool writable)
    {
        public string Slug { get; } = slug;
        public string DisplayName { get; set; } = displayName;
        public string Description { get; set; } = string.Empty;
        public string Color { get; set; } = color;
        public bool Writable { get; set; } = writable;
        public bool SupportsVEvent { get; set; } = true;
        public string Ctag { get; set; } = "ctag-initial";
        public ConcurrentDictionary<string, MockEventItem> Items { get; } = new(StringComparer.Ordinal);
    }

    public sealed record MockEventItem(string Ics, string Etag);
}
