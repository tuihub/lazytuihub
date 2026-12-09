---
status: proposed
category: architecture
---
# UI 组件与已撤回的跨渲染器 Gallery

[English](2026-12-01-mvp-ui-components.en.md) | 中文

## 当前组件边界

[当前 UI 决策](2026-12-08-mvp-avalonia-universal-ui.zh.md)将通用控件和四大响应式骨架归入 `LazyTuiHub.UniversalUi`。插件维护业务内容、ViewModel 和类型化动作，通过 Avalonia 绑定／模板组合骨架插槽；SDK 注册模块及可选设置分区，桌面维护连接、统一设置和工作区会话。此约定取代每个插件自行维护响应式页面机制的早期分工。

独立的 `gallery:ui` 是当前组件手册，展示真实支持的控件、变体、参数、生命周期及对应代码。组件可用性可以脱离业务插件单独审阅；完整桌面 PRD 另行要求业务流程。[组件指南](../../docs/development/universal-ui.zh.md) · [框架可用性](2026-12-07-framework-usability.zh.md)

## 已撤回实验

跨渲染器 Universal 组件／会话层、原生 macOS 渲染器和旧 Universal Gallery 不再是受支持的插件契约。它们通过区域 builder、稳定标识和可观察绑定，把 C# 声明映射到 SwiftUI／AppKit。修正后的文本、结果变化、输入标识和焦点曾工作，后续 Gallery 也完成运行；但普通插件作者不应承担该抽象背后的挂载、原生所有权、观察和平台语义维护成本。[原生评估](2026-12-07-mvp-native-ui-evaluation.zh.md)

[旧 Gallery 保留在 Git](https://github.com/tuihub/lazytuihub/tree/a08a4e4c22221c6198e9d0edef30feed140850e9/plugins/LazyTuiHub.Plugin.TuiHub.UiGallery)。其 `demo:gallery`、`test:gallery` 和组件覆盖门禁随契约退役，新 Avalonia 库不为保留旧清单恢复旧词汇。

[原生设计图](2026-11-30-mvp-macos-desktop-design.zh.md)和独立[设计样板](../prototypes/design-baselines/README.zh.md)保留各自记录范围内的参考价值，不认证当前组件。按 [UI 自查指南](../../docs/development/desktop-ui-review.zh.md)核对选定实现与实际证据。
