# 发布 LazyTuiHub

[English](release.en.md) | 中文

开发时用 `mise run run:desktop` 或 `mise run run:cli` 启动。以下命令为当前机器构建两个可分发包。

```sh
mise -E production run release
```

指定 .NET 运行时标识可面向其他系统或架构构建，例如 `mise -E production run release win-x64`、`mise -E production run release linux-arm64` 或 `mise -E production run release osx-arm64`。从 `.local/release/<rid>/` 复制所需的完整包。每个包自带 JIT 运行时，用户无需安装 mise、.NET SDK 或共享运行时。

本机构建的桌面未选择工作区时打开连接页。可在页面中选择文件，或传入 `--database <文件>`、设置 `database` 环境变量来打开本地工作区。本地 CLI／服务端仍需显式路径。远程客户端使用 `--endpoint`，无需本地数据库。只有 GitHub Actions 发布的 Release 包可以默认使用系统为当前用户提供的应用数据目录。这项行为在发布时确定。

在仓库根目录运行下面的命令，本机发布的 macOS 应用会打开开发任务使用的工作区。

```sh
open -n .local/release/osx-arm64/LazyTuiHub.app --args --desktop --database "$PWD/.local/workspace/workspace.db"
```

| 产品包 | 启动入口 |
| --- | --- |
| Windows、Linux 宿主 | 运行 `host/` 内的可执行文件。默认启动服务端，使用 `--cli` 执行本地命令。使用 `--desktop` 启动 Avalonia 图形端。保留同目录的 `plugins/`。 |
| macOS 宿主 | 打开应用后选择连接，或通过上面的命令显式选择本地工作区。运行 `LazyTuiHub.app/Contents/MacOS/LazyTuiHub --cli --database <文件>` 执行本地命令。发布任务把自带运行时的 Avalonia 宿主和插件放入 `.app` 目录，并生成 `Info.plist`，不需要产品 Swift 构建或 .NET macOS 工作负载。Developer ID 签名和公证属于后续分发步骤。 |
| 远程 CLI | 运行 `cli/` 内的可执行文件，传入 `--endpoint https://SERVER`。保留同级 plugins/ 目录。CLI 加载Client 和 ClientCli 入口，远程宿主运行后端。 |

入口可用不代表每个 RID 都已通过桌面交互及打包验证。当前边界见[桌面指南](desktop-mvp.zh.md)。

维护者更新 SDK 补丁并重新发布，用户随产品更新获得运行时安全修复。详见[交付决策](../../.agents/notes/2026-11-24-dotnet-delivery.zh.md)和 [Windows 7 前置依赖](../../.agents/notes/2026-11-23-mvp-win7-cli.zh.md)。
