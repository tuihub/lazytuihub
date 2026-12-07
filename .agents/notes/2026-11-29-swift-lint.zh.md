---
status: archived
superseded_by:
  - 2026-12-07-native-ui-tooling-retirement.zh.md
category: repository
---
# Swift 源码检查

[English](2026-11-29-swift-lint.en.md) | 中文

在 macOS 上，`mise run check:code` 检查产品 Swift 代码和原生测试驱动。`mise run format:code` 使用 Xcode 随附的 swift-format，按 4 个空格缩进，以 120 列为目标行宽。两条命令都从 `src/`、`plugins/` 和 `tests/` 中选取手写 Swift 文件，包含 Git 可见的新文件。生成的 `*.generated.swift` 文件和开发原型不参与样式检查。[格式配置](../../.swift-format)

工作区框架和测试驱动各自拥有 Xcode 目标，都采用 Swift 6 语言模式和产品的最低 macOS 部署版本。原生检查在全新的 DerivedData 目录中编译两个目标，将警告视为错误，并读取各自的结构化构建结果。Xcode 27.2 曾在两个目标存在主线程隔离警告时返回成功，因此构建结果中归属于手写 Swift 文件的警告也会使检查失败。编译测试驱动无需打开窗口或准备数据库。[原生检查](../scripts/swift.mjs)

SwiftLint 对产品和测试都检查丢弃闭包式通知观察者令牌、未处理可抛错任务、重复条件和相同操作数。产品代码另查强制类型转换、强制尝试和强制解包。按 SwiftLint 的计数方式，每个产品函数最多 100 行，圈复杂度上限为 30。测试目录包括插件自己的测试，允许使用强制操作，也允许将完整场景写在同一个函数内。各平台的 jscpd 都对产品 Swift 代码执行与 C# 相同的 150 token 重复检查。[产品规则](../../.swiftlint.yml) · [测试例外](../../tests/.swiftlint.yml) · [重复检查](../../.jscpd.json)

修改 C ABI 时，在 macOS 上运行 `mise -E development run review:swift-memory`，对照托管调用方审查报告中的指针操作。宿主保持回调委托存活，直至原生运行函数返回。回调只在调用期间借用 UTF-8 参数。插件移交持有一个引用的 NSView，Swift 接管该引用并交给 ARC 管理。这些所有权约定需要核对两端的实现。[托管调用方](../../src/LazyTuiHub.Desktop.Mac/NativeWorkspace.cs) · [插件视图契约](../../src/LazyTuiHub.Sdk/Ui/Mac/IAppKitContent.cs)

主分支 CI 的 macOS runner 安装了 `.xcode-version` 指定的 Xcode 时，执行完整原生检查。缺少该版本时，CI 会在警告和任务摘要中写明原因。跨平台的质量任务仍执行重复检查。[CI 工作流](../../.github/workflows/ci.yml)
