---
status: proposed
category: architecture
---
# MVP UI 组件与撤回的 Universal Gallery

[English](2026-12-01-mvp-ui-components.en.md) | 中文

## 当前决策

官方 GUI 插件用 Avalonia 控件编写 C#/AXAML 页面，通过 `LazyTuiHub.Sdk.Avalonia` 注册 `AddDesktopPage<TPage>`，其中 `TPage : Avalonia.Controls.Control`。插件维护高层页面结构、状态、操作和响应式取舍；宿主挂载并缓存页面，提供共享导航、视觉角色和受支持的操作生命周期。[桌面指南](../../docs/development/desktop-mvp.zh.md)

不依赖渲染器的 Universal 组件／会话层、macOS 原生渲染器和 Universal Gallery 已撤回，不再作为第二套受支持的插件契约。[原生 UI 评估](2026-12-07-mvp-native-ui-evaluation.zh.md) 记录实际失败、成功修正和维护取舍；[框架可用性标准](2026-12-07-framework-usability.zh.md) 同样适用于替代方案。

## 实验已经说明什么

实验把插件拥有的页面模板与通用控件分开。插件用 C# 声明操作、输入、集合、布局、导航和反馈，SwiftUI/AppKit 实现原生控件，共享会话协调选择、请求和导航。区域构建器、稳定组件标识和可观察的原生绑定尝试让局部状态更新已挂载区域，同时保留输入控件和焦点。

Gallery 提供可操作的控件样板、对应 C# 示例，以及阅读器、资料库和编辑器的完整组合。修正后的实时文本绑定、结果变化、输入身份和焦点已经实际通过，后续 Gallery 审阅也完整运行成功。这证明演示机制可以工作，不能消除公共抽象在挂载、身份、所有权、观察、平台焦点和辅助功能角色上的维护责任。

[a08a4e4 的历史源码](https://github.com/tuihub/lazytuihub/tree/a08a4e4c22221c6198e9d0edef30feed140850e9/plugins/LazyTuiHub.Plugin.TuiHub.UiGallery) 保留已提交的 Gallery，之后的绑定实验见评估 Note 的执行证据。原 `demo:gallery`、`test:gallery` 和组件覆盖门禁随被检查的契约一起退役。

## 保留的目标与后续工作

组件手册仍是有价值的开发需求：展示真实控件、状态变化、组合，以及对应的受支持代码。旧 Gallery 演示已经移除的契约，继续把它作为现行文档会误导 Avalonia 插件作者。真实 Articles、Games 页面和独立[设计系统样板](../prototypes/design-baselines/README.zh.md) 继续保留，但它们不构成一套完整的 Avalonia 组件手册。

高层业务模板继续归插件。直接复用 Avalonia 的控件、绑定和样式体系；共享应用控件应当凭真实用途证明维护价值。不为保留原组件清单重新建设一套不依赖渲染器的词汇。后续手册和抽象都应按可用性标准服务实际使用者。

[macOS 设计图](2026-11-30-mvp-macos-desktop-design.zh.md) 保留体验目标和原生参照场景，不把全部 SwiftUI/AppKit 交互变成已实现的 Avalonia 承诺。按[桌面审阅流程](../../docs/development/desktop-ui-review.zh.md) 检查实际交付的页面。
