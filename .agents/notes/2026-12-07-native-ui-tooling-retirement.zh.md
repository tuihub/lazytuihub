---
status: archived
superseded_by:
  - 2026-12-11-web-ui-tooling.zh.md
category: repository
---
# 退役产品原生 UI 工具链

[English](2026-12-07-native-ui-tooling-retirement.en.md) | 中文

本 Note 完整接续[Swift 源码检查](2026-11-29-swift-lint.zh.md)。[原生 UI 评估](2026-12-07-mvp-native-ui-evaluation.zh.md) 撤回产品 SwiftUI/AppKit 实现和原生验收驱动。工具链跟随实际保留的产品源码，不为维持检查而保留已经不用的语言或绑定架构。

## 对原约定的覆盖

| 原有责任 | 后继处理 |
| --- | --- |
| 在产品、插件和测试中发现手写 Swift，排除生成文件和原型；按 4 空格、120 列执行 swift-format | 退役产品 Swift 发现逻辑、格式配置和 `format:swift`，`format:code` 处理保留的产品语言。独立原生视觉样板继续不参与产品样式检查。 |
| 在全新 DerivedData 编译独立的 Swift 6 工作区与测试目标；即使 Xcode 返回成功也检查手写源码警告 | 移除两个产品目标、原生编译步骤和结构化结果检查。Xcode 27.2 的警告行为保留为历史证据，不成为 Avalonia 构建的要求。 |
| SwiftLint 所有权、任务、条件检查，产品强制操作规则、函数限制和测试例外 | 随对应源码目标退役 SwiftLint 安装、根目录与测试配置及 `check:swift`。不把 Swift 专用限制转为新的 C# 限制。 |
| 各平台按 150 token 检查产品 Swift 重复 | 继续执行现有产品 C# 重复检查，从输入范围移除产品 Swift。保留的开发样板仍属实验。 |
| C ABI 审查；委托存活、UTF-8 借用及 NSView 引用转交 ARC | 移除产品 ABI、原生视图契约、绑定项目和 `review:swift-memory`。这些所有权约定描述被撤回的实现，不成为恢复后的 Avalonia 页面契约。未来若接入互操作，按实际边界定义所有权。 |
| runner 提供指定 Xcode 时执行原生 CI，否则说明缺少版本；保留跨平台重复检查 | 移除原生产品 CI、`.xcode-version`、macOS 工作负载安装及对应项目诊断。保留常规构建、测试、lint、重复检查和 CodeQL 责任。 |

原 Note 归档时保持正文不变。旧源码链接描述当时仓库，不是现行命令或文件。后继因产品实现被移除而明确退役上述责任，不将旧检查解释为内存安全或原生行为完整性的证明。

## 当前产品与可选参照

产品恢复普通 .NET/Avalonia 构建和自包含 JIT 打包，继续遵守未变的 [.NET 交付约定](2026-11-24-dotnet-delivery.zh.md)。不再需要 `setup:macos` 或产品 Swift/macOS 工作负载。显式运行独立原生视觉样板时，仍需 Xcode 命令行工具及样板自身支持的 macOS 运行环境，但不设仓库级 Xcode 固定版本或原生产品门禁。

现行命令见[桌面指南](../../docs/development/desktop-mvp.zh.md)，交互和视觉证据见[UI 自查指南](../../docs/development/desktop-ui-review.zh.md)。退役旧工具链不代表恢复后的产品行为或原生等价已经验证。

## 历史引用

固定决策修订保留 [Swift 任务实现](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.agents/scripts/swift.mjs)、[SwiftLint 规则](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swiftlint.yml) 和[格式配置](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swift-format)，Git 同时保留对应测试例外和原生源码。

完全归档的 Note 可以继续引用已移除的实现文件，无需改写冻结正文。Markdown 检查仅将 archived Note 中已不存在的相对本地非 Markdown 源码／配置链接按历史引用处理。图片、Markdown／Note 链接和仍存在的目标继续正常检查，包括锚点。superseded Note 仍有未覆盖的生效内容，不享受此例外。这项定向处理保留历史证据，无需保留虚假源码文件，也不要求 CI 重建本地历史。
