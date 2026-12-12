---
status: proposed
category: architecture
---
# UI 组件与已撤回的跨渲染器 Gallery

[English](2026-12-01-mvp-ui-components.en.md) | 中文

## 当前组件边界

[MVP Web 前端决策](2026-12-11-mvp-web-frontend.zh.md)取代已否决的 [Avalonia `UniversalUi` 方案](2026-12-08-mvp-avalonia-universal-ui.zh.md)。LazyTuiHub 不再维护自研跨平台控件库或独立组件图册，宿主 Web 外壳与官方内置 Web 插件直接使用 **Adobe Spectrum 2（`@react-spectrum/s2`）**（Apache-2.0 组件与编译期样式宏，并剥离专有 `Adobe Clean` 字体改用系统／开源字体栈）。

插件 UI 集成采用 [plugin-contract.d.ts](../../.agents/web/plugin-contract.d.ts) 定义的框架无关原生 DOM `mount(container, context)` 契约。各插件交付独立自包含的 ESM 包（`LazyTuiHub.WebUi/*`），在自身挂载容器内隔离组件库与状态生命周期，仅通过 `PluginMountContext`（`api`、`storage`、`navigation`、`shortcuts`、`events`、`theme`、`browseDirectory`、`setPageBadge`、`notify`）与宿主协作。已退役的 `LazyTuiHub.UniversalUi` 库与 `gallery:ui` 原型保留在 [Git 修订 `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f)。[Web UI 工具链](2026-12-11-web-ui-tooling.zh.md) · [框架可用性](2026-12-07-framework-usability.zh.md)

## 已撤回实验

跨渲染器 Universal 组件／会话层、原生 macOS 渲染器和旧 Universal Gallery 不再是受支持的插件契约。它们通过区域 builder、稳定标识和可观察绑定，把 C# 声明映射到 SwiftUI／AppKit。修正后的文本、结果变化、输入标识和焦点曾工作，后续 Gallery 也完成运行；但普通插件作者不应承担该抽象背后的挂载、原生所有权、观察和平台语义维护成本。[原生评估](2026-12-07-mvp-native-ui-evaluation.zh.md)

[旧 Gallery 保留在 Git](https://github.com/tuihub/lazytuihub/tree/a08a4e4c22221c6198e9d0edef30feed140850e9/plugins/LazyTuiHub.Plugin.TuiHub.UiGallery)。其 `demo:gallery`、`test:gallery` 和组件覆盖门禁随契约退役，被否决的 Avalonia 库（`622bc9f`）与现行 Web 前端均不为保留旧清单恢复旧词汇。

[原生设计图](2026-11-30-mvp-macos-desktop-design.zh.md)和独立[设计样板](../prototypes/design-baselines/README.zh.md)保留各自记录范围内的参考价值，不认证当前组件。按 [UI 自查指南](../../docs/development/desktop-ui-review.zh.md)核对选定实现与实际证据。
