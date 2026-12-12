---
status: rejected
category: architecture
---
# Avalonia UI 组合、冷启动设计与交付边界

[English](2026-12-08-mvp-avalonia-universal-ui.en.md) | 中文

## 否决原因

本方案已撤回，并由 [MVP 内嵌纯 Web 前端](2026-12-11-mvp-web-frontend.zh.md)与 [Web UI 工具链](2026-12-11-web-ui-tooling.zh.md)取代。面向五年低维护周期，持续维护 `LazyTuiHub.UniversalUi`、三套第三方 Avalonia 主题适配层、自研响应式骨架以及跨设计人工视觉自查会带来不必要的长期维护成本，不如直接采用成熟浏览器引擎与 Adobe Spectrum 2 交付内嵌纯 Web 前端。被撤回的 Avalonia 实现（`LazyTuiHub.Desktop`、`LazyTuiHub.UniversalUi`、`LazyTuiHub.Sdk.Avalonia` 与组件图册）保留在 [Git 修订 `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f)。下文保留被否决方案的原记录。

## 采纳方向

完整 Avalonia UI PRD 取代此前桌面布局、设计切换、插件展示与视觉补偿的探索约定。Avalonia 仍是唯一产品 UI 基座。UniversalUi 维护通用控件**及四大布局骨架**，插件在插槽内维护业务内容、ViewModel 和操作。这是普通 Avalonia 组合，不恢复已撤回的 `UiPage`／SwiftUI 跨渲染器运行时。[原生评估](2026-12-07-mvp-native-ui-evaluation.zh.md)

组件仍是有用的迭代单元，其调用契约、默认行为与生命周期应可独立使用，完成组件不要求迁移无关插件页。但完整 PRD 交付还包括指定的 AppShell、Reader、Games 流程，组件完成不能替代整个交付范围。[框架可用性标准](2026-12-07-framework-usability.zh.md)同时适用于两者。

## 设计生命周期与归属

选定基座为 Avalonia 12.1.6、FluentAvaloniaUI 3.1.0、Devolutions.AvaloniaTheme.MacOS 2026.11.5 和 CCSWE.Avalonia.Material 12.2.1。第三方主题 API 只在 `LazyTuiHub.UniversalUi` 内部使用。主题适配维护字体／CJK 回退、语义颜色、有许可来源的图标和缺失控件状态；组件／骨架维护各设计的组合与行为。业务 `Gui/`、连接和设置视图不包含设计分支、控件皮肤或视觉补偿。

应用启动时解析并安装一套设计。Automatic 在 macOS 选择 MacOS，在 Android 选择 Material，其余选择 Fluent；显式选择独立于宿主。保存另一设计时显示“重启后生效”。移除运行期主题卸载和为切换设计而替换窗口的机制，`RequestedThemeVariant` 与减弱动效仍即时变化。由此不再需要跨设计热切换保留页面／模态状态，但不能推导任意主题替换已安全。

视觉设计、宿主集成与运行支持分别处理。在 macOS 选择 Fluent，可以同时采用 Fluent 动作排列与 macOS 取消／修饰键习惯。肯定动作槽、破坏后果、视觉强调、初始焦点和 Enter 默认是不同概念；对话框顺序不是工具栏或页面动作的全局排序规则。真实 OS 服务维护菜单、IME、剪贴板、文件选择和外链。

## 框架与应用职责

| 维护方 | 采纳职责 |
| --- | --- |
| UniversalUi | 三层控件库：自适应布局／行为骨架（`AppShellScaffold`、`WorkspaceScaffold`、带 `BodyLayout` 的 `PageScaffold`、`DrawerFormScaffold`、`NavigationList`/`NavigationSection`、无底色自适应 `CommandBar`）；克制的原子组件（`ActionButton`、`Confirmation`、`Field`、`SearchField`、`TokenField`、`Card`、`InteractiveCard`、`ListTile`、`Badge`、`ExpansionTile`、`SegmentedSelector`、`RemoteImage` 及反馈组件）；以及不暴露第三方主题 API 的 `UniversalTheme` + `DesignContent` 自定义组件兜底层。不依赖工作区或业务模型。 |
| Sdk.Avalonia | 本地／远程共用的模块描述符、可选设置分区注册、ViewModel／集合辅助（`CollectionSync`）及宿主服务契约。 |
| Desktop | 先窗口后工作区的启动、连接／认证、工作区会话、统一设置、全局命令面板、平台服务和已跟踪任务停机。 |
| 业务插件 | 模块子导航、数据投影、小型 ViewModel、类型化操作及插槽中的业务表单。 |

框架维护 600／840／1200 DIP 窗口分类、符合各设计系统习惯的导航层级与超宽版心策略。Fluent（`Left → LeftCompact → LeftMinimal`）与 MacOS（`≥ 840` 内联／`< 840` 覆盖）将当前 `WorkspaceScaffold.SubNavigation` 融合到选中一级入口下的单一可折叠侧栏中；Material 保留固定 Navigation Rail（`≥ 600`）／底部导航栏（`< 600`），由 `WorkspaceScaffold` 按自身宽度管理子导航分栏。骨架维护折叠按钮落点（含无 `PageScaffold` 时的兜底导航条）、双向抽屉／分栏／分组动效与 `UniversalPageTransition` 视图切换（均遵守 `UniversalMotion.Reduced`）、忙碌防误关、键盘约束和有用的焦点回归。业务视图选择意图、绑定状态，不在缩放事件中改写 Grid 行列。保留选中项和有效草稿，不为亚像素滚动恢复堆叠状态机制。

AppShell 固定维护连接／认证和设置，主导航全部来自已激活且有权限的插件。Workflows、Plugins、Operations 收入设置，Cmd/Ctrl+K 保留操作面板入口。插件设置注册可选。模块实例属于工作区会话，在切换工作区／退出登录时释放，不跨替换窗口搬运。

本地桌面未指定数据库或端点时进入连接选择。本地构建不暗自打开用户目录数据库，工作区由参数、环境设置或文件选择明确决定；CI 发行包保留既有默认例外，CLI／服务器要求不变。网络中断保留已加载内容并提示重连，认证过期进入登录流程。

已实现的只读 `InspectSession` 为启动、账户设置和重连提供 Bearer 会话的用户名、有效账户、到期时间、归属及 URI 显式授权，响应不含凭据。模块与设置声明通过 `RequiredReadResource`，使用本地验权或远程摘要判断入口可见性，服务端操作仍逐次验权。重连检查会话，不重复结果未知的写操作。[账户与传输契约](2026-11-19-mvp-account-identity.zh.md)

## 业务交付

Reader 使用来源／未读／今天导航、来源计数、全文检索和游标续载。明确改变已读状态，不因键盘选择而消耗未读。新建订阅、首次抓取、重命名、退订分别维护操作状态，退订保留已收集文章。AngleSharp 将清洗后的 HTML 投影为原生阅读块，不执行 JavaScript、外部样式或主动嵌入文档；链接经过平台服务，图片共用 `RemoteImage`。

Games 提供范围／来源导航、海报／列表、检查器及六个独立抽屉：新增、账户连接、扫描、匹配、编辑、迁移。所有海报保持 2:3 封面、固定标题／辅助信息槽及同行对齐，缺图和长标题也不例外。共享交互控件维护焦点／选择外观，字段来源、失败草稿和锁定的迁移目标应可理解。目录／密钥诊断可注册设置分区，日常来源操作留在 Games；启动可执行文件和实时进程计时不在本轮范围。

游戏库刷新更新全局数据和来源计数，再按当前导航与选择读取书架和详情。刷新与用户操作共用同一套结果判定。每个显示区域只接收最近一次有效查询的结果或错误。切换来源或关闭检查器后，旧查询不能重新打开详情。

## 编写与补偿

使用 CommunityToolkit.Mvvm 属性／命令生成器及明确的派生通知。服务注入 ViewModel，View 无参构造并通过编译式类型化数据模板组合。替换全属性广播、事件重入布尔锁、命令式参数表单和对应 AVLN3001 抑制。Humanizer 与 Avalonia 转换器处理常规展示投影，共享图片加载替代各插件 HTTP／位图缓存。

[修订 `622bc9f` 的 Universal UI 指南](https://github.com/tuihub/lazytuihub/blob/622bc9f/docs/development/universal-ui.zh.md)维护 Token 词汇、骨架职责和约定的视图／模型体积边界。业务视图使用语义文字／颜色／图标资源及封闭间距栅格。焦点不可达、禁用态或文本可读性缺陷在负责的主题／组件层修复，不为仿另一渲染器增加光学偏移、页面私有皮肤或像素噪声门禁。

## 退役实现与证据

清理废弃原生／DSL 产品残骸、Desktop 重复主题字典、`ReplaceWindow`／运行期 `ReplaceTheme`、手工导航搬运、`RemotePage`、`AdaptivePane`、旧全量广播 `PageModel`、巨石 Reader／Games 视图及私有游戏图片缓存。与业务名称耦合的 `review:desktop` 像素流程一并退役；有意义的产品行为测试保留，独立原生与框架样板仍作可选参考。

此前已退役并保留在 Git 历史中的 A/B 原型在 macOS Headless 验证了部分搜索、输入、命令与模态行为；真实 macOS 后端另行观察了 owner／焦点行为，并明确 OS 输入及辅助技术的限度。最初用设计名选择宿主快捷键，后续通过独立宿主政策用例校正解释。这些结果只属于记录的版本与路径，不认证新的产品。

该原型还复现了 Material 确认后切换设计的 transition 异常，先卸载旧页面也未修复；较早一次同窗组合成功只覆盖自己的路径。另一次指针确认拆卸问题通过库的公开按钮主题修复，没有禁用动画。这些观察用于判断生命周期，冷启动设计不会把旧失败改写为热切换通过。

waiter 提供组件／骨架分工参考，不提供全局主动作顺序。其已提交对话框曾向两设计传入整理顺序，后续 Fluent 路径虽计算顺序却渲染原动作。工具栏 primary／secondary 指直接／溢出分组；本地未提交 macOS 分支不作为已发布基线。[已提交对话框](https://github.com/tuihub/waiter/blob/e08d05ae47b54ae7c1c1137aee128f7c7ce03ecc/packages/universal_ui/lib/src/dialog.dart) · [较早排序](https://github.com/tuihub/waiter/blob/d516ad0d3630954760629a5a4609acc9bde6e49a/lib/view/universal/dialog.dart)

## 验证边界

[桌面指南](../../docs/development/desktop-mvp.zh.md)说明采纳的流程，[自查指南](../../docs/development/desktop-ui-review.zh.md)定义组件和完整产品验收。分别冷启动各设计，审阅明暗、减弱动效和 390／720／1024／1280 DIP 布局，再验证连接／设置、Reader 和 Games 流程，保留现有仓库检查。此前原型计数、成功构建或呈现 smoke 都不构成本 PRD 完成声明；运行新实现时记录实际结果及剩余缺口。

独立的[修订 `622bc9f` 组件图册](https://github.com/tuihub/lazytuihub/blob/622bc9f/.agents/prototypes/universal-ui-gallery/README.zh.md)通过 `mise -E development run gallery:ui` 提供交互示例，涵盖 `NavigationList`、`Badge`、`PageScaffold.BodyLayout`、自适应 `CommandBar` 及 `UniversalTheme`／`DesignContent` 兜底容器。原图册的无头验证驱动和静态正则门禁已退役。`mise run test` 在三套设计下验证输入辅助说明、`UniversalTheme`、惰性 `DesignContent`、Material `Badge` 胶囊样式、`CommandBar` 自适应溢出、跨宽度一／二级导航协同（含融合侧栏 `DataContext` 继承、常规与减弱动效下的内联折叠及兜底开关按钮）、`NavigationList` 跨分组单选与 `CollectionSync.Reconcile`、`PageScaffold.BodyLayout` 以及 Material 指针确认后宿主继续绘制。`mise -E development run test:desktop` 运行连接、设置、Reader 和 Games 操作流程，截图写入 `.local/desktop/`。各流程按实际运行的设计、明暗和窗口宽度记录覆盖范围。原生输入法组合输入、读屏播报和桌面合成仍需实机验证。
