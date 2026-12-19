---
title: 扩展官方领域库
description: 为 Games、Gallery 与 Audio 插件注册新平台元资料库、账号同步、目录扫描器与本地探针。
sidebar_position: 1
---

向 `Games`、`Gallery` 或 `Audio` 补充新平台数据源时，**无需自建表结构、HTTP 接口或前端页面**——三个主域插件已经承接了模型合并、界面与搜索，扩展插件只需注册对应的 Provider 契约。

## 领域扩展入口

| 目标主插件 | 资料库助手（自动生成 `search` / `lookup` / `import` 工作流与 CLI） | 其他 DI 扩展契约 | 官方参考 |
| --- | --- | --- | --- |
| `lazytuihub.plugin.tuihub.games` | `registration.AddGameProvider(key, resolve)`（`IGameCatalog`） | `GameAccountProvider`、`IInstallationScanner`、`IStoreInstallationProbe`、`IEngineInstallationProbe`、`IGameNewsProvider`；只读 `IGameReferenceLookup` | `Steam`、`Gog`、`Bangumi`、`Vndb` |
| `lazytuihub.plugin.tuihub.gallery` | `registration.AddGalleryProvider(key, resolve)`（`IGalleryCatalog`，可选 `SupportsHashLookup`） | `GalleryAccountProvider`、`IGalleryScanner`、`IGallerySourceProbe` | `Danbooru`、`Steam`、`Gog` |
| `lazytuihub.plugin.tuihub.audio` | `registration.AddAudioProvider(key, resolve)`（`IAudioCatalog`，可选 `SupportsCodeLookup`） | `AudioAccountProvider`、`IAudioScanner`、`IAudioWorkProbe` | `MusicBrainz`、`Steam`、`Gog`、`Bangumi` |

## 单域与多域装配

只扩展单一领域时，可在 `.csproj` 中使用 `Requires` 绑定主插件；同时跨越多个领域（例如像 `Steam` 一样同时扩展 Games 与 Gallery）时，必须对每个目标域声明 `CompatibleWith`，并采用 [对等插件协作](../building-plugins/peer-plugins.md) 中的 `HasPeer` + `[MethodImpl(MethodImplOptions.NoInlining)]` 隔离各域绑定：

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

图库或音频扩展若需按外部平台 ID 关联 `Games` 中已有的游戏，先通过 `IPluginAvailability.IsActive(PluginProject.Games)` 守卫，再在 `NoInlining` 辅助方法中解析只读的 `IGameReferenceLookup`。

## 外部资料库约定

- 助手生成的 `search` / `lookup` 节点均为可重复节点，会调度到无头工作节点执行——故障分类（`InstanceUnavailableException` vs `PacketRejectedException`）与出站 HTTP 要求分别遵循 [工作流与后台任务](../core-services/workflows-and-tasks.md) 与 [HTTP、媒体与事件](../core-services/http-and-events.md)。
- 仅通过官方公开频道获取远端数据（数据转储、Feed、登录 API 或遵守 `robots.txt` 与限流的站点前端接口）。
