---
title: Extending Domain Libraries
description: Register metadata catalogs, account sync providers, local scanners, and probes for the official Games, Gallery, and Audio plugins.
sidebar_position: 1
---

When adding a new platform source to `Games`, `Gallery`, or `Audio`, **you do not need your own tables, endpoints, or Web UI**—the host domain plugins already handle entity merging, UI, and search. Register only the provider contracts you need.

## Domain Extension Surface

| Target Host Plugin | Catalog Helper (generates `search` / `lookup` / `import` workflows & CLI) | Additional DI Contracts | Official References |
| --- | --- | --- | --- |
| `lazytuihub.plugin.tuihub.games` | `registration.AddGameProvider(key, resolve)` (`IGameCatalog`) | `GameAccountProvider`, `IInstallationScanner`, `IStoreInstallationProbe`, `IEngineInstallationProbe`, `IGameNewsProvider`; read-only `IGameReferenceLookup` | `Steam`, `Gog`, `Bangumi`, `Vndb` |
| `lazytuihub.plugin.tuihub.gallery` | `registration.AddGalleryProvider(key, resolve)` (`IGalleryCatalog`, optional `SupportsHashLookup`) | `GalleryAccountProvider`, `IGalleryScanner`, `IGallerySourceProbe` | `Danbooru`, `Steam`, `Gog` |
| `lazytuihub.plugin.tuihub.audio` | `registration.AddAudioProvider(key, resolve)` (`IAudioCatalog`, optional `SupportsCodeLookup`) | `AudioAccountProvider`, `IAudioScanner`, `IAudioWorkProbe` | `MusicBrainz`, `Steam`, `Gog`, `Bangumi` |

## Single-Domain vs. Multi-Domain Wiring

Single-domain extensions can declare `Requires` on their host domain. Multi-domain extensions (such as `Steam` spanning Games and Gallery) must declare `CompatibleWith` on each target domain and isolate bindings using the `HasPeer` + `[MethodImpl(MethodImplOptions.NoInlining)]` pattern from [Peer Plugin Collaboration](../building-plugins/peer-plugins.md):

```csharp
using System.Runtime.CompilerServices;
using LazyTuiHub.Plugin.TuiHub.Gallery;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

internal sealed class MyPlatformPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton<MyPlatformClient>();
        if (registration.HasPeer(PluginProject.Gallery))
            ConfigureGallery(registration);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ConfigureGallery(PluginRegistration registration)
    {
        registration.Services.AddSingleton<MyBooruCatalog>();
        registration.Services.AddSingleton<IGalleryCatalog>(sp => sp.GetRequiredService<MyBooruCatalog>());
        registration.AddGalleryProvider("my-booru", sp => sp.GetRequiredService<MyBooruCatalog>());
    }
}
```

When a Gallery or Audio extension needs to cross-reference a game in `Games` by external ID, guard with `IPluginAvailability.IsActive(PluginProject.Games)` and resolve read-only `IGameReferenceLookup` inside a `NoInlining` helper.

## External Catalog Rules

- Generated `search` and `lookup` nodes are repeatable and run on headless workers—follow failover exception rules in [Workflows & Background Tasks](../core-services/workflows-and-tasks.md) and keyed outbound HTTP rules in [HTTP, Media & Events](../core-services/http-and-events.md).
- Fetch remote data strictly through official channels (data dumps, feeds, login APIs, or site frontend APIs honoring `robots.txt` and rate limits).
