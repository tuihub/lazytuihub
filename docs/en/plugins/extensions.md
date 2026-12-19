---
title: Extending Domain Libraries & Auth SPIs
description: On-demand guide for extending official Games, Gallery, and Audio plugins or implementing custom IAuthProvider and IPermissionProvider SPIs.
---

If you do not need a standalone database or Web UI—and instead want to add a new platform source to an official library or plug custom SSO/authorization into the host—you can jump directly here after finishing [Step 1: Your First Plugin](./quickstart.md).

## Extending Games, Gallery, and Audio Libraries

Official core domain plugins own the core item model, observation merging, and UI, while opening platform probes, directory scanners, metadata catalogs, and account sync to extension plugins:

| Core Plugin ID | Metadata Workflow Helper | DI Extension Contracts |
| --- | --- | --- |
| `lazytuihub.plugin.tuihub.games` | `registration.AddGameProvider(key, resolve)` (`IGameCatalog`) | `GameAccountProvider`, `IInstallationScanner`, `IStoreInstallationProbe`, `IEngineInstallationProbe`, `IGameNewsProvider`; consume read-only `IGameReferenceLookup` |
| `lazytuihub.plugin.tuihub.gallery` | `registration.AddGalleryProvider(key, resolve)` (`IGalleryCatalog`, optional `SupportsHashLookup` for `md5:`) | `GalleryAccountProvider`, `IGalleryScanner`, `IGallerySourceProbe` |
| `lazytuihub.plugin.tuihub.audio` | `registration.AddAudioProvider(key, resolve)` (`IAudioCatalog`, optional `SupportsCodeLookup`) | `AudioAccountProvider`, `IAudioScanner`, `IAudioWorkProbe` |

When one extension targets multiple official domain plugins via `CompatibleWith`, guard each integration with `registration.HasPeer(...)` and a `[MethodImpl(MethodImplOptions.NoInlining)]` helper so disabling one core plugin never causes early type-loading failures. For example, calling `AddGalleryProvider` automatically wires `search`, `lookup`, and `import` nodes, workflows, and CLI capabilities:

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

## Custom Authentication Providers (`IAuthProvider`)

The host identity kernel decouples authentication (`IAuthProvider`) and authorization compilation (`IPermissionProvider`) into cold-start pluggable SPIs that require zero changes in business plugins.

Auth providers run in ascending `Order` as a chain of responsibility. Each returns `AuthAttemptResult.Abstain`, `AuthAttemptResult.Deny(...)`, or `AuthAttemptResult.Authenticated(subject)` and exposes `GetClientDescriptor()` so the Web login gate presents `none`, `form`, or `redirect`:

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

// Mount in Configure
registration.AuthProviders.Add(sp => sp.GetRequiredService<CustomTokenAuthProvider>());
```

Operators can set `Access:RequiredAuthProviders` to require specific providers at startup; missing or inactive required providers fail closed immediately.

## Custom Permission Providers (`IPermissionProvider`)

The host activates a single `IPermissionProvider` per run (selected via `Access:PermissionProvider=<providerId>`, failing closed if missing or inactive). A permission provider determines which spaces a subject can see (`ListAccessibleSpaces`) and which `UriGrant` entries (`Allow`/`Deny`, evaluated explicit-deny-wins) compile for a target space (`ResolveGrants`):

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

// Mount in Configure
registration.PermissionProviders.Add(sp => sp.GetRequiredService<ReadOnlySpacePermissionProvider>());
```
