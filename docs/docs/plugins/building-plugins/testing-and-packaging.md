---
title: 测试、打包与诊断
description: 编写宿主端到端集成测试、打包第三方私有托管依赖，以及定位插件启动隔离原因。
sidebar_position: 4
---

## 集成测试策略

纯业务解析与故障分类适合写常规 xUnit 单元测试；而冷启动装配、SQLite 迁移、空间隔离与路由边界建议直接起真实宿主做端到端测试：

1. 在临时目录准备独立的 `--database` 与 `plugins/`（复制编译后的插件 DLL 并追加到 `plugins.json`）。
2. 以随机端口 `--urls=http://127.0.0.1:0` 启动宿主进程，用本地轻量 HTTP Stub 替代外部第三方 API，保证测试离线可重复。
3. 重点覆盖多空间请求头（`X-LazyTuiHub-Space`）、停用后静态资产与路由 `404`、以及重启用后的数据无损恢复。

仓库中的 `tests/LazyTuiHub.Tests/Plugins/DailyJournalExampleTests.cs` 完整示范了这一模式。

## 打包第三方私有托管依赖

宿主已提供 .NET 运行时、ASP.NET Core、`LazyTuiHub.*` 公开契约以及已激活的对等插件。如果你的插件依赖宿主未内置的第三方 NuGet 托管库：

1. 保持 `.csproj` 中的 `<EnableDynamicLoading>true</EnableDynamicLoading>`。
2. 将你的主 DLL、`.deps.json` 以及第三方私有 DLL 一并放入 `plugins/<pluginId>/`（**排除** `LazyTuiHub.*` 与对等插件程序集）。
3. 宿主通过 `AssemblyDependencyResolver` 读取 `.deps.json` 解析这些私有依赖。

## 排查启动与激活问题

插件未出现或端点返回 `404` 时，先通过本地 CLI（或 Web「设置 -> 插件」）读取宿主记录的激活状态与具体原因：

```sh
LazyTuiHub --database ./workspace.db --plugin-directory ./plugins --cli --command plugins --action list
```

- **列表中完全没有该插件**：核对 `plugins/plugins.json` 中的 `id`、`assembly` 以及子目录名是否与 `PluginId` 严格一致（区分大小写）。
- **`blocked`**：依赖的对等插件未启用，或已装版本不满足 `PluginVersionRange`。
- **`failed`**：查看返回异常即可直接定位——常见原因包括触碰启动防冲突校验、修改了已应用过的 `MigrationStep` SQL 导致校验和冲突（演进表结构应追加新步骤，而非修改旧迁移），或忘记在编译 DLL 前先构建 `web/dist/index.js`。
