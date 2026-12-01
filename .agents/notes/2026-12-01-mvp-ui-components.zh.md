---
status: proposed
category: architecture
---
# MVP 界面组件库与开发 Gallery

[English](2026-12-01-mvp-ui-components.en.md) | 中文

官方插件用 Universal 组件与页面模板组装界面。插件决定内容、动作、业务顺序和展示优先级。组件实现共同的设计规则，平台负责原生呈现。验收者在 UI Gallery 中按类别浏览、比较并操作真实界面。Gallery 插件跨平台运行，每个通用组件同时提供外观 demo 和 C# 用法，macOS 首先接入。[桌面设计 Note](2026-11-30-mvp-macos-desktop-design.zh.md)继续规定产品体验与整窗验收。

## 源码按使用者组织

| 位置 | 职责 |
| --- | --- |
| `src/LazyTuiHub.Sdk/Ui/Components/<用途>/` | 插件可组合的公开 C# 契约。分组随产品需要建立，例如 Actions、Records、Feedback、Forms、Collections、Navigation。 |
| `src/LazyTuiHub.Sdk/Ui/Templates/` | 定义页面或面板的内容位置和组合关系。例如检查器接受摘要、操作区和有序记录组。 |
| `src/LazyTuiHub.Desktop.Mac/Native/WorkspaceUI/` | 用相同的 `Components/<用途>/` 和 `Templates/` 路径放置对应实现。窗口、桥接与平台私有辅助视图另按自身职责组织。 |
| `src/LazyTuiHub.Ui/` | 延续各平台共用的会话职责，包括选择、命令分发、请求和返回位置。 |
| `plugins/<插件项目>/Gui/` | 选择模板，提供各位置的内容和动作，组装业务专属区域。第三方插件仍可使用已有的原生视图入口。 |

例如 `Components/Actions/UiActionGroup.cs` 对应 `Components/Actions/ActionGroup.swift`，`Templates/UiInspector.cs` 对应 `Templates/Inspector.swift`。目录对齐到公开能力；SwiftUI 的按钮样式、AppKit 的焦点辅助器可以只存在于 macOS 实现。文件拆分沿用现有工程。平台以后接入时，再为其已支持的能力建立目录。

模板定义区域顺序、收缩策略和焦点交接。页面可省略可选区域、挑选组件变体、排列记录组，也可在业务内容位置内组合专属内容。控件的字阶、行内对齐和内距跟随组件或系统默认。只有插件确实需要选择的参数才进入 SDK。官方插件共同使用这份库；业务专属的封面识别信息仍由游戏插件提供。

## 组件如何用于产品

以游戏详情为例。插件把“编辑资料”放进主操作位，“匹配来源”放进常用操作位，将其余命令放入更多操作，并按业务需要排列资料组。操作区在宽度充足时并排显示前两项，收窄时先把常用操作移入菜单；同一个操作沿用原有标识、可用状态和调用路径。来源账户记录也可使用这个操作区，提供自己的动作。匹配是否唯一由游戏插件判断，共享记录组件按插件给出的显示状态呈现。标题翻译或图标变化不影响状态。

已有的 `UiAction`、`UiRecord`、`UiSection` 和页面会话是这次提取的起点。实施时将有序动作分组和检查器内容纳入类型明确的契约，沿现有 C# 会话与 Swift 状态桥传给生产渲染器。组件接收所需值及发出命令的回调；页面负责将回调接入当前会话。产品与样例都能使用该实现。

## 目录与导航

Gallery 是插件作者查组件的手册。侧栏按组列出每个条目，点一次即可打开。总览按相同顺序链接到同一批条目。搜索覆盖组件名、公开 C# 类型、用途与别名。组件页标出 SDK 类型，可沿面包屑返回分组或总览，也可在页底打开相邻条目。包含三个或更多示例的页面提供可见的页内导航。

| 目录层次 | 分组 | 条目边界 |
| --- | --- | --- |
| 通用组件 | 基础规范、布局、操作、表单与输入、数据展示、导航、反馈与弹层 | 可独立辨认的控件和布局行为各占一页。单选组和下拉选择器共用选择契约，操作手势不同，各有入口。强调程度、禁用态和内容变化在页内对照。 |
| 架构与领域 | 工作区外壳、领域套件、页面模板 | 先展示宿主的分栏与检查器，再展示元数据来源等领域组件，最后提供阅读器等完整页面。整窗示例拥有独立会话。 |

布局示例使用有名称的内容和真实容器。可用宽度改变排布时，示例才提供宽度标尺与预设。工具栏示例打开真实工作区，可观察选择怎样改变可用命令。弹层既显示静态面板，也能触发同一实现。手册页头和页脚使用公开的面包屑与翻页组件。每个示例将真实组件与编译时捕获的 C# 构造表达式放在一起；整页示例展示页面的组装代码。直接调用系统控件的组件也收录在册，供不同平台使用相同输入比对。

目录参考 daisyUI 的按名称查找、Bootstrap 对布局与表单的分组、Tailwind 对布局行为的图解，以及 shadcn/ui 对组件与组合页面的分别展示。控件的呈现与交互遵循各平台规范。[daisyUI](https://daisyui.com/components/) · [Bootstrap](https://getbootstrap.com/docs/5.3/layout/grid/) · [Tailwind CSS](https://tailwindcss.com/docs/grid-template-columns) · [shadcn/ui](https://ui.shadcn.com/docs/components) · [Apple HIG](https://developer.apple.com/design/human-interface-guidelines/components)

## 开发与验收

可选的 Gallery 插件注册平台无关的 C# GUI 入口，持有示例和内存数据。SDK 提供通用组件与文档契约。宿主负责原生渲染、命令分发与窗口生命周期。官方插件使用这套组件，第三方插件可提供自己的原生视图。

在 macOS 上运行 `mise -E development run demo:gallery`。开发任务在 `.local/ui-gallery/` 下构建含 Core、Storage.Sqlite 与 Gallery 的宿主。打开 Grid 可观察折行，搜索 *accordion* 可找到 Disclosure，进入 Page templates 可打开独立的 Reader 窗口。展开 **C# usage** 即可阅读、复制实现。

托管测例沿目录链接验证可编译的用法和公开组件覆盖。原生交互检查验证宽度变化、命令触发和独立窗口返回等必须运行界面才能确认的行为。人工验收关注能否找到组件、视觉层次是否清晰、操作是否符合平台习惯。完整产品窗口仍按桌面设计图验收。[桌面开发指南](../../docs/development/desktop-mvp.zh.md) · [原生验收规范](../../docs/development/desktop-ui-review.zh.md)
