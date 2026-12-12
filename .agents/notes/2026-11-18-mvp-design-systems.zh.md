---
status: proposed
category: architecture
---
# 设计系统归属与比较证据

[English](2026-11-18-mvp-design-systems.en.md) | 中文

## 当前设计契约

[MVP Web 前端决策](2026-12-11-mvp-web-frontend.zh.md)取代被否决的 [Avalonia Universal UI 方案](2026-12-08-mvp-avalonia-universal-ui.zh.md)，为宿主 Web 外壳与官方内置 Web 插件（Reader、Games）选定 **Adobe Spectrum 2（`@react-spectrum/s2`）**。官方 Web 界面不再于自研 Avalonia 封装下同时模拟三套原生桌面主题，而是采用单一、完整、Apache-2.0 许可的桌面级设计系统，基于 React Aria 无障碍原语、编译期原子样式宏（`unplugin-parcel-macros` + `lightningcss`），并即时支持明暗模式与减弱动效。

构建工具链剥离 Spectrum 内置的 `Adobe Clean` 加载器与 `@font-face` 规则，确保不打包专有字体、运行期不向 `use.typekit.net` 发起请求，在 macOS、Windows 和 Linux 统一使用系统与开源界面／等宽字体栈。第三方插件不被强制绑定 Spectrum 2，可通过框架无关的原生 DOM `mount(container, context)` 契约自由挂载。[Web UI 工具链](2026-12-11-web-ui-tooling.zh.md)

## 补偿边界

由于成熟浏览器承担文字排版、中日韩输入法、滚动、剪贴板与无障碍树，Spectrum 2 承担控件交互态与焦点环，LazyTuiHub 不再维护多主题控件补偿层（`LazyTuiHub.UniversalUi`）。官方 Web 模块在各自容器内挂载从 `context.theme` 同步的 Spectrum `<Provider elementType="div">`，并将布局样式限定在自身产物内，避免跨插件样式串扰。

审阅聚焦于清晰的信息层次、一致的明暗表面、可见键盘焦点与交互态、整齐的网格对齐以及完整可用的业务操作，不采用像素偏移或字形中心断言。[UI 验证指南](../../docs/development/desktop-ui-review.zh.md)记录现行 Web 审阅流程。

## 保留的实验依据

独立[样板](../prototypes/design-baselines/README.zh.md)包括 Microsoft Fluent UI React、Google Material Web、原生 AppKit 和直接加载 Avalonia 包的例子。Fluent Web 不是 WinUI 桌面，AppKit 是原生参照而非另一套 Skia 主题。命令与前提保持可选，不转为产品门禁。

早期 macOS 运行中，即使请求字重都为 Normal，不同库仍解析出不同字体。AppKit view-cache 图片可能丢失合成内容。Headless 绘图／捕获及请求字体元数据不证明真实 IME、读屏、逐字回退或原生光栅化。因此应区分看到的外观与推断出的字重错误。

最初应用用共享模板替换了供应方已有的按钮行为，还混用了颜色资源。这些是集成问题，不证明生态缺乏按钮、状态或主题。当前归属规则针对根因：主题／组件层统一呈现，业务视图消费它。

卸载主题实验中，四个已移除的 FluentAvalonia 主题仍可达；所检查实现订阅了平台颜色变化而没有对应取消订阅。其他样本在使用正确生命周期后释放了被测主题。这是重复替换主题的弱引用证据，不是堆内存估算或普遍无泄漏认证。冷启动设计从产品契约中移除这项替换操作，不把旧实验改写为通过，也不证明所有库生命周期。

Material.Avalonia 的 3.x 包采用较早视觉词汇；CCSWE 提供 M3 控件，但仍需明确的颜色、排版和状态集成。Devolutions 提供 Avalonia 模板及经典／玻璃资源，不把控件变成 NSButton／NSPopover；必须遵守标准初始化，省略 `BeginInit`／`EndInit` 的探针属于工具用法错误。应据此区分包的局限、错误使用与整个框架的能力。

样板 README 和已退役并保留在 Git 历史中的 A/B 实验里的原生、Web、headless 观察保留为历史，不认证新的骨架或迁移后的 Reader／Games 流程。[原生 UI 评估](2026-12-07-mvp-native-ui-evaluation.zh.md)记录独立 SwiftUI 桥接被撤回的原因。

## 参考来源

- Windows 桌面：[NavigationView](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/navigationview)、[排版](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/typography)、[颜色](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/color)和 [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery)。
- Apple：[HIG skill](../skills/apple-hig/SKILL.md)、[侧栏](https://developer.apple.com/design/human-interface-guidelines/sidebars)、[搜索](https://developer.apple.com/design/human-interface-guidelines/search-fields)、[提醒](https://developer.apple.com/design/human-interface-guidelines/alerts)。
- Material：[M3](https://m3.material.io/)、[自适应导航](https://developer.android.com/develop/ui/compose/layouts/adaptive/build-adaptive-navigation)和[官方 Android Catalog](https://github.com/material-components/material-components-android)。
- 检查过的实现：[FluentAvalonia 主题生命周期](https://github.com/amwx/FluentAvalonia/blob/215ee0481e8b0e6d396cbe2a0f33dc791c5646ab/src/FluentAvalonia/Styling/Core/FluentAvaloniaTheme.axaml.cs)、[Devolutions 经典资源](https://github.com/Devolutions/avalonia-extensions/blob/7ef3ab09b1696938009c7923efda44490a848445/src/Devolutions.AvaloniaTheme.MacOS/README.md)、[CCSWE 按钮](https://github.com/CCSWE-Avalonia/CCSWE.Avalonia.Material/blob/b75cfa8a65ecb02560888a57ea517cf5bf3bf284/src/CCSWE.Avalonia.Material/Controls/Button.axaml)。

区分官方来源单位与实测 Avalonia DIP，说明实际审阅的实现、宿主、设计及交互。来源或主题名称本身不证明完整设计系统或原生一致性。
