---
title: 扩展官方领域库与认证授权
description: 按需查阅如何扩展官方 Games、Gallery、Audio 领域插件，以及如何实现自定义 IAuthProvider 与 IPermissionProvider。
---

如果你不需要自建独立的数据库或 Web 页面，而是希望为官方领域库补充新的平台来源，或者为宿主接入外部单点登录与自定义权限策略，在完成 [第一步：跑通第一个插件](./quickstart.md) 后可以直接查阅本页。

## 扩展游戏库、图库与音频库

官方主插件只负责领域核心模型、合并观测与主界面，具体平台的本地探针、目录扫描器、元资料库与账号同步均通过公开接口开放给扩展插件：

| 主插件 ID | 元资料库工作流注册辅助方法 | 可通过 DI 注册的扩展契约 |
| --- | --- | --- |
| `lazytuihub.plugin.tuihub.games` | `registration.AddGameProvider(key, resolve)`（`IGameCatalog`） | `GameAccountProvider`、`IInstallationScanner`、`IStoreInstallationProbe`、`IEngineInstallationProbe`、`IGameNewsProvider`；可消费只读 `IGameReferenceLookup` 关联游戏 |
| `lazytuihub.plugin.tuihub.gallery` | `registration.AddGalleryProvider(key, resolve)`（`IGalleryCatalog`，可选 `SupportsHashLookup` 支持 `md5:` 自动匹配） | `GalleryAccountProvider`、`IGalleryScanner`、`IGallerySourceProbe` |
| `lazytuihub.plugin.tuihub.audio` | `registration.AddAudioProvider(key, resolve)`（`IAudioCatalog`，可选 `SupportsCodeLookup` 支持编号自动匹配） | `AudioAccountProvider`、`IAudioScanner`、`IAudioWorkProbe` |

当一个扩展插件同时以 `CompatibleWith` 支持多个领域主插件时，请使用 `registration.HasPeer(...)` 配合 `[MethodImpl(MethodImplOptions.NoInlining)]` 隔离对端注册逻辑，避免某个主插件被停用时提前触发类型加载。以下以向图库注册一个自定义资料库为例（`AddGalleryProvider` 会自动补齐 `search` / `lookup` / `import` 节点、工作流与 CLI 能力）：

```csharp
using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

public void Configure(PluginRegistration registration)
{
    if (registration.HasPeer("lazytuihub.plugin.tuihub.gallery"))
        ConfigureGalleryExtension(registration);
}

[MethodImpl(MethodImplOptions.NoInlining)]
private static void ConfigureGalleryExtension(PluginRegistration registration)
{
    registration.Services.AddSingleton<MyBooruCatalog>();
    registration.Services.AddSingleton<IGalleryCatalog>(sp => sp.GetRequiredService<MyBooruCatalog>());
    registration.AddGalleryProvider("my-booru", sp => sp.GetRequiredService<MyBooruCatalog>());
}
```

## 自定义认证提供方（`IAuthProvider`）

宿主身份内核将认证（AuthN）与授权编译（AuthZ）解耦为两个可插拔 SPI。冷启动插件注册后无需改动任何业务插件即可生效。

认证提供方按 `Order` 顺序组成责任链，对每个请求返回 `AuthAttemptResult.Abstain`（交由链上下一位）、`AuthAttemptResult.Deny(...)` 或 `AuthAttemptResult.Authenticated(subject)`，并通过 `GetClientDescriptor()` 告诉 Web 登录门禁引导方式（`none` / `form` / `redirect`）：

```csharp
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

internal sealed class CustomTokenAuthProvider : IAuthProvider
{
    public string Id => "acme-sso";
    public int Order => 50;

    public ClientAuthDescriptor GetClientDescriptor() =>
        new(ClientAuthDescriptor.RedirectMode, Id, "Acme SSO", EntryUrl: "https://sso.example.test/login");

    public AuthAttemptResult Authenticate(AccessRequestEnvironment environment)
    {
        if (string.IsNullOrEmpty(environment.BearerToken))
            return AuthAttemptResult.Abstain;

        var principal = VerifyExternalJwt(environment.BearerToken);
        if (principal is null)
            return AuthAttemptResult.Deny("INVALID_TOKEN", "SSO token is invalid or expired.");

        return AuthAttemptResult.Authenticated(
            new AuthenticatedSubject(
                PrincipalId: principal.SubjectId,
                DisplayName: principal.Name,
                Kind: PrincipalKind.User,
                AuthProviderId: Id,
                MaxMode: AccessMode.All,
                DefaultSpace: principal.DefaultSpace,
                Groups: principal.Groups
            )
        );
    }
}

// 在 Configure 中挂载认证提供方
registration.AuthProviders.Add(sp => sp.GetRequiredService<CustomTokenAuthProvider>());
```

部署时可将 `Access:RequiredAuthProviders` 配置为必需提供方 ID 列表；若必需提供方缺失或未激活，宿主在启动阶段会直接 Fail-Closed 报错中止。

## 自定义权限提供方（`IPermissionProvider`）

宿主每次运行激活单一 `IPermissionProvider`（由配置 `Access:PermissionProvider=<providerId>` 选定，缺失或未激活时同样启动期 Fail-Closed）。权限提供方负责回答当前主体可访问哪些数据空间（`ListAccessibleSpaces`），以及对目标空间编译出哪些 `UriGrant`（`Allow` / `Deny`，按显式拒绝优先求值）：

```csharp
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;

internal sealed class ReadOnlySpacePermissionProvider : IPermissionProvider
{
    public string Id => "acme-readonly-policy";
    public bool SupportsDirectGrants => false;

    public IReadOnlyList<AccessibleSpace> ListAccessibleSpaces(
        AuthenticatedSubject subject,
        AccessRequestEnvironment environment
    )
    {
        var space = subject.DefaultSpace ?? ResourceAccess.LocalSpace;
        return [new AccessibleSpace(space, subject.DisplayName, IsDefault: true, CanManage: false)];
    }

    public IReadOnlyList<UriGrant> ResolveGrants(
        AuthenticatedSubject subject,
        string targetSpace,
        AccessRequestEnvironment environment
    ) =>
        string.Equals(targetSpace, subject.DefaultSpace, StringComparison.Ordinal)
            ? [new UriGrant(ResourceUri.SpaceRoot(targetSpace), AccessMode.Read)]
            : [];
}

// 在 Configure 中挂载权限提供方
registration.PermissionProviders.Add(sp => sp.GetRequiredService<ReadOnlySpacePermissionProvider>());
```
