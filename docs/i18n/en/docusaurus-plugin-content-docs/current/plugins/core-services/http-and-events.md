---
title: HTTP, Media & Events
description: Register plugin HTTP routes, sign private media tickets, obey keyed outbound HttpMessageHandler rules, and publish live SSE events.
sidebar_position: 2
---

## HTTP Routes & Structured Errors

Assign `registration.MapEndpoints` using ASP.NET Core Minimal APIs; the host mounts routes under `/api/plugins/{pluginId}` and enforces auth and active-state boundaries (see [Runtime Model & Four-Quadrant Routing](../architecture/runtime-and-routing.md)):

```csharp
registration.MapEndpoints = endpoints =>
{
    endpoints.MapGet("/items", (BookmarksStore store) => Results.Ok(new { items = store.ListVisible() }));
    endpoints.MapPost("/items", (CreateBookmarkRequest req, BookmarksStore store) =>
        Results.Created($"/items/{req.Id}", store.Upsert(req.Id, req.Title, req.Url))
    );
};
```

When an error response returns standard `google.rpc.Status` + `ErrorInfo` (`reason`, `domain`, `metadata`), `context.api.fetchJson` in the frontend rejects with a structured `PluginApiError` carrying those fields.

## Private Media Tickets (`IMediaTicketService`)

Native `<img src>`, `<audio src>`, and `<video src>` elements cannot attach `Authorization: Bearer` headers. Under access control, inject nullable `IMediaTicketService?` to sign short-lived read-only `?ticket=` URLs bound to one exact path and resource URI; every request (including `206 Partial Content` seeks) re-evaluates `IPermissionProvider`:

```csharp
static string BuildThumbnailUrl(string itemId, string assetId, PluginDb db, IMediaTicketService? tickets)
{
    var rawPath = $"/api/plugins/{PluginProject.Id}/media/thumbnails/{Uri.EscapeDataString(assetId)}";
    return tickets is null ? rawPath : tickets.SignPath(rawPath, db.ResourceUriFor("items", itemId));
}

registration.MapEndpoints = endpoints =>
{
    endpoints.MapGet("/media/thumbnails/{assetId}", (string assetId, MediaStore store, PluginDb db) =>
    {
        var file = store.ResolveThumbnail(assetId);
        return file is null || !db.Allows("items", AccessMode.Read, file.ItemId)
            ? Results.NotFound()
            : Results.File(file.FullPath, "image/jpeg", enableRangeProcessing: true);
    });
};
```

## Keyed Outbound `HttpMessageHandler`

Startup validation rejects unkeyed `HttpClient` or `HttpMessageHandler` registrations so one plugin cannot alter another's proxy, redirect, or TLS policy. Register a keyed handler under `PluginProject.Id` and send `PluginHttpIdentity.UserAgent`:

```csharp
var isWorker = registration.Configuration.GetValue<bool>("worker");
registration.Services.AddKeyedSingleton<HttpMessageHandler>(
    PluginProject.Id,
    (_, _) => new HttpClientHandler
    {
        AllowAutoRedirect = false,
        CheckCertificateRevocationList = isWorker,
        UseProxy = !isWorker,
    }
);

internal sealed class ExternalClient([FromKeyedServices(PluginProject.Id)] HttpMessageHandler handler)
{
    public async Task<string> FetchAsync(Uri uri, CancellationToken token)
    {
        using var client = new HttpClient(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(PluginHttpIdentity.UserAgent);
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(token);
    }
}
```

## Live SSE Event Broadcasting

After a background task or write endpoint mutates state, inject nullable `IWebEventBroadcaster?` to push events onto `/api/v1/events`; your frontend receives them pre-filtered by `pluginId` via `context.events.subscribe('bookmark.created', ...)`:

```csharp
broadcaster?.Publish(PluginProject.Id, "bookmark.created", new { id = bookmark.Id });
```
