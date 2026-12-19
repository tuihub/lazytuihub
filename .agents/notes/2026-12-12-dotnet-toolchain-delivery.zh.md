---
status: archived
category: repository
superseded_by:
  - 2026-12-19-configuration-and-portable-delivery.zh.md
---
# .NET 工具链与发布交付

[English](2026-12-12-dotnet-toolchain-delivery.en.md) | 中文

本 Note 完整接续[.NET 工具链与产品交付](2026-12-12-dotnet-delivery.zh.md)（并承接 [2026-11-24-dotnet-delivery](2026-11-24-dotnet-delivery.zh.md) 以及对[仓库初始化](2026-11-15-repository-initialization.zh.md)和 [Proto API 契约](2026-11-15-protobuf-api-contract.zh.md)中 SDK 与目标框架选择的替代）。

## 运行时与 SDK 版本固定

开发与 CI 使用 `mise` 管理的 .NET 10 LTS SDK。[global.json](../../global.json) 是最后一组 `10.0.4xx` 功能分支补丁版本的唯一配置来源（初始固定为 SDK `10.0.404` / 运行时 `10.0.15`，微软支持 .NET 10 至 2028 年 11 月 14 日）。[Directory.Build.props](../../Directory.Build.props) 为 `src/`、`plugins/` 与 `tests/` 统一设置 `net10.0`，编译器默认采用 C# 14。API 生成器和 Docker 工作节点测试共用同一运行时家族。已退役的 Avalonia（`net10.0`）与 Uno（`net10.0-desktop`）对照原型保留在 [Git 修订 `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35)。[微软支持政策](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [SDK 功能版本支持周期](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs#lifecycle)

## 自包含发布交付

开发期使用 `mise` 共享运行时（`mise run run` 或 `mise run run:cli`）。正式发布针对目标系统与架构构建自包含 JIT 包，并将 Web UI 资产嵌入宿主与插件 `.dll`（`-p:RequireWebAssets=true`）：

```sh
mise -E production run release [rid]
```

省略 `rid` 时为本机构建；可传入 `win-x64`、`linux-arm64`、`osx-arm64` 等 .NET RID。产物统一输出在 `.local/release/<rid>/`，在 Windows、Linux 与 macOS 上目录布局一致（用户机器无需安装 mise、Node.js、.NET SDK 或共享运行时；不使用 macOS `.app` 包装、产品 Swift 构建或 .NET macOS 工作负载；平台签名与公证属于后续分发步骤）：

| 产品包 | 目录 | 运行角色与启动入口 |
| --- | --- | --- |
| 宿主 | `.local/release/<rid>/host/` | 默认启动 HTTP API 与内嵌 Web UI（在现代浏览器打开监听地址）；`--cli` 运行本地交互命令；`--worker=true` 以无头工作节点运行且不映射 Web UI。保留同级 `plugins/` 目录，带界面的插件已将各自 Web 产物嵌入 `.dll`。 |
| 远程 CLI | `.local/release/<rid>/cli/` | 通过 `--endpoint https://SERVER` 经 HTTPS 连接远程宿主，无需本地数据库。加载同级 `plugins/` 中的 `Client` 入口。 |

维护者更新 `global.json` 中的 SDK 补丁并重新发布产品包，即可向用户交付运行时安全修复。产出某 RID 的包不代表该平台已完成端到端运行时与浏览器验收；详见 [MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)与 [Web 工具链与静态检查](2026-12-12-web-toolchain-and-lint.zh.md)。

## 工作区数据库路径与 Windows 7 边界

本地构建与本地发布的 Release 包必须通过 `--database <文件>` 参数或 `database` 环境变量显式指定工作区（`mise run run` 和 `mise run run:cli` 显式传入 `.local/workspace/workspace.db`；不在二进制或包内写入开发机路径）：

```sh
.local/release/osx-arm64/host/LazyTuiHub --database "$PWD/.local/workspace/workspace.db" --urls http://127.0.0.1:5170
```

应用托管文件（如 `keys/` 与插件默认数据目录）跟随所选工作区目录，并尊重显式覆盖。只有 GitHub Actions CI 发布的 Release 包可默认使用平台当前用户的应用数据目录（在发布时确定）。

Windows 7 SP1 x64 使用常规 `win-x64` 包作为无头工作节点与 CLI 下限，其已验证范围与系统补丁前提见 [CLI 与 Windows 7 兼容性](2026-11-23-mvp-win7-cli.zh.md)，位于微软操作系统支持矩阵之外。
