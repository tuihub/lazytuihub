---
title: 全局搜索与资源深链
description: 用 SqliteFtsIndex 与 registration.Search 接入 Cmd/Ctrl+K 工作区搜索，并用 ResourceLinks 将 lazytuihub:// URI 映射到页面子路由。
sidebar_position: 5
---

宿主绝不绕过插件直接查询插件私有的 SQLite 表。全局搜索与跨插件跳转都由插件按契约主动提供，从而天然遵守空间隔离与单条权限拒绝规则。

## 接入 `Cmd/Ctrl+K` 全局搜索

1. 在迁移中用 `SqliteFtsIndex.CreateTableSql(PluginProject.Id, "items_search")` 创建带前缀的 FTS5 虚拟表，并在业务写入的同一 `db.Transaction` 中调用 `searchIndex.Index(...)` / `Remove(...)` 保持强一致。
2. 在 `Configure` 中赋值 `registration.Search`，搜索前必须先读取 `db.ReadScope(...)` 并为每条命中附带规范 `ResourceUri`：

```csharp
registration.Search = (services, query, _) =>
    ValueTask.FromResult(
        services.GetRequiredService<BookmarksStore>().SearchWorkspaceHits(query.Text, query.Limit)
    );

public IReadOnlyList<PluginSearchHit> SearchWorkspaceHits(string query, int limit)
{
    var trimmed = query.Trim();
    if (trimmed.Length == 0 || limit <= 0)
        return [];

    var scope = db.ReadScope("items");
    if (scope.IsEmpty)
        return [];

    var ftsQuery = "\"" + trimmed.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"*";
    var ids = searchIndex.Search(ftsQuery, db.CurrentSpace, scope.IncludedIds, scope.ExcludedIds);

    return LoadByIds(ids, limit)
        .Select(item => new PluginSearchHit("bookmarks", item.Title, db.ResourceUriFor("items", item.Id), item.Url))
        .ToArray();
}
```

> **提示**：查询词包含连字符等符号时必须加双引号转义；对于中文或短子串，可在 FTS5 结果不足 `limit` 时补充一层受同一 `CollectionReadScope` 约束的 `LIKE` 回退查询。

## 声明跨插件深链映射（`ResourceLinks`）

通过 `registration.ResourceLinks` 将规范 `lazytuihub://<space>/<pluginKey>/...` 路径单向映射到页面子路由（传给前端 `context.navigation.path`）。一旦注册，`Cmd/Ctrl+K` 搜索命中、其他插件的 `context.openResource(uri)` 以及浏览器 `/open?uri=...` 都会自动直达对应详情页：

```csharp
var pluginKey = ResourceUri.PluginKey(PluginProject.Id);

// lazytuihub://<space>/acme.bookmarks/items/<id> -> /plugins/<pluginId>/bookmarks/items/<id>
registration.ResourceLinks.Add(new(pluginKey, "items/{id}", "bookmarks", "/items/{id}"));
registration.ResourceLinks.Add(new(pluginKey, "items", "bookmarks", ""));
```
