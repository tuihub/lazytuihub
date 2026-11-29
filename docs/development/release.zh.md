# 发布 LazyTuiHub

[English](release.en.md) | 中文

开发时用 `mise run run:desktop` 或 `mise run run:cli` 启动。以下命令为当前机器构建两个可分发包。

```sh
mise -E production run release
```

指定 .NET 运行时标识可面向其他系统或架构构建，例如 `mise -E production run release win-x64`、`mise -E production run release linux-arm64` 或 `mise -E production run release osx-arm64`。从 `.local/release/<rid>/` 复制所需的完整包。每个包自带 JIT 运行时，用户无需安装 mise、.NET SDK 或共享运行时。

本机构建的宿主需要在启动时指定工作区。传入 `--database <文件>` 或设置 `database` 环境变量。远程客户端使用 `--endpoint`，无需本地数据库。只有 GitHub Actions 发布的 Release 包可以默认使用系统为当前用户提供的应用数据目录。这项行为在发布时确定。

在仓库根目录运行下面的命令，本机发布的 macOS 应用会打开开发任务使用的工作区。

```sh
open -n .local/release/osx-arm64/LazyTuiHub.app --args --desktop --database "$PWD/.local/workspace/workspace.db"
```

| 产品包 | 启动入口 |
| --- | --- |
| Windows、Linux 宿主 | 运行 `host/` 内的可执行文件。默认启动服务端，使用 `--cli` 执行本地命令。图形端待重构。保留同目录的 `plugins/`。 |
| macOS 宿主 | 本地包通过上面的命令启动，CI 发布包可在 Finder 中打开。运行 `LazyTuiHub.app/Contents/MacOS/LazyTuiHub --cli` 执行本地命令。桌面最低要求 macOS 15，运行 `mise -E development run setup:macos` 安装配套工作负载。在 macOS 上使用项目指定的 Xcode 构建，由 .NET macOS SDK 打包 CoreCLR、SwiftUI 框架和插件。Developer ID 签名和公证属于后续分发步骤。 |
| 远程 CLI | 运行 `cli/` 内的可执行文件，传入 `--endpoint https://SERVER`。保留同级 plugins/ 目录。CLI 加载Client 和 ClientCli 入口，远程宿主运行后端。 |

维护者更新 SDK 补丁并重新发布，用户随产品更新获得运行时安全修复。详见[交付决策](../../.agents/notes/2026-11-24-dotnet-delivery.zh.md)和 [Windows 7 前置依赖](../../.agents/notes/2026-11-23-mvp-win7-cli.zh.md)。
