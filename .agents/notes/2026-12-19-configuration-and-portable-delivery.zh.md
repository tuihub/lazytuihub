---
status: implemented
category: repository
---
# 三层配置合并、.NET 工具链与便携分发

[English](2026-12-19-configuration-and-portable-delivery.en.md) | 中文

本 Note 完整接续[.NET 工具链与发布交付](2026-12-12-dotnet-toolchain-delivery.zh.md)（并承接 [2026-12-12-dotnet-delivery](2026-12-12-dotnet-delivery.zh.md)、[2026-11-24-dotnet-delivery](2026-11-24-dotnet-delivery.zh.md) 以及对[仓库初始化](2026-11-15-repository-initialization.zh.md)和 [Proto API 契约](2026-11-15-protobuf-api-contract.zh.md)中 SDK 与目标框架选择的替代）。

## 运行时与 SDK 版本固定

开发与 CI 使用 `mise` 管理的 .NET 10 LTS SDK。[global.json](../../global.json) 是最后一组 `10.0.4xx` 功能分支补丁版本的唯一配置来源（初始固定为 SDK `10.0.404` / 运行时 `10.0.15`，微软支持 .NET 10 至 2028 年 11 月 14 日）。[Directory.Build.props](../../Directory.Build.props) 为 `src/`、`plugins/` 与 `tests/` 统一设置 `net10.0`，编译器默认采用 C# 14。API 生成器和 Docker 工作节点测试共用同一运行时家族。已退役的 Avalonia（`net10.0`）与 Uno（`net10.0-desktop`）对照原型保留在 [Git 修订 `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35)。[微软支持政策](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [SDK 功能版本支持周期](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs#lifecycle)

## 三层配置合并

[LazyTuiHub.Configuration](../../src/LazyTuiHub.Configuration/) 统一承担宿主（`LazyTuiHub`）与独立远程 CLI（`LazyTuiHub.Cli`）的启动配置合并，彻底移除旧有 `CI_DISTRIBUTION` 预置编译模式、`--database` 参数及一切环境变量读取（不再调用 `AddEnvironmentVariables()`，宿主通过 `WebApplication.CreateEmptyBuilder` / `Host.CreateEmptyApplicationBuilder` 阻断 `ASPNETCORE_*`、`DOTNET_*` 与隐式 `appsettings.*.json` 注入）。

配置严格按三层合并（后层覆盖前层），**命令行参数名与 `config.toml` 键名保持完全一致（`--<key>`）**，不维护两套命名：

1. **编译期注入（最低优先级）**：由 [BuildDefaults.targets](../../src/LazyTuiHub.Configuration/BuildDefaults.targets) 将 MSBuild `<BuildDefaultSetting>` 键值项生成为 `[AssemblyMetadata("LazyTuiHub.Default.<key>", ...)]` 纯数据，业务代码中零 `#if` 分支。
2. **配置文件（`config.toml`，启动强制要求存在且合法）**：通过 `Tomlyn.Extensions.Configuration`（`2.0.1`，底层基于 `Tomlyn`）读取；文件路径按命令行 `--config` 覆盖编译期 `config` 默认值解析（支持 `{AppDir}` 与 `{ConfigDir}` 路径占位符）。未解析到路径、文件缺失或 TOML 语法非法时立即抛出 `OptionsValidationException` 退出。
3. **命令行参数（最高优先级）**：由 `Microsoft.Extensions.Configuration.CommandLine` 解析，可覆盖配置文件与编译期注入中的任意配置项（如 `config`、`workspace`、`plugin-directory`、`urls`、`worker`、`Access:*`、`Cluster:*`、`Kestrel:*`、`Logging:*` 及插件配置）。

工作区路径统一收口为目录配置项 `workspace`（其下统一承载 `workspace.db`、`keys/`、`plugins/`、`plugin-data/` 与 `catalogs/`）。本地开发构建不注入任何默认路径，防止开发机路径进入二进制；`mise run run` 与 `mise run run:cli` 自动确保并显式传入 `--config .local/workspace/config.toml`。

## 自包含便携分发与 Windows 7 边界

MVP **仅支持便携分发（Portable）**，移除系统安装包分发与用户应用数据目录注入。开发期使用 `mise` 共享运行时（`mise run run` 或 `mise run run:cli`）。正式发布针对目标系统与架构构建自包含 JIT 便携包（`-p:Distribution=portable -p:RequireWebAssets=true`），并将 Web UI 资产嵌入宿主与插件 `.dll`：

```sh
mise -E production run release [rid]
```

省略 `rid` 时为本机构建；可传入 `win-x64`、`linux-arm64`、`osx-arm64` 等 .NET RID。产物统一输出在 `.local/release/<rid>/`，在 Windows、Linux 与 macOS 上目录布局一致（用户机器无需安装 mise、Node.js、.NET SDK 或共享运行时；不使用 macOS `.app` 包装、产品 Swift 构建或 .NET macOS 工作负载；平台签名与公证属于后续分发步骤）：

| 产品包 | 目录 | 编译期注入与运行角色 |
| --- | --- | --- |
| 宿主 | `.local/release/<rid>/host/` | 编译期注入 `config = "{AppDir}/config.toml"` 与 `workspace = "{AppDir}/workspace"`，并随包附带默认 `config.toml`。默认启动 HTTP API 与内嵌 Web UI；`--cli` 运行本地交互命令；`--worker=true` 以无头工作节点运行且不映射 Web UI。保留同级 `plugins/` 目录，带界面的插件已将各自 Web 产物嵌入 `.dll`。 |
| 远程 CLI | `.local/release/<rid>/cli/` | 编译期注入 `config = "{AppDir}/config.toml"` 并随包附带默认 `config.toml`。通过 `--endpoint https://SERVER` 经 HTTPS 连接远程宿主，无需本地工作区。加载同级 `plugins/` 中的 `Client` 入口。 |

```sh
.local/release/osx-arm64/host/LazyTuiHub --urls http://127.0.0.1:5170
```

维护者更新 `global.json` 中的 SDK 补丁并重新发布产品包，即可向用户交付运行时安全修复。产出某 RID 的包不代表该平台已完成端到端运行时与浏览器验收；详见 [MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)与 [Web 工具链与静态检查](2026-12-12-web-toolchain-and-lint.zh.md)。

Windows 7 SP1 x64 使用常规 `win-x64` 包作为无头工作节点与 CLI 下限，其已验证范围与系统补丁前提见 [CLI 与 Windows 7 兼容性](2026-11-23-mvp-win7-cli.zh.md)，位于微软操作系统支持矩阵之外。
