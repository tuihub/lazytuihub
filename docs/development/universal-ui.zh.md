# Universal UI

[English](universal-ui.en.md) | 中文

`LazyTuiHub.UniversalUi` 维护桌面的设计资源、通用控件和响应式骨架。插件通过普通 Avalonia 属性、编译式绑定、命令和数据模板组合业务内容。库不解释第二套页面语言，也不引用业务或框架模型。[UI 决策](../../.agents/notes/2026-12-08-mvp-avalonia-universal-ui.zh.md)记录分工，[桌面开发指南](desktop-mvp.zh.md)说明工作区与插件集成。

## 安装一套设计

独立 Avalonia 应用引用[组件库](../../src/LazyTuiHub.UniversalUi/)，在创建控件前安装一次主题：

```csharp
Styles.Add(UniversalStyles.CreateTheme(UniversalDesign.Fluent));
```

Automatic 在 macOS 选择 MacOS，在 Android 选择 Material，其余选择 Fluent。显式选择独立于宿主 OS。FluentAvalonia、Devolutions、CCSWE 命名空间及主题包只在 UniversalUi 内部使用，插件、SDK 消费者和桌面设置页不直接依赖它们。

进程始终保留启动时的设计。修改设计只保存配置并显示“重启后生效”横幅，不卸载主题或替换窗口。System／Light／Dark 通过 `RequestedThemeVariant` 即时切换，Reduce Motion 也即时生效。真实 OS 的修饰键、菜单、输入法和平台集成归宿主服务；选择设计不证明另一操作系统已经支持。

## 通过骨架组合页面

| 骨架 | 职责 |
| --- | --- |
| `AppShellScaffold` | 插件导航、固定基础设施入口、全局连接横幅和当前模块；维护侧栏、导航轨、紧凑覆盖导航及 Material 底栏。 |
| `WorkspaceScaffold` | 子导航、主内容、检查器和表单抽屉；维护分栏折叠、窄窗详情／返回、模态遮罩、焦点约束与回归。 |
| `PageScaffold` | 语义标题／副标题、搜索、命令、筛选、横幅、不引起跳动的忙碌指示、空状态和主体；维护页头换行。 |
| `DrawerFormScaffold` | 固定标题／关闭区、可滚动字段、可见错误及吸底提交／取消动作；通过绑定保留失败草稿并表达忙碌状态。 |

框架按可用宽度分类：小于 600 DIP 为 Compact，600 起为 Medium，840 起为 Expanded，1200 起为 Large。Compact／Medium 以一个主栏配合覆盖层或详情导航；Expanded 最多双栏并排；Large 可同时显示子导航、内容和检查器。各宽度的抽屉均由框架维护。插件选择插槽与布局意图，不监听 `SizeChanged` 搬运控件或改写 Grid 行列。

标准桌面窗口初始为 1240 × 800 DIP，最小为 480 × 520。超宽集合可以增加列数；阅读正文居中限宽，表单和单列详情也限宽，不把输入框拉满整个窗口。这些尺寸及 1600 DIP 超宽策略由共享资源维护，是项目布局决策，不是物理设备认证。

## 使用语义资源

使用 `DynamicResource` 和文字角色，不在页面局部补皮肤。间距资源如下：

| 资源 | Fluent | MacOS | Material |
| --- | --- | --- | --- |
| `UniversalSpaceXs` | 4 | 4 | 4 |
| `UniversalSpaceSm` | 8 | 6 | 8 |
| `UniversalSpaceMd` | 12 | 10 | 12 |
| `UniversalSpaceLg` | 16 | 14 | 16 |
| `UniversalSpaceXl` | 24 | 20 | 24 |
| `UniversalSpace2Xl` | 32 | 28 | 32 |
| `UniversalPagePadding` | 24,20 | 20,16 | 24,20 |
| `UniversalCardPadding` | 16 | 14 | 16 |
| `UniversalRowPadding` | 12,8 | 10,6 | 16,10 |

文字使用 `page-title`、`headline`、`section-title`、`item-title`、`body`、`reading`、`caption` 和 `mono`。主题决定字号、字重、行高及 CJK 字体回退。普通文本默认继承 `body`，代码、路径和标识使用 `mono`。

颜色角色覆盖窗口／画布／表面／提升表面、遮罩、分隔线、主次文字、强调、悬停、选中及其前景，以及成功／警告／危险反馈。`SymbolIcon` 按所选设计映射有许可来源的语义矢量图标。把可达名称和提示放在实际操作控件上，图标按钮也不例外。

补偿只发生在两处：主题适配层处理字体、颜色和基础控件状态，UniversalUi 组件／骨架处理组合与交互。插件 `Gui/`、连接页和设置页只绑定状态、组合内容，不定义 `ControlTheme`／`ControlTemplate`，不按设计分支，不硬编码颜色／字体，也不写负边距或光学偏移补丁。局部间距使用共享资源或约定的 0／4／8／12／16／24／32 栅格。业务数据模板正常使用。

焦点指示缺失、禁用态无法区分或文本不可读，应在负责该行为的层级修复。不要补偿 0.5–1.5 DIP 的字形中心差异，也不要求 Skia 文本逐像素匹配 AppKit。保留有用的选择与焦点行为，不为亚像素滚动恢复堆叠状态机制。

## 组件族

| 组件族 | 公开用途 |
| --- | --- |
| 动作与确认 | `ActionButton` 区分操作后果和视觉强调；`CommandBar` 保持调用方的直接／溢出分组顺序。确认组件维护动作排列、模态交互和捕获的命令目标，初始焦点与 Enter 默认分别处理。 |
| 输入 | `Field` 为普通编辑器提供标签、说明、错误与头部辅助槽；`SearchField` 保留 TextBox 编辑／绑定及内建清空；`TokenField` 维护标签输入、焦点和移除。 |
| 内容与选择 | `Card`、`InteractiveCard`、`ListTile`、`ExpansionTile`、`SegmentedSelector` 提供表面、可交互集合项和选择；`RemoteImage` 集中处理异步加载、缩略解码、取消和占位。 |
| 反馈 | `StatusBanner` 持续显示可操作错误与重启通知；`ToastHost` 显示瞬态通知；`EmptyState` 给出上下文恢复动作；`ProgressIndicator` 区分确定进度与未知工作量。 |

直接使用经过主题适配的 Avalonia `TextBox`、`ComboBox`、`CheckBox`、`ToggleSwitch`、`ScrollViewer` 和集合控件，不为没有独立语义的能力另造包装。共享图像加载使用真实的应用 HTTP 标识，业务插件不另建 HTTP 位图缓存。文章 HTML 解析属于 Reader 的 AngleSharp 投影，不属于通用控件库。

## 保持视图与状态清晰

使用 CommunityToolkit.Mvvm 的属性与命令生成器，显式声明派生属性通知和命令可用性。服务注入 ViewModel；View 使用无参构造，通常只调用 `InitializeComponent`，多态数据模板负责选择 View。禁止 `PropertyChanged("")` 全量广播、`ready`／`restoring` 事件锁和代码后置中的命令式表单拼装。可读数值和简单投影使用 Humanizer 及 Avalonia 内建／函数转换器。

约定的审阅上限为：普通子 AXAML 视图 140 行，复杂组合视图 200 行，代码后置 35 行，子 ViewModel 180 行，工作区协调 ViewModel 220 行。按职责拆分，不靠任意 partial 文件凑数。视图和模板声明 `x:DataType`，不保留为有参 View 构造添加的 AVLN3001 抑制。仓库每文件 1 MiB、每目录最多 16 个手写 C# 文件的门禁不变。

## 浏览与审阅

```sh
mise -E development run gallery:ui -- --design fluent
mise -E development run gallery:ui -- --design macos
mise -E development run gallery:ui -- --design material
```

独立图册按 Token／排版、骨架、动作／对话框、输入／表单、列表／卡片和反馈分组。查看真实控件、公开参数变化、调用示例、明暗、减弱动效及 390／720／1024／1280 DIP 宽度档位。更换设计需新进程。呈现 smoke 不能证明交互、原生行为或全部宽度／状态组合已经通过；按 [UI 自查指南](desktop-ui-review.zh.md)记录实际覆盖。
