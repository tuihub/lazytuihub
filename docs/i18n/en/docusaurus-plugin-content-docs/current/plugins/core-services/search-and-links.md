---
title: Global Search & Deep Links
description: Connect to Cmd/Ctrl+K workspace search via SqliteFtsIndex and registration.Search, and map lazytuihub:// URIs to page sub-routes via ResourceLinks.
sidebar_position: 5
---

The host never queries plugin SQLite tables directly. Plugins opt into workspace search and cross-plugin navigation through declarative contracts so space isolation and item-level deny rules are always honored.

## Integrating with `Cmd/Ctrl+K` Search

1. Create a plugin-prefixed FTS5 table inside a migration with `SqliteFtsIndex.CreateTableSql(PluginProject.Id, "items_search")`, and call `searchIndex.Index(...)` / `Remove(...)` inside the same `db.Transaction` as domain writes.
2. Assign `registration.Search` in `Configure`, always checking `db.ReadScope(...)` and attaching a canonical `ResourceUri` to every hit:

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

> **Tip**: Quote queries containing hyphens or punctuation before passing them to FTS5. For CJK text or short substrings, append a fallback `LIKE` query bounded by the same `CollectionReadScope` whenever FTS5 returns fewer than `limit` hits.

## Mapping Cross-Plugin Deep Links (`ResourceLinks`)

Register unidirectional patterns on `registration.ResourceLinks` to map `lazytuihub://<space>/<pluginKey>/...` onto page sub-routes (`context.navigation.path`). Once registered, `Cmd/Ctrl+K` results, peer calls to `context.openResource(uri)`, and browser `/open?uri=...` links route straight into your view:

```csharp
var pluginKey = ResourceUri.PluginKey(PluginProject.Id);

// lazytuihub://<space>/acme.bookmarks/items/<id> -> /plugins/<pluginId>/bookmarks/items/<id>
registration.ResourceLinks.Add(new(pluginKey, "items/{id}", "bookmarks", "/items/{id}"));
registration.ResourceLinks.Add(new(pluginKey, "items", "bookmarks", ""));
```
