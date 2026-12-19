---
title: 扩展认证与权限 SPI
description: 为宿主接入自定义 IAuthProvider 认证链与 IPermissionProvider 空间授权编译器，并配置启动期 Fail-Closed。
sidebar_position: 2
---

宿主将身份内核拆解为认证（`IAuthProvider`）与授权编译（`IPermissionProvider`）两个冷启动 SPI，插件注册后即可透明生效于全部宿主与业务插件接口：

```mermaid
flowchart LR
    Req["HTTPS Request"] --> AuthN["IAuthProvider Chain<br/>(ordered by Order)"]
    AuthN --> Subject["AuthenticatedSubject"]
    Subject --> AuthZ["Active IPermissionProvider<br/>(Access:PermissionProvider)"]
    AuthZ --> Grants["AccessibleSpaces & UriGrants<br/>(Explicit Deny Wins)"]
    Grants --> Plugins["Host & Plugin APIs / PluginDb"]
```

两项关键安全保证：宿主仅绑定来自 `active` 插件的 SPI；在生产部署中配置 `Access:RequiredAuthProviders` 或 `Access:PermissionProvider` 后，任一指定提供方缺失或未激活都会触发启动期 **Fail-Closed** 中止，绝不静默回退。

## 自定义认证提供方（`IAuthProvider`）

多个 `IAuthProvider` 按 `Order` 升序组成责任链，`GetClientDescriptor()` 用于告知 Web 登录页展示何种入口（`NoneMode` / `FormMode` / `RedirectMode`）：

```csharp
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

internal sealed class AcmeSsoAuthProvider : IAuthProvider
{
    public string Id => "acme-sso";
    public int Order => 50;

    public ClientAuthDescriptor GetClientDescriptor() =>
        new(ClientAuthDescriptor.RedirectMode, Id, "Acme SSO", LoginUri: "https://sso.example.test/login");

    public AuthAttemptResult Authenticate(AccessRequestEnvironment environment)
    {
        if (string.IsNullOrEmpty(environment.BearerToken))
            return AuthAttemptResult.Abstain;

        var claims = VerifyExternalJwt(environment.BearerToken);
        if (claims is null)
            return AuthAttemptResult.Deny("INVALID_TOKEN", "SSO token is invalid or expired.");

        return AuthAttemptResult.Authenticated(
            new AuthenticatedSubject(
                PrincipalId: claims.SubjectId,
                Username: claims.Username,
                DisplayName: claims.DisplayName,
                Kind: PrincipalKind.User,
                MaxMode: AccessMode.All,
                DefaultSpace: claims.DefaultSpace,
                Groups: claims.Groups
            )
        );
    }
}

// 在 Configure 中注册
registration.Services.AddSingleton<AcmeSsoAuthProvider>();
registration.AuthProviders.Add(sp => sp.GetRequiredService<AcmeSsoAuthProvider>());
```

## 自定义权限提供方（`IPermissionProvider`）

宿主每次运行仅激活单一 `IPermissionProvider`（由 `Access:PermissionProvider=<providerId>` 选定）。编译出的 `UriGrant` 遵循**显式拒绝优先**，有效权限不超过 `subject.MaxMode`：

```csharp
using LazyTuiHub.Framework;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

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
    )
    {
        if (!string.Equals(targetSpace, subject.DefaultSpace, StringComparison.Ordinal))
            return [];

        return
        [
            new UriGrant(ResourceUri.SpaceRoot(targetSpace), allow: AccessMode.Read),
            new UriGrant(
                ResourceUri.InSpace("lazytuihub.plugin.acme.secrets", targetSpace, "vault"),
                allow: AccessMode.None,
                deny: AccessMode.All
            ),
        ];
    }
}

// 在 Configure 中注册
registration.Services.AddSingleton<ReadOnlySpacePermissionProvider>();
registration.PermissionProviders.Add(sp => sp.GetRequiredService<ReadOnlySpacePermissionProvider>());
```

`UriGrant` 构造时会做规范 RFC 3986 校验，请始终通过 `ResourceUri.SpaceRoot` / `PluginInSpace` / `InSpace` 构造授权目标。
