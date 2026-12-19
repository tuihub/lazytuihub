---
title: CLI 能力与远程客户端
description: 用 AddCapabilities 与 [Capability] 一次声明本地 CLI 与 Web 调试台操作，并按需补充远程 CLI 客户端入口。
sidebar_position: 4
---

通过 `registration.AddCapabilities<T>(groupName)` 注册的操作类会自动同时暴露给 **本地 CLI** 与 **Web 开发者调试台**。宿主按约定将 PascalCase 方法名与参数名映射为 kebab-case 动作和参数（例如 `ConfigureToken` → `--action configure-token`）。

## 密钥输入与破坏性操作确认

两种内置交互保护适用于 CLI 与 Web 调试台两端：

- **`SecretInput`**：CLI 自动隐藏回显，Web 调试台渲染为密码框且不留存明文历史。
- **`DataLossNotice`**：执行破坏性操作前强制要求用户显式确认。

```csharp
registration.AddCapabilities<BookmarksOperations>("bookmarks");

internal sealed class BookmarksOperations(BookmarksStore store)
{
    [Capability("Configure the node-local API token")]
    public object ConfigureToken(SecretInput token)
    {
        store.SaveApiToken(token.Read());
        return new { configured = true };
    }

    [Capability(
        "Delete exported files for the current data space",
        DataLossNotice = "Deletes exported files on disk; SQLite records remain intact."
    )]
    public object PurgeExports() => new { deleted = store.PurgeExports() };
}
```

## 何时需要远程 CLI 入口（`IPluginFrontend`）

仅实现 `Server` 入口已足够支持本地 CLI 与 Web 调试台。只有当用户需要通过独立的无库远程客户端（`LazyTuiHub.Cli --endpoint https://...`）直接调用你的插件命令时，才需在 `.csproj` 追加 `<PluginEntryPoint Include="Client" ... />` 并实现 `IPluginFrontend`，将命令转发至远端 HTTP 端点：

```csharp
internal sealed class BookmarksClient : IPluginFrontend
{
    public void Configure(PluginServices registration) =>
        registration.AddCapabilities<RemoteBookmarksOperations>("bookmarks");
}
```
