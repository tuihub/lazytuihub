# 发布 LazyTuiHub

[English](release.en.md) | 中文

开发时用 `mise run run`（启动含内嵌 Web UI 的宿主）或 `mise run run:cli` 运行。以下命令先构建 Web 前端产物并嵌入宿主与插件 DLL（`-p:RequireWebAssets=true`），再为当前机器发布两个可分发包。

```sh
mise -E production run release
```

指定 .NET 运行时标识可面向其他系统或架构构建，例如 `mise -E production run release win-x64`、`mise -E production run release linux-arm64` 或 `mise -E production run release osx-arm64`。从 `.local/release/<rid>/` 复制所需的完整包。每个包自带 JIT 运行时与内嵌 Web UI 资产，用户无需安装 mise、Node.js、.NET SDK 或共享运行时。

本地构建与本地 Release 包必须通过 `--database <文件>` 参数或 `database` 环境变量显式指定本地工作区。远程 CLI 使用 `--endpoint`，无需本地数据库。只有 GitHub Actions 发布的 Release 包可以默认使用系统为当前用户提供的应用数据目录；这项行为在发布时确定。

在仓库根目录运行下面的命令，可用本机发布的宿主打开开发工作区并托管内嵌 Web UI：

```sh
.local/release/osx-arm64/host/LazyTuiHub --database "$PWD/.local/workspace/workspace.db" --urls http://127.0.0.1:5170
```

| 产品包 | 启动入口 |
| --- | --- |
| 宿主（Windows、Linux 与 macOS 统一输出 `host/`） | 运行 `host/` 内的可执行文件，默认启动 HTTP API 与内嵌 Web UI（在现代浏览器打开监听地址）；传入 `--cli` 执行本地交互命令，传入 `--worker=true` 以无头工作节点运行且不映射 Web UI。保留同目录的 `plugins/`，带界面的插件已将各自 Web 资产嵌入对应 `.dll`。无需 macOS `.app` 包装、产品 Swift 构建或 .NET macOS 工作负载；平台签名与公证属于后续分发步骤。 |
| 远程 CLI（`cli/`） | 运行 `cli/` 内的可执行文件并传入 `--endpoint https://SERVER`。保留同级 `plugins/` 目录。CLI 加载 `Client` 与 `ClientCli` 入口，远程宿主运行后端。 |

入口可用不代表每个 RID 都已通过端到端运行与浏览器验证。当前边界见 [Web 工作区指南](desktop-mvp.zh.md)与 [UI 验证指南](desktop-ui-review.zh.md)。

维护者更新 SDK 补丁并重新发布，用户随产品更新获得运行时安全修复。详见[交付决策](../../.agents/notes/2026-11-24-dotnet-delivery.zh.md)、[Web UI 工具链 Note](../../.agents/notes/2026-12-11-web-ui-tooling.zh.md)与 [Windows 7 前置依赖](../../.agents/notes/2026-11-23-mvp-win7-cli.zh.md)。
