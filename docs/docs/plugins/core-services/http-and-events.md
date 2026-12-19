---
title: HTTP、媒体与事件
description: 注册插件 HTTP 路由、签发私有媒体票据、遵循 Keyed 出站 HttpMessageHandler 约束，以及向前端广播 SSE 事件。
sidebar_position: 2
---

## HTTP 路由与结构化错误

通过 `registration.MapEndpoints` 注册标准 ASP.NET Core Minimal API，宿主自动挂载到 `/api/plugins/{pluginId}` 并施加安全边界（详见 [运行模型与四象限路由](../architecture/runtime-and-routing.md)）：

```csharp
registration.MapEndpoints = endpoints =>
{
    endpoints.MapGet("/items", (BookmarksStore store) => Results.Ok(new { items = store.ListVisible() }));
    endpoints.MapPost("/items", (CreateBookmarkRequest req, BookmarksStore store) =>
        Results.Created($"/items/{req.Id}", store.Upsert(req.Id, req.Title, req.Url))
    );
};
```

当拒绝响应返回标准 `google.rpc.Status` + `ErrorInfo`（`reason`、`domain`、`metadata`）时，前端 `context.api.fetchJson` 会自动抛出携带这些字段的结构化 `PluginApiError`，便于前端本地化报错。

## 私有媒体票据（`IMediaTicketService`）

浏览器原生的 `<img src>`、`<audio src>` 与 `<video src>` 无法携带 `Authorization: Bearer` 头。开启访问控制时，注入可空的 `IMediaTicketService?` 为精确只读路径签发短生命周期 `?ticket=`；宿主在每次请求（含 `206 Partial Content` 分片拖拽）时都会实时重算 `IPermissionProvider` 权限：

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

## Keyed 出站 `HttpMessageHandler`

为了防止单个插件覆盖共享 DI 容器中的代理、重定向或 TLS 策略，启动校验拒绝未带 Key 的 `HttpClient` / `HttpMessageHandler` 注册。请按 `PluginProject.Id` 注册 Keyed `HttpMessageHandler`，并在访问外部站点时附带真实的 `PluginHttpIdentity.UserAgent`：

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

## SSE 实时事件广播

在后台任务或写操作变更数据后，通过可空注入的 `IWebEventBroadcaster?` 向 `/api/v1/events` 发布事件，前端通过 `context.events.subscribe('bookmark.created', ...)` 接收已按当前 `pluginId` 预过滤的推送：

```csharp
broadcaster?.Publish(PluginProject.Id, "bookmark.created", new { id = bookmark.Id });
```
