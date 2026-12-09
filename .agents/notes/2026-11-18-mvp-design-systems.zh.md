---
status: proposed
category: architecture
---
# 设计系统归属与比较证据

[English](2026-11-18-mvp-design-systems.en.md) | 中文

## 当前设计契约

[Avalonia UI 决策](2026-12-08-mvp-avalonia-universal-ui.zh.md)将 FluentAvalonia、Devolutions macOS、CCSWE Material 封装在 UniversalUi 内。设计只在冷启动加载，明暗和减弱动效即时生效。库维护字体、CJK 回退、颜色、图标、控件状态补偿和响应式骨架；业务内容使用共享资源及插槽，不定义局部皮肤或自己的设计断点。

Fluent 面向 WinUI 3／Windows 桌面组合，macOS 面向经典 macOS 15 桌面规范，Material 面向 M3。设计选择不改变宿主 OS，也不承诺原生控件。真实修饰键、菜单、剪贴板、IME 和辅助技术仍属于平台集成。[Universal UI 指南](../../docs/development/universal-ui.zh.md)

## 补偿边界

缺失的焦点／禁用态、不可读颜色和错误字体回退在主题适配层处理。动作槽位、导航形态、输入入口、抽屉行为和公共间距在语义组件／骨架层处理。插件和宿主业务视图只绑定状态、组合插槽，不增加私有主题、裸字号／颜色或缩放事件搬运代码。

原生与 Skia 引擎可能产生不同的字宽、光学中心、抗锯齿和材质效果，不为两者相似增加 0.5 DIP 偏移或像素噪声断言。审阅可读层次、一致表面、可见交互状态、有意义的对齐与可用行为。[自查指南](../../docs/development/desktop-ui-review.zh.md)取代旧的、与业务控件名称耦合的 `review:desktop` 报告。

## 保留的实验依据

独立[样板](../prototypes/design-baselines/README.zh.md)包括 Microsoft Fluent UI React、Google Material Web、原生 AppKit 和直接加载 Avalonia 包的例子。Fluent Web 不是 WinUI 桌面，AppKit 是原生参照而非另一套 Skia 主题。命令与前提保持可选，不转为产品门禁。

早期 macOS 运行中，即使请求字重都为 Normal，不同库仍解析出不同字体。AppKit view-cache 图片可能丢失合成内容。Headless 绘图／捕获及请求字体元数据不证明真实 IME、读屏、逐字回退或原生光栅化。因此应区分看到的外观与推断出的字重错误。

最初应用用共享模板替换了供应方已有的按钮行为，还混用了颜色资源。这些是集成问题，不证明生态缺乏按钮、状态或主题。当前归属规则针对根因：主题／组件层统一呈现，业务视图消费它。

卸载主题实验中，四个已移除的 FluentAvalonia 主题仍可达；所检查实现订阅了平台颜色变化而没有对应取消订阅。其他样本在使用正确生命周期后释放了被测主题。这是重复替换主题的弱引用证据，不是堆内存估算或普遍无泄漏认证。冷启动设计从产品契约中移除这项替换操作，不把旧实验改写为通过，也不证明所有库生命周期。

Material.Avalonia 的 3.x 包采用较早视觉词汇；CCSWE 提供 M3 控件，但仍需明确的颜色、排版和状态集成。Devolutions 提供 Avalonia 模板及经典／玻璃资源，不把控件变成 NSButton／NSPopover；必须遵守标准初始化，省略 `BeginInit`／`EndInit` 的探针属于工具用法错误。应据此区分包的局限、错误使用与整个框架的能力。

样板 README 和 [A/B 实验](../prototypes/avalonia-universal/README.zh.md)中的原生、Web、headless 观察保留为历史，不认证新的骨架或迁移后的 Reader／Games 流程。[原生 UI 评估](2026-12-07-mvp-native-ui-evaluation.zh.md)记录独立 SwiftUI 桥接被撤回的原因。

## 参考来源

- Windows 桌面：[NavigationView](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/navigationview)、[排版](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/typography)、[颜色](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/color)和 [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery)。
- Apple：[HIG skill](../skills/apple-hig/SKILL.md)、[侧栏](https://developer.apple.com/design/human-interface-guidelines/sidebars)、[搜索](https://developer.apple.com/design/human-interface-guidelines/search-fields)、[提醒](https://developer.apple.com/design/human-interface-guidelines/alerts)。
- Material：[M3](https://m3.material.io/)、[自适应导航](https://developer.android.com/develop/ui/compose/layouts/adaptive/build-adaptive-navigation)和[官方 Android Catalog](https://github.com/material-components/material-components-android)。
- 检查过的实现：[FluentAvalonia 主题生命周期](https://github.com/amwx/FluentAvalonia/blob/215ee0481e8b0e6d396cbe2a0f33dc791c5646ab/src/FluentAvalonia/Styling/Core/FluentAvaloniaTheme.axaml.cs)、[Devolutions 经典资源](https://github.com/Devolutions/avalonia-extensions/blob/7ef3ab09b1696938009c7923efda44490a848445/src/Devolutions.AvaloniaTheme.MacOS/README.md)、[CCSWE 按钮](https://github.com/CCSWE-Avalonia/CCSWE.Avalonia.Material/blob/b75cfa8a65ecb02560888a57ea517cf5bf3bf284/src/CCSWE.Avalonia.Material/Controls/Button.axaml)。

区分官方来源单位与实测 Avalonia DIP，说明实际审阅的实现、宿主、设计及交互。来源或主题名称本身不证明完整设计系统或原生一致性。
