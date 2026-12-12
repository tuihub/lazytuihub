using System.Diagnostics.CodeAnalysis;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace LazyTuiHub.Plugin.TuiHub.Calendar;

[SuppressMessage(
    "Security",
    "S5332:Using clear-text protocols is security-sensitive",
    Justification = "CalendarServer and Apple iCal XML namespace URIs are fixed RFC/protocol identifiers, not network requests."
)]
internal static class CalDavXml
{
    public static readonly XNamespace Dav = "DAV:";
    public static readonly XNamespace CalDav = "urn:ietf:params:xml:ns:caldav";
    public static readonly XNamespace CalendarServer = "http://calendarserver.org/ns/";
    public static readonly XNamespace AppleIcal = "http://apple.com/ns/ical/";
    private const string ResponseElement = "response";

    public const string DiscoveryPropfindBody = """
        <?xml version="1.0" encoding="utf-8"?>
        <D:propfind xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav" xmlns:CS="http://calendarserver.org/ns/" xmlns:A="http://apple.com/ns/ical/">
          <D:prop>
            <D:current-user-principal />
            <C:calendar-home-set />
            <D:resourcetype />
            <D:displayname />
            <C:calendar-description />
            <A:calendar-color />
            <CS:getctag />
            <D:current-user-privilege-set />
            <C:supported-calendar-component-set />
          </D:prop>
        </D:propfind>
        """;

    public const string HomePropfindBody = """
        <?xml version="1.0" encoding="utf-8"?>
        <D:propfind xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav">
          <D:prop>
            <C:calendar-home-set />
            <D:resourcetype />
          </D:prop>
        </D:propfind>
        """;

    public const string CalendarListPropfindBody = """
        <?xml version="1.0" encoding="utf-8"?>
        <D:propfind xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav" xmlns:CS="http://calendarserver.org/ns/" xmlns:A="http://apple.com/ns/ical/">
          <D:prop>
            <D:resourcetype />
            <D:displayname />
            <C:calendar-description />
            <A:calendar-color />
            <CS:getctag />
            <D:current-user-privilege-set />
            <C:supported-calendar-component-set />
          </D:prop>
        </D:propfind>
        """;

    public const string CalendarQueryEtagsBody = """
        <?xml version="1.0" encoding="utf-8"?>
        <C:calendar-query xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav">
          <D:prop>
            <D:getetag />
          </D:prop>
          <C:filter>
            <C:comp-filter name="VCALENDAR">
              <C:comp-filter name="VEVENT" />
            </C:comp-filter>
          </C:filter>
        </C:calendar-query>
        """;

    public static string BuildMultiGetBody(IEnumerable<string> hrefs)
    {
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="utf-8"?>""");
        sb.Append("""<C:calendar-multiget xmlns:D="DAV:" xmlns:C="urn:ietf:params:xml:ns:caldav">""");
        sb.Append("<D:prop><D:getetag /><C:calendar-data /></D:prop>");
        foreach (var href in hrefs)
            sb.Append("<D:href>").Append(SecurityElement.Escape(href)).Append("</D:href>");
        sb.Append("</C:calendar-multiget>");
        return sb.ToString();
    }

    public static XDocument ParseMultiStatus(byte[] xmlBytes)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            MaxCharactersFromEntities = 0,
            MaxCharactersInDocument = IcsCodec.MaxPayloadBytes,
        };
        try
        {
            using var stream = new MemoryStream(xmlBytes, writable: false);
            using var reader = XmlReader.Create(stream, settings);
            return XDocument.Load(reader, LoadOptions.None);
        }
        catch (Exception error)
        {
            throw CalendarException.Unavailable(
                "CALDAV_DISCOVERY_FAILED",
                $"Failed to parse CalDAV XML response: {error.Message}",
                error
            );
        }
    }

    public static string? ExtractHrefFromProperty(XDocument document, XName propertyName, Uri baseUri)
    {
        foreach (var prop in OkProps(document))
        {
            var element = prop.Element(propertyName);
            var href = element?.Element(Dav + "href")?.Value.Trim();
            if (!string.IsNullOrEmpty(href))
                return ResolveHref(baseUri, href);
        }
        return null;
    }

    public static IReadOnlyList<CalDavDiscoveredCalendar> ExtractCalendars(XDocument document, Uri baseUri)
    {
        var results = new List<CalDavDiscoveredCalendar>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var response in document.Descendants(Dav + ResponseElement))
        {
            var href = response.Element(Dav + "href")?.Value.Trim();
            if (string.IsNullOrEmpty(href))
                continue;

            var okProps = OkPropsInResponse(response).ToArray();
            if (okProps.Length == 0 || !IsVEventCalendar(okProps))
                continue;

            var resolvedUri = ResolveHref(baseUri, href);
            if (!seen.Add(resolvedUri))
                continue;

            var displayName = FirstValue(okProps, Dav + "displayname");
            var description = FirstValue(okProps, CalDav + "calendar-description");
            var color = CalendarSemantics.NormalizeColor(FirstValue(okProps, AppleIcal + "calendar-color"));
            var ctag = FirstValue(okProps, CalendarServer + "getctag");
            var writable = DetectWritable(okProps);

            if (string.IsNullOrWhiteSpace(displayName))
                displayName = DeriveCalendarTitleFromUri(resolvedUri);

            results.Add(new(resolvedUri, displayName, description, color, ctag, writable));
        }

        return results;
    }

    public static IReadOnlyList<CalDavEventMetadata> ExtractEventMetadata(XDocument document, Uri baseUri)
    {
        var list = new List<CalDavEventMetadata>();
        foreach (var response in document.Descendants(Dav + ResponseElement))
        {
            var href = response.Element(Dav + "href")?.Value.Trim();
            if (string.IsNullOrEmpty(href))
                continue;
            var okProps = OkPropsInResponse(response).ToArray();
            if (okProps.Length == 0)
                continue;
            var etag = FirstValue(okProps, Dav + "getetag");
            var resolved = ResolveHref(baseUri, href);
            if (SameCollectionPath(resolved, baseUri.AbsoluteUri))
                continue;
            list.Add(new(resolved, etag));
        }
        return list;
    }

    public static IReadOnlyList<CalDavEventResource> ExtractEventResources(XDocument document, Uri baseUri)
    {
        var list = new List<CalDavEventResource>();
        foreach (var response in document.Descendants(Dav + ResponseElement))
        {
            var href = response.Element(Dav + "href")?.Value.Trim();
            if (string.IsNullOrEmpty(href))
                continue;
            var okProps = OkPropsInResponse(response).ToArray();
            if (okProps.Length == 0)
                continue;
            var ics = FirstValue(okProps, CalDav + "calendar-data");
            if (string.IsNullOrWhiteSpace(ics))
                continue;
            var etag = FirstValue(okProps, Dav + "getetag");
            list.Add(new(ResolveHref(baseUri, href), etag, ics));
        }
        return list;
    }

    public static string ResolveHref(Uri baseUri, string href) =>
        Uri.TryCreate(href, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https"
            ? absolute.AbsoluteUri
            : new Uri(baseUri, href).AbsoluteUri;

    private static bool IsVEventCalendar(XElement[] okProps)
    {
        if (!okProps.Any(prop => prop.Element(Dav + "resourcetype")?.Element(CalDav + "calendar") is not null))
            return false;

        var componentSet = okProps
            .Select(prop => prop.Element(CalDav + "supported-calendar-component-set"))
            .FirstOrDefault(el => el is not null);
        if (componentSet is null)
            return true;

        var comps = componentSet.Elements(CalDav + "comp").ToArray();
        return comps.Length == 0
            || comps.Any(c =>
                string.Equals((string?)c.Attribute("name"), "VEVENT", StringComparison.OrdinalIgnoreCase)
            );
    }

    private static IEnumerable<XElement> OkProps(XDocument document) =>
        document.Descendants(Dav + ResponseElement).SelectMany(OkPropsInResponse);

    private static IEnumerable<XElement> OkPropsInResponse(XElement response)
    {
        foreach (var propstat in response.Elements(Dav + "propstat"))
        {
            var status = propstat.Element(Dav + "status")?.Value ?? string.Empty;
            if (!status.Contains(" 200 ", StringComparison.Ordinal))
                continue;
            if (propstat.Element(Dav + "prop") is { } prop)
                yield return prop;
        }
    }

    private static string FirstValue(XElement[] props, XName name)
    {
        foreach (var prop in props)
        {
            if (prop.Element(name) is { } element && !string.IsNullOrWhiteSpace(element.Value))
                return element.Value.Trim();
        }
        return string.Empty;
    }

    private static bool DetectWritable(XElement[] props)
    {
        var privilegeSet = props
            .Select(prop => prop.Element(Dav + "current-user-privilege-set"))
            .FirstOrDefault(el => el is not null);
        if (privilegeSet is null)
            return true;

        return privilegeSet
            .Elements(Dav + "privilege")
            .Any(privilege =>
                privilege.Element(Dav + "write") is not null
                || privilege.Element(Dav + "write-content") is not null
                || privilege.Element(Dav + "all") is not null
            );
    }

    private static bool SameCollectionPath(string left, string right) =>
        string.Equals(left.TrimEnd('/'), right.TrimEnd('/'), StringComparison.Ordinal);

    private static string DeriveCalendarTitleFromUri(string resolvedUri)
    {
        if (!Uri.TryCreate(resolvedUri, UriKind.Absolute, out var uri))
            return "CalDAV Calendar";
        var last = uri.AbsolutePath.Trim('/').Split('/').LastOrDefault();
        return string.IsNullOrWhiteSpace(last) ? uri.Host : Uri.UnescapeDataString(last);
    }
}
