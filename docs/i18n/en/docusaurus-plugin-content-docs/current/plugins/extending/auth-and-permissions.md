---
title: Extending Auth & Permissions
description: Plug custom IAuthProvider chains and IPermissionProvider grant compilers into the host with fail-closed startup guarantees.
sidebar_position: 2
---

The host decouples identity into two cold-start SPIs—authentication (`IAuthProvider`) and authorization compilation (`IPermissionProvider`)—applied transparently across every host and plugin route:

```mermaid
flowchart LR
    Req["HTTPS Request"] --> AuthN["IAuthProvider Chain<br/>(ordered by Order)"]
    AuthN --> Subject["AuthenticatedSubject"]
    Subject --> AuthZ["Active IPermissionProvider<br/>(Access:PermissionProvider)"]
    AuthZ --> Grants["AccessibleSpaces & UriGrants<br/>(Explicit Deny Wins)"]
    Grants --> Plugins["Host & Plugin APIs / PluginDb"]
```

Two safety guarantees govern both SPIs: only providers from `active` plugins are bound, and setting `Access:RequiredAuthProviders` or `Access:PermissionProvider` enforces **fail-closed** startup if any named provider is missing or inactive.

## Custom Auth Provider (`IAuthProvider`)

Registered `IAuthProvider` instances run in ascending `Order`; `GetClientDescriptor()` tells the Web login gate which sign-in flow to show (`NoneMode`, `FormMode`, or `RedirectMode`):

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

// Register inside Configure
registration.Services.AddSingleton<AcmeSsoAuthProvider>();
registration.AuthProviders.Add(sp => sp.GetRequiredService<AcmeSsoAuthProvider>());
```

## Custom Permission Provider (`IPermissionProvider`)

One `IPermissionProvider` is active per boot (selected via `Access:PermissionProvider=<providerId>`). Compiled `UriGrant` entries evaluate with **explicit-deny precedence** and cap effective access at `subject.MaxMode`:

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

// Register inside Configure
registration.Services.AddSingleton<ReadOnlySpacePermissionProvider>();
registration.PermissionProviders.Add(sp => sp.GetRequiredService<ReadOnlySpacePermissionProvider>());
```

`UriGrant` validates canonical RFC 3986 URIs on construction—always build targets with `ResourceUri.SpaceRoot`, `PluginInSpace`, or `InSpace`.
