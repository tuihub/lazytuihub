---
status: proposed
category: architecture
---
# MVP UI 框架选型与桌面接入

[English](2026-11-17-mvp-ui-comparison.en.md) | 中文

## 产品前端方向

LazyTuiHub 已从 Avalonia 转向内嵌于现有宿主和插件 `.dll` 中的纯 Web 前端。`LazyTuiHub.Web` 通过标准 HTTP/JSON 与 SSE 提供宿主外壳与已激活插件的 ESM 模块，在同一 Kestrel 宿主下统一本地与远程运行，不引入私有 WebView 桥接；业务服务、DAO、HTTP 和 CLI 保持独立。[当前 Web 前端决策](2026-12-11-mvp-web-frontend.zh.md) · [Web 工作区指南](../../docs/development/desktop-mvp.zh.md)

此前的两轮桌面 UI 探索均已撤回：SwiftUI/AppKit 产品与跨渲染器 Universal/Gallery 层在[原生 UI 评估](2026-12-07-mvp-native-ui-evaluation.zh.md)后撤回，随后的 [Avalonia Universal UI 方案](2026-12-08-mvp-avalonia-universal-ui.zh.md)也因避免五年周期内持续维护自研跨平台控件库而否决。产品 Swift 与 Avalonia 工具链均在 [Web UI 工具链后继 Note](2026-12-11-web-ui-tooling.zh.md) 中退役。

官方内置 Web 界面统一采用 React 19 与 Adobe Spectrum 2（编译期样式宏及系统／开源字体栈，不含专有 `Adobe Clean`）。下列 Avalonia／Uno 比较证据保留为历史参考，不是 Web 前端的验收依据。[设计系统评估](2026-11-18-mvp-design-systems.zh.md) · [UI 验证指南](../../docs/development/desktop-ui-review.zh.md)

## 早期框架比较

2026-11-18 的比较促成了初版 Avalonia 原型。下文记录当时所测框架版本在 macOS 上的表现。[比较指南](../../docs/development/ui-comparison.zh.md)提供 Avalonia 和 Uno 原型的运行方式及同场景操作。

## 比较原型实现

两边共用包含 600 篇中英文文章的 RSS 三栏阅读示例、阅读状态、图位置和强类型页面插件契约。数量是比较工作量，不是应用限制。各自的控件实现工具栏换行、页面淡入、明暗主题、可拖动缩放的五节点画布和独立托管 DLL 页面。图展示连接，不执行产品工作流。

宿主通过 `ReferenceOutputAssembly="false"` 构建插件，将入口 DLL 复制为 `plugins/SamplePlugin.dll`，通过默认程序集上下文冷启动加载，共享框架与契约类型。导航保留已加载视图的状态。实现缺失或禁用时，阅读器与诊断仍可用。不实现热卸载或私有依赖版本求解。

实验性 UI 契约不修改[产品插件契约](2026-11-17-mvp-plugins.zh.md)。示例数据仅保留在当前进程，不读取或修改产品工作区。SQLite、产品路由、持久化和完整图形工作流编辑器不属于本轮比较。版本记录在原型构建配置中，不替换仓库 SDK 基线。

## 已观察证据

2026-11-24，Avalonia 12.1.6／Labs.Panels 12.1.0 和 Uno 7.0.65／Toolkit 11.0.1 的 Release 构建与自动检查均在 macOS ARM64、.NET 10.0 上通过。Uno 另运行了 Cupertino 9.0.1。检查覆盖初始阅读布局、搜索、按视口创建列表容器、共同的订阅源与已读状态、DLL 创建的视图、禁用插件后的启动、缺失 DLL 诊断、Flex 换行与伸缩、图和缩放状态。

固定无窗口视口中，600 条数据对应 Avalonia 13 个、Uno Fluent 24 个已创建列表容器，说明该场景下两边都没有一次性创建全部容器。缓冲策略不同，不能据此做性能排名。Uno 需要 XAML 资源初始化和异步搜索事件处理；Avalonia 提供布局变换包装控件，Uno 原型则围绕渲染变换调整滚动范围。

Avalonia 原型实现原生 Reader／Workflow 菜单，Uno 原型使用窗内导航。原生菜单只在 Avalonia 上验证过。

## 原生比较与剩余边界

随后已在 macOS 原生窗口中按相同逻辑尺寸操作两个渲染器。Uno 的 AppWindow 物理像素尺寸现通过 XamlRoot.RasterizationScale 换算，修正原型中的 Retina 尺寸差异。两边均实际完成筛选／搜索、已读状态、列表滚动、DLL 视图与计数导航保留、115% 缩放前后拖动节点、重置、内容主题切换，以及约 500 个逻辑单位宽时的工具栏换行。Avalonia 的原生 View 菜单也实际切换到了 Workflow。

两个新的 Uno Fluent 进程均复现了笔记中 Enter 不换行、Command+F 不聚焦搜索。Workflow → + 后，工具读取的可访问性树也均退化为 unknown 节点，但图像和指针操作仍可用；Avalonia 则保留了控件树。这些是当前原型、工具和运行时的观察，归因框架前仍需独立输入与可访问性验证，不代表 Uno 整体缺少多行控件、快捷键或无障碍能力。

Cupertino 版本现显式导出隐式样式；先前只加载资源，未实际应用。原生截图已确认基础控件和字体变化，列表仍混用另一套样式，不构成完整 macOS 桌面界面。截图边缘黑区及 Clip 点击后未观察到计数更新，仍属于待区分的布局、输入或截图现象，不能算完整原生交互通过。指南记录了具体范围和复现步骤。

两边中文显示和粘贴可用，但实际输入法组合输入与候选框位置、GPU 帧表现尚未确定。未运行 Android、Windows、旧 Windows 或 Linux。工具超时和早期坐标错误不计入框架判断；无窗口 Loaded 耗时、工作集快照和容器数仍只用于诊断，不代表原生首帧、峰值内存、帧率或安装体积。
