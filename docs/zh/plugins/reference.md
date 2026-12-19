---
title: 核心契约与进阶参考
description: 按需查阅四象限 URL 规则、进程模式、细粒度读过滤、幂等回执、流媒体票据、远程 CLI 与完整前端上下文 API。
---

本页集中整理教程主线中刻意省略的细节与进阶契约，适合在开发特定功能时按需查阅。

## 四象限路由与进程加载模式

### 四象限 URL 命名空间

| 象限 | URL 路径 | 宿主边界保障 |
| --- | --- | --- |
| 宿主前端 | `/`、`/assets/*`、`/open`、`/nodes`、`/workflows`、`/operations`、`/settings` | 宿主外壳 SPA；`/open?uri=...` 桥接 `lazytuihub://...` 资源深链。 |
| 宿主后端 API | `/api/v1/*`、`/api/v1/events` | 宿主控制面、会话接口与 SSE 实时事件流。 |
| 插件前端 | `/plugins/{pluginId}/{pageId}/*`、`/plugins/{pluginId}/assets/*` | `"assets"` 为保留页面 ID，启动校验会拒绝；插件未激活时返回 `404`。 |
| 插件后端 API | `/api/plugins/{pluginId}/*` | 第三方插件不限制协议格式，自动继承 HTTPS、`Access:Enabled=true` 鉴权、`Cache-Control: no-store`、`X-LazyTuiHub-Space` 与未激活 `404`。 |

### 进程模式与远程 CLI 客户端（`IPluginFrontend`）

| 进程模式 | 加载的入口点 | 说明 |
| --- | --- | --- |
| 主服务 / Web 宿主 | `Server` | 加载服务、HTTP 端点、工作流节点、后台任务并托管内嵌 Web UI |
| 无头工作节点（`--worker=true`） | `Server` | 加载同一份插件 DLL 执行工作流节点，不映射 Web UI |
| 本地 CLI | `Server` 与 `Client` | 直接在进程内执行 `[Capability]` 命令 |
| 远程 CLI（`--endpoint`） | `Client` | 通过宿主注入的已认证 `HttpClient` 调用远端主节点 |

若需要支持 `--endpoint https://...` 远程 CLI，可在 `.csproj` 追加 `<PluginEntryPoint Include="Client" Type="..." />` 并实现 `IPluginFrontend`：

```csharp
using LazyTuiHub.Sdk;

internal sealed class DailyJournalClient : IPluginFrontend
{
    public void Configure(PluginServices registration) =>
        registration.AddCapabilities<RemoteDailyJournalOperations>("daily-journal");
}
```

## 资源 URI、细粒度读过滤与幂等回执

### 紧凑 RFC 3986 资源 URI 规则

```text
lazytuihub://<space>/<pluginKey>[/<subpath...>]
```

- **`<space>`**：`1..63` 位小写 ASCII DNS 标签（`a-z`、`0-9`、段内 `-`），`"core"` 与 `"system"` 为宿主保留字。
- **`<pluginKey>`**：省略 `"lazytuihub.plugin."` 前缀后的插件短键（例如 `examples.daily-journal`）。
- **`<subpath...>`**：第三方插件可在自身 `<pluginKey>` 下使用任意合法规范 RFC 3986 子路径（总长不超过 `2048` 字符，不含 `?query` 或 `#fragment`）；官方内置插件按 Google AIP-122 复数集合命名（完整接口见 [HTTP API 参考](../../api/index.md)）。
- **前缀隔离校验**：`Pages.RequiredReadResource`、`FilesystemBrowsePermissions` 与工作流节点的 `DataAccess` 必须指向插件自身的 `PluginId`，启动校验会拒绝跨插件声明权限前缀。

### 细粒度集合读过滤（`CollectionReadScope`）

当部署策略同时包含集合级允许与单条显式拒绝（或仅授权特定子条目）时，使用 `db.ReadScope`、`db.ReadableChildrenJson` 与 `db.ExcludedChildrenJson` 过滤列表与 FTS5 结果：

```csharp
public IReadOnlyList<JournalEntry> ListVisible()
{
    var scope = db.ReadScope(EntriesCollection);
    if (scope.IsEmpty)
        return [];

    using var connection = db.OpenScoped();
    using var command = connection.CreateCommand();
    command.CommandText = $"""
        SELECT entry_date, title, summary, model, used_llm, activities_json, updated_at
        FROM {entriesTable}
        WHERE account_id = $account
          AND ($allowed IS NULL OR entry_date IN (SELECT value FROM json_each($allowed)))
          AND ($excluded IS NULL OR entry_date NOT IN (SELECT value FROM json_each($excluded)))
        ORDER BY entry_date DESC
        """;
    command.AddValues(
        ("$account", db.CurrentSpace),
        ("$allowed", db.ReadableChildrenJson(EntriesCollection)),
        ("$excluded", db.ExcludedChildrenJson(EntriesCollection))
    );
    return ReadEntries(command);
}
```

使用 FTS5 搜索时传入同一 `scope`（对含连字符的查询词加双引号转义）：

```csharp
var ftsQuery = "\"" + trimmed.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"*";
var matchedDates = db.Fts("entries_search")
    .Search(ftsQuery, db.CurrentSpace, scope.IncludedIds, scope.ExcludedIds);
```

### 事务内幂等回执

需要按客户端 `requestId` 去重的写接口，可在 `db.Transaction(...)` 内部调用 `db.TryReadReceipt` 与 `db.WriteReceipt`：

```csharp
if (!string.IsNullOrEmpty(requestId))
{
    var existing = db.TryReadReceipt(connection, transaction, "entries.create", requestId);
    if (existing is not null)
        return LoadById(connection, transaction, existing.ResourceId);
}
// 执行业务写入后在同一事务中记录回执
if (!string.IsNullOrEmpty(requestId))
    db.WriteReceipt(connection, transaction, "entries.create", requestId, id, payloadHash);
```

## 私有媒体票据与结构化错误

浏览器原生的 `<img src="...">` 与 `<audio src="...">` 无法携带 `Authorization: Bearer` 头。在 `Access:Enabled=true` 模式下，注入 `IMediaTicketService` 为单资源只读路径签发短生命周期 `?ticket=` 票据；宿主会在每次请求（包括 `206 Partial Content` 分片拖拽）时重新校验当前 `IPermissionProvider`：

```csharp
string BuildThumbnailUrl(string itemId, string assetId, PluginDb db, IMediaTicketService? tickets)
{
    var rawPath = $"/api/plugins/{PluginProject.Id}/media/thumbnails/{Uri.EscapeDataString(assetId)}";
    return tickets is null
        ? rawPath
        : tickets.SignPath(rawPath, db.ResourceUriFor("items", itemId));
}

registration.MapEndpoints = endpoints =>
{
    endpoints.MapGet(
        "/media/thumbnails/{assetId}",
        (string assetId, MyMediaStore store, PluginDb db) =>
        {
            var file = store.ResolveThumbnail(assetId);
            if (file is null || !db.Allows("items", AccessMode.Read, file.ItemId))
                return Results.NotFound();
            return Results.File(file.FullPath, "image/jpeg", enableRangeProcessing: true);
        }
    );
};
```

如果插件业务拒绝响应返回标准 `google.rpc.Status` + `ErrorInfo`（含 `reason`、`domain`、`metadata`），前端 `context.api.fetchJson` 会自动抛出携带这些字段的结构化 `PluginApiError`。

## 前端挂载上下文与打包速查

### `PluginMountContext` 完整成员

| 成员 | 用途与防冲突约束 |
| --- | --- |
| `pluginId`、`pageId`、`session`、`accessEnabled`、`activePluginIds`、`reducedMotion` | 实时只读属性；`session` 提供 `username`、`space`、`expiresAt` 与编译后的 `grants` |
| `signal` | 在页面卸载、切换空间或注销时自动中止，自动联动 `context.api` |
| `api` | `fetch` / `fetchJson<T>`；相对路径解析到 `/api/plugins/{pluginId}/`，`/` 开头解析到宿主根路径 |
| `navigation` | 限定在 `/plugins/{pluginId}/{pageId}` 下的双向子路由（`path`、`searchParams`、`navigate`、`subscribe`） |
| `storage` | 按集群与插件 ID 自动加前缀隔离的键值存储（请勿直接读写 `window.localStorage`） |
| `theme`、`locale` | 实时 `SubscribableValue`（`'light' \| 'dark'` 与 `'en-US' \| 'zh-CN'`） |
| `shortcuts` | 仅在前台生效的快捷键注册器，自动在输入框、IME 与宿主弹窗打开时抑制 |
| `events` | 按当前 `pluginId` 预过滤的实时 SSE 事件流 |
| `media` | 宿主跨页持久 `<audio>` 队列控制器，支持 `[startSec, endSec)` 分轨与续播进度回调 |
| `notify`、`browseDirectory`、`setPageBadge`、`openResource` | 宿主通知、服务端目录选择器（需在 `FilesystemBrowsePermissions` 声明自身资源权限）、侧栏角标与 `lazytuihub://` 跳转 |

### 独立插件 Vite 库模式配置与注意事项

仓外插件只需将入口构建为单文件 ESM（`web/dist/index.js` + 可选 `web/dist/style.css`）：

```js
import { resolve } from 'node:path';
import { defineConfig } from 'vite';

export default defineConfig({
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    cssCodeSplit: false,
    lib: {
      entry: resolve(process.cwd(), 'src/index.ts'),
      formats: ['es'],
      fileName: () => 'index.js',
      cssFileName: 'style',
    },
  },
});
```

- 若使用 React、Vue 或独立状态库（TanStack Query、Zustand、Pinia），请在每次 `mount()` 中创建新实例并在 `unmount()` 中彻底释放，不要在模块顶层缓存跨会话状态。
- 调用官方插件的 Proto3 HTTP 接口时，规范 Proto3 JSON 会省略零值字段（`false`、`0`、`""`、`[]`、`{}`），前端解析时需补齐默认值。
