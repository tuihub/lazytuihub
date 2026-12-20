---
title: 数据持久化
sidebar_position: 2
---

LazyTuiHub 默认按 `PluginId` 为每个插件分配隔离的数据存储，不与宿主或其他插件共享数据库。在 `Configure(PluginRegistration registration)` 中通过以下入口读取当前部署的存储配置：

- `registration.Storage`：数据库存储后端配置（按部署模式提供 SQLite 独立数据目录或 PostgreSQL 独立 Schema）。
- `registration.PluginDataDirectory`：本地文件目录（位于 `{workspace}/plugin-data/<PluginId>`）。
- `registration.Access`：当前数据空间与资源权限上下文（`IPluginAccess`）。

> 以上对象均按插件独立创建，不会自动注册到全局依赖注入容器；请在 `Configure` 中显式传入你自己的存储服务。

## SQL

本节以 `LazyTuiHub.Sdk` 同包内置的 `LazyTuiHub.Sdk.Sqlite` 工具为主线演示。如果你希望使用 Dapper、linq2db、EF Core 等自有方案，可直接从 `registration.Storage` 读取隔离路径或连接信息自行建连，或直接对 `db.Open()` 返回的标准 `SqliteConnection` 接管，无需绑定 SDK 的迁移或查询工具。

### 数据库连接

#### SQLite

SQLite 为默认部署模式，此时 `registration.Storage` 为 `ISqlitePluginStorage`，指向插件独立数据目录。最常规的做法是在 `Configure` 中调用 `AddSqliteDatabase` 创建私有库并执行迁移：

```csharp
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.Extensions.DependencyInjection;

internal sealed class NotesPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        var db = registration.AddSqliteDatabase([InitialMigration]);
        registration.Services.AddSingleton(_ => new NoteRepository(db, registration.Access));
    }
}
```

- `AddSqliteDatabase` 默认在插件数据目录下创建 `data.db`（开启 WAL、`busy_timeout` 与外键约束），并在宿主退出时自动释放连接池；该工具复用宿主自带的 `Microsoft.Data.Sqlite`，无需附带额外依赖即可单 DLL 分发。
- 需要自定义文件名、关闭外键或自行管理生命周期时，调用 `registration.Storage.OpenDatabase("notes.db", foreignKeys: true)`；若完全脱离 SDK 工具改用 EF Core / LiteDB 等引擎，调用 `registration.Storage.RequireSqlite().DatabasePath("notes.db")` 获取隔离路径即可（引入的第三方 NuGet 依赖与 `.deps.json` 随程序集放入插件目录）。

#### PostgreSQL（接口预留）

未来支持 PostgreSQL 部署时，宿主将按 `PluginId` 分配独立 Schema，并通过 `IPostgreSqlPluginStorage` 提供 `ConnectionString` 与 `Schema`。SDK 已在接口层预留 `IPostgreSqlPluginStorage` 与 `IPostgreSqlStorageHelper`（当前版本尚未实现运行时支持）；如需提前预留多后端适配，可在 `Configure` 中对 `registration.Storage` 做类型匹配：

```csharp
switch (registration.Storage)
{
    case ISqlitePluginStorage sqlite:
        // SQLite 初始化
        break;
    case IPostgreSqlPluginStorage postgres:
        // 未来 PostgreSQL（postgres.ConnectionString / postgres.Schema）适配入口
        throw new NotSupportedException("PostgreSQL backend is not implemented yet.");
}
```

### 结构迁移

每个插件独占数据库文件，表名与索引名直接使用普通名称，无需前缀：

```csharp
private static readonly MigrationStep InitialMigration = MigrationStep.Sql(
    "20261220_01_notes",
    """
    CREATE TABLE notes (
        account_id TEXT NOT NULL,
        id TEXT NOT NULL,
        title TEXT NOT NULL,
        body TEXT NOT NULL,
        updated_at TEXT NOT NULL,
        PRIMARY KEY (account_id, id)
    );
    CREATE INDEX idx_notes_by_space_updated ON notes(account_id, updated_at DESC);
    """
);
```

- `MigrationStep` 按 `Id` 字典序在独立事务中各执行一次（`Id` 不能以 `R__` 开头）。**已执行的步骤不可修改或删除**，否则启动时会因校验和不匹配或版本回退而仅阻止当前插件激活；结构变更须追加新步骤。
- 对已有数据库执行待处理迁移前，自动生成 `<库名>.pre-migrate.db.bak` 在线快照。
- **视图、触发器与代码迁移**：维护视图或触发器时，可通过 `AddSqliteDatabase(migrations, repeatables)` 传入 `RepeatableMigration`，SQL 变化时会在版本化迁移后自动重跑；需要用 C# 计算的数据迁移使用 `MigrationStep.Code(id, (conn, tx) => ...)`。

### 读写、事务与权限

常规读写将 `access.CurrentSpace` 写入空间列，通过传入 `access` 的 `Transaction` / `Open` 重载在打开连接前自动校验集合或条目权限：

```csharp
using System.Globalization;
using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;

internal sealed class NoteRepository(PluginSqliteDatabase db, IPluginAccess access)
{
    private const string Collection = "notes";

    public void Save(string id, string title, string body)
    {
        var space = access.CurrentSpace;
        var updated = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        db.Transaction(
            access,
            Collection,
            AccessMode.Write,
            (conn, tx) =>
            {
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO notes(account_id, id, title, body, updated_at)
                    VALUES ($account, $id, $title, $body, $updated)
                    ON CONFLICT(account_id, id) DO UPDATE SET
                        title = excluded.title,
                        body = excluded.body,
                        updated_at = excluded.updated_at
                    """;
                cmd.AddValues(
                    ("$account", space),
                    ("$id", id),
                    ("$title", title),
                    ("$body", body),
                    ("$updated", updated)
                );
                cmd.ExecuteNonQuery();
            },
            itemId: id
        );
    }

    public Note? Get(string id)
    {
        using var conn = db.Open(access, Collection, AccessMode.Read, id);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, title, body, updated_at
            FROM notes
            WHERE account_id = $account AND id = $id
            """;
        cmd.AddValues(("$account", access.CurrentSpace), ("$id", id));

        using var reader = cmd.ExecuteReader();
        return reader.Read()
            ? new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.ReadUtc("updated_at"))
            : null;
    }
}

internal sealed record Note(string Id, string Title, string Body, DateTimeOffset UpdatedAt);
```

`Transaction` 使用立即写事务，正常返回自动提交、抛出异常自动回滚；无请求上下文的后台任务或跨空间维护直接调用无 `access` 参数的 `db.Open()` / `db.Transaction(...)`。

#### 条目级权限过滤与全文检索

当调用方可能只拥有集合中部分条目的读权限时，列表查询使用 `access.ReadScope` + `db.OpenScoped(access)` 过滤可见子集：

```csharp
public IReadOnlyList<string> ListVisibleIds()
{
    if (access.ReadScope(Collection).IsEmpty)
        return [];

    using var conn = db.OpenScoped(access);
    using var cmd = conn.CreateCommand();
    cmd.CommandText = """
        SELECT id FROM notes
        WHERE account_id = $account
          AND ($allowed IS NULL OR id IN (SELECT value FROM json_each($allowed)))
          AND ($excluded IS NULL OR id NOT IN (SELECT value FROM json_each($excluded)))
        ORDER BY updated_at DESC
        """;
    cmd.AddValues(
        ("$account", access.CurrentSpace),
        ("$allowed", access.ReadableChildrenJson(Collection)),
        ("$excluded", access.ExcludedChildrenJson(Collection))
    );

    using var reader = cmd.ExecuteReader();
    var ids = new List<string>();
    while (reader.Read())
        ids.Add(reader.GetString(0));
    return ids;
}
```

如需全文检索（FTS5），在迁移 SQL 中拼接 `SqliteFtsIndex.CreateTableSql("notes_search")`，通过 `new SqliteFtsIndex(db, "notes_search")` 在写事务内调用 `Index` / `Remove`，查询时调用 `Search(ftsQuery, access.CurrentSpace, scope.IncludedIds, scope.ExcludedIds)`（`ftsQuery` 为 FTS5 语法，需对用户输入做转义）。

## 键值存储

偏好设置、缓存或同步游标等无需建表的 JSON 状态，可在插件自有数据库上直接使用 `SqliteKvStore`：

```csharp
var kv = new SqliteKvStore(db);
var userKv = kv.Scoped(registration.Access);

// 按当前空间隔离并校验权限
userKv.Put("preferences", "editor", new EditorPreference("Inter", 14));
var pref = userKv.Get<EditorPreference>("preferences", "editor")?.Value;

// 跨空间共享的插件级状态（不做权限校验，勿存隔离的用户数据）
kv.Put("sync", "cursor", new SyncCursor("token-1"));
```

- `collection` 逻辑名须匹配 `^[a-z][a-z0-9_]{0,63}$`，值按 Web 默认规则（camelCase）JSON 序列化，支持 `List` 前缀分页与 `Delete`。
- **临时过期与同事务写入**：`Put` 支持传入 `expiresAt`（过期后默认不可见，`Keep` 可转为永久保留，按需调用 `DeleteExpired(collection)` 物理回收）；需要与业务 SQL 原子提交时，使用 `kv.Put(conn, tx, collection, key, value, scope: ...)` 重载。

## 文件存储

缩略图、附件、导出文件或较大缓存应写入 `registration.PluginDataDirectory`，不要作为 BLOB 存入 SQLite，也不要写回插件程序集目录。归属特定空间的文件按 `access.CurrentSpace` 划分子目录并防止路径穿越：

```csharp
var spaceDir = Path.Combine(dataDirectory, access.CurrentSpace);
Directory.CreateDirectory(spaceDir);
var exportPath = Path.Combine(spaceDir, $"{noteId}.md");
```

## 数据生命周期

宿主在底层将插件开关、程序集配置、数据存储与目录元数据拆分为独立操作，彼此无隐式依赖：

- **启停无损**：停用或重新启用插件仅修改下次启动的启用状态，不触碰程序集、数据目录或其余元数据；重新启用后由插件自行补跑新增迁移。
- **程序集与清单**：`plugins/` 与 `manifest.toml` 视为静态部署配置，宿主不自动增删。
- **数据与元数据移除**：移除插件数据（SQLite 下删除 `{workspace}/plugin-data/<PluginId>`）与移除宿主记录的插件元数据彼此独立，均不要求插件处于启用、加载或程序集存在状态。
