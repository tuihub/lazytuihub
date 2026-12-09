# Avalonia 桌面 MVP

[English](desktop-mvp.en.md) | 中文

桌面采用 Avalonia 与 [Universal UI](universal-ui.zh.md)。AppShell 维护工作区连接、认证和统一设置，已激活插件提供业务导航。[UI 决策](../../.agents/notes/2026-12-08-mvp-avalonia-universal-ui.zh.md)记录当前架构，[UI 自查](desktop-ui-review.zh.md)区分交付要求与实际验证。

## 启动与连接

```sh
mise run run:desktop
mise run run:desktop -- --database /path/to/workspace.db
mise run run:desktop -- --endpoint https://SERVER
```

默认开发任务不注入数据库路径，直接打开连接页。本地构建和本地 Release 包只在显式 `--database`、`database` 环境设置或文件选择后打开工作区，不暗自在用户应用数据目录创建数据库。只有 CI 发行包可使用平台用户目录默认值。CLI／服务器仍要求明确路径。[交付政策](../../.agents/notes/2026-11-24-dotnet-delivery.zh.md)

在连接页打开或新建本地数据库，或输入 HTTPS 服务器并登录。先启动窗口，再创建工作区宿主；切换工作区或退出登录时释放工作区会话、页面缓存和对应服务。本地单账户模式直接进入，启用访问控制的本地工作区与远程服务器使用正式认证流程。失败时保留目标地址和有用输入。网络中断保留已加载内容并提供重连，会话过期则要求重新认证。

CLI、服务器和本地桌面可以共用显式选择的数据库。相邻 `keys/` 保护分页令牌与提供方凭据，实验使用单独数据库。发行目录提供 `plugins/plugins.json`，`--plugin-directory` 可选择另一部署。本地桌面直接调用进程内服务，不启动回环 HTTP 监听；远程模式使用 HTTPS 客户端。

## 导航与设置

顶层业务导航来自已激活且有权限的插件模块声明。Reader 支持本地和远程工作区，当前 Games 模块仅本地。插件可用性、权限和远程支持通过同一描述符模型决定入口是否显示。没有可用业务模块时仍可进入设置，检查或启用插件。

固定入口为设置与命令面板。macOS 用 Cmd+K、其他宿主用 Ctrl+K 打开操作；Cmd/Ctrl+, 打开设置。macOS 菜单及侧栏快捷键遵循真实宿主，不随设计选择变化。

设置分为工作区／账户、外观、插件、存储／保留、工作流／操作以及可选插件分区。插件可以注册设置分区，但不必把高频业务动作迁出自身模块。Games 目录／密钥诊断放在设置，账户连接和目录扫描留在 Games。

插件设置分别展示保存的启用偏好、本次激活态和文件缺失状态。开关重启后生效，必需插件不能关闭。缺失或停用插件按插件／存储契约保留元数据与数据。存储清理展示操作的数据损失说明并明确确认。工作流展示定义、执行计划和不可执行原因；操作终端使用类型化参数模型和数据模板，支持取消／输出，写操作后通知相关模块刷新。它是开发工具，不承担登录页职责。

## 外观与布局

在设置中选择 Automatic、Fluent、MacOS 或 Material。Automatic 仅借宿主决定默认。修改设计后保存并显示“重启后生效”，当前进程保留已安装主题和窗口；System／Light／Dark 与 Reduce Motion 即时生效。外观读写错误保持可见，不静默丢弃偏好。

`--desktop-settings` 显式指定偏好文件。工作区相对配置和显式覆盖不等于打开数据库的权限；启动与连接流程负责定位，视图不自行引入开发路径或数据库默认值。

UniversalUi 维护 600／840／1200 DIP 窗口分类及四大骨架。宽工作区可并排显示来源导航、集合和检查器；窄工作区通过较少分栏、覆盖层和返回动作呈现。抽屉维护遮罩、键盘约束、忙碌时防误关及有用的焦点回归。插件绑定插槽与选择状态，不在代码后置中搬运控件。[组件指南](universal-ui.zh.md)说明视觉资源和编写约束。

## Reader

Reader 属于 Articles。RSS 经 `IArticleSources` 可选提供订阅管理；移除 RSS 后隐藏管理动作，已保存文章继续可读。

通过来源侧栏和 Unread、Today、All articles 分组导航，结合来源计数、已读范围和全文检索。文章行显示来源／时间、标题、清洗后的摘要和未读状态。游标续载追加结果，下一页失败可原地重试，不丢已加载内容。已读状态通过动作或快捷键明确改变，方向键浏览不会消耗未读；在未读视图更新状态时保留当前正文，直到用户切换或刷新。

新建和重命名订阅使用独立抽屉状态。新建后首次抓取；抓取失败保留已保存订阅，供后续重试。退订说明已收集文章仍保留。阅读区将 AngleSharp 解析的 HTML 投影为原生标题、段落、行内文本、引用、代码、列表、链接和图片，不执行 JavaScript、外部 CSS、表单或嵌入式主动文档。HTTP／HTTPS 外链经过平台服务，图片复用 `RemoteImage` 和占位。

查找、已读／未读、打开原文及详情返回快捷键需尊重编辑器焦点和输入法组合态。Reader ViewModel 维护查询、选择及操作，框架骨架维护响应式展示。

## Games

Games 汇总在线收藏、本地安装、来源资料和个人覆盖。通过 `mise run setup:datasets` 准备官方数据集，编译嵌入已选离线快照，不在构建时下载。[游戏库](../../.agents/notes/2026-11-23-mvp-games.zh.md) · [数据集准备](streaming-mvp.zh.md)

左栏提供 All games、Installed、Online、Needs match 和具体来源；Sources & folders 切换主画布，保留导航上下文。书架提供搜索、分类／提供方筛选、排序和海报／列表视图。海报保持 2:3 封面、固定两行标题槽及一行辅助信息，缺图和长标题也同行对齐。共享交互卡片维护选中、悬停与键盘焦点，网格支持方向键导航。

检查器展示安装、在线持有／游玩时长和字段来源。新增、账户连接、目录扫描、匹配、资料编辑、记录归属迁移分别使用独立抽屉 ViewModel。提交失败保留草稿；字段覆盖可恢复来源值，迁移锁定具体安装或收藏记录。订阅新闻后可跳转到可用的 Reader 模块。

使用配置好的提供方凭据与官方目录来源。Steam 可能需要宿主共享 Web API Key 或个人 Key；目录／密钥诊断说明缺失前提，不显示秘密。启动游戏可执行文件和实时进程计时不在本轮 UI 范围。

## 插件编写与生命周期

| 范围 | 维护方 |
| --- | --- |
| 主题资源、语义控件、响应式骨架、共享图像加载 | `LazyTuiHub.UniversalUi` |
| 模块／设置声明、ViewModel 支持及宿主服务契约 | `LazyTuiHub.Sdk.Avalonia` |
| 连接／会话生命周期、统一设置、平台服务和命令面板 | `LazyTuiHub.Desktop` |
| 业务子导航、数据投影、ViewModel 和类型化操作 | 对应插件的 `Gui/` 与前端层 |

通过 `AddDesktopPage` 注册模块，通过可选的 `AddDesktopSettingsSection` 注册设置分区。声明提供图标／顺序、远程支持和可选读资源要求。宿主在当前工作区会话内创建、缓存模块，结束会话时释放。服务端和 CLI 代码继续独立于 Avalonia。

View 使用无参构造、编译式绑定和多态数据模板。业务服务及 `RunDesktopOperation` 注入 ViewModel；导航、Toast、外链、剪贴板和文件选择使用宿主服务，不访问窗口或视觉树。关窗时取消并排空已跟踪工作，不阻塞 UI 线程；取消不回滚已提交变化。

## 验证交付

```sh
mise -E development run test:desktop
mise -E development run gallery:ui -- --design fluent
mise run check
```

按 [UI 自查指南](desktop-ui-review.zh.md)验证组件状态及连接／Reader／Games 流程，记录实际 OS、后端和设计。既往原型、图册 smoke 或成功构建不证明这些流程完成，也不证明原生一致性、Android 或旧版 Windows GUI 已支持。独立[框架对照](ui-comparison.zh.md)保留历史参考用途，不是另一套产品前端。
