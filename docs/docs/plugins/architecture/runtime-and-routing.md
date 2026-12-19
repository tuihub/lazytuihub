---
title: 运行模型与四象限路由
description: 理解同进程冷启动信任模型、四象限 Web／API 命名空间以及同一程序集在四种进程模式下的加载行为。
sidebar_position: 1
---

LazyTuiHub 将插件设计为 **同进程冷启动可信模块**：宿主与全部激活插件共享同一个 .NET 10 进程和 DI 容器，仅在启动时发现并装配，不支持运行期热重载或动态卸载。

这样取舍的原因很直接——插件之间可以通过强类型 C# 接口与工作流节点零序列化协作，同时避免为个人自托管应用引入跨进程 RPC 运维复杂度。代价是**没有进程内安全沙箱**：宿主提供的隔离机制面向防冲突与误操作保护，而非隔离恶意代码。

## 四象限 URL 边界

所有浏览器与 HTTP 流量在宿主层被划分为互不交叉的四个象限：

```mermaid
flowchart LR
    Client["Browser / CLI / Client"] --> Host["LazyTuiHub Host"]
    Host --> Q1["Host Frontend<br/>/, /assets/*, /open, /settings"]
    Host --> Q2["Host API<br/>/api/v1/*, /api/v1/events"]
    Host --> Q3["Plugin Frontend<br/>/plugins/{pluginId}/{pageId}/*<br/>/plugins/{pluginId}/assets/*"]
    Host --> Q4["Plugin API<br/>/api/plugins/{pluginId}/*"]
```

| 象限 | URL 命名空间 | 关键边界 |
| --- | --- | --- |
| **宿主前端** | `/`、`/assets/*`、`/open`、`/nodes`、`/workflows`、`/operations`、`/settings` | 宿主外壳 SPA；`/open?uri=...` 负责解析 `lazytuihub://` 深链并跳转至目标插件页。 |
| **宿主 API** | `/api/v1/*`、`/api/v1/events` | 会话、控制面与 SSE 实时事件流。开启 `Access:Enabled=true` 后强制 HTTPS + 鉴权 + `no-store`。 |
| **插件前端** | `/plugins/{pluginId}/{pageId}/*`、`/plugins/{pluginId}/assets/*` | `"assets"` 为保留页面 ID（启动校验拒绝）；静态资产仅在插件 `active` 时提供，停用或缺失返回 `404` 且不回退 SPA。 |
| **插件 API** | `/api/plugins/{pluginId}/*` | 第三方插件不限协议格式（REST、JSON、RPC 或流式均可）；自动继承 HTTPS、Bearer 鉴权（或只读 `?ticket=`）、`X-LazyTuiHub-Space` 与未激活 `404`。 |

## 四种进程加载模式

同一份插件 DLL 可被宿主按 `.csproj` 中声明的 `PluginEntryPoint`（`Server` 与可选的 `Client`）在不同进程形态下加载：

| 进程形态 | 加载的入口点 | 开发者需注意的差异 |
| --- | --- | --- |
| **主服务 / Web 宿主** | `Server`（`IApplicationPlugin`） | 全量装配服务、迁移、路由、工作流、任务与内嵌 Web 资源。 |
| **无头工作节点**（`--worker=true`） | `Server`（`IApplicationPlugin`） | 不映射 Web UI，仅承接可重复工作流节点；需兼容无桌面环境的 Windows 7 SP1 x64 底线。 |
| **本地 CLI**（`--cli`） | `Server` 与 `Client` | 进程内执行 `[Capability]` 命令，并支持维护模式执行停用插件的清理／卸载钩子。 |
| **远程 CLI**（`LazyTuiHub.Cli --endpoint`） | 仅 `Client`（`IPluginFrontend`） | 不加载服务端存储与工作流；仅在需要远端无库直连时才需实现 `Client` 入口。 |

> **提示**：无头工作节点与本地 CLI 中，Web 相关服务（如 `IWebEventBroadcaster`、`IMediaTicketService`）可能未注册，业务类应将其声明为可空注入。
