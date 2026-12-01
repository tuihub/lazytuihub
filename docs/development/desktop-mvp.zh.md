# macOS 桌面 MVP

[English](desktop-mvp.en.md) | 中文

## 启动

```sh
mise doctor project
mise run run:desktop
mise run run:desktop -- --database /absolute/path/to/workspace.db
mise run run:desktop -- --endpoint https://SERVER
```

后三条命令任选其一。mise 任务会显式传入仓库 `.local/workspace/` 下的数据库路径。本地模式与 CLI 共用插件、SQLite 工作区和数据保护密钥，窗口与应用服务在同一进程运行。远程模式连接指定的 HTTPS 服务，按连接能力提供页面和操作。工作区启用身份验证时，先登录再进入业务页面。

运行 `mise -E development run setup:macos` 安装与项目 SDK 配套的 macOS 工作负载。安装 `.xcode-version` 指定的 Xcode。多套 Xcode 并存时，可在 `mise.local.toml` 设置 `DEVELOPER_DIR`。macOS 上的项目诊断和原生构建都会核对当前选中的 Xcode，构建采用它随附的 macOS SDK。原生桌面的最低部署目标为 macOS 15。SwiftUI 提供窗口、导航、工具栏、搜索和表单，控件外观由运行系统和所链接的 SDK 决定。Windows 及其他桌面渲染器待重构。[发布指南](release.zh.md)

## 使用工作区

- **Reader** 默认显示未读文章。侧栏可切换到今天、全部文章或某个订阅源。添加订阅后自动抓取，失败后可选中已保存的订阅源重试。按 Command-F 可跨页搜索已存文章的标题和正文，在 Actions → Search Scope 中切换搜索范围。接近列表尾部时自动加载下一页。标为已读后，当前正文仍保留在阅读区。
- **Games** 用封面网格或可排序的表格展示本地工作区的已安装游戏和在线游戏。检查器展示安装记录、账户库存、关联目录和手工覆盖的字段。可在这里编辑元数据、识别游戏或单独调整一条记录的归属。窄窗口中，从游戏架进入详情，再用返回按钮回到原卡片。
- **设置**包含工作区账户、插件提供的数据源设置，以及当前账户可用的插件和存储管理选项。在 Sources 中连接平台账户或选择本地扫描目录。插件启停在重启后生效。
- **Tools → Run Operation**（Command-K）可检索和调用 CLI 共用的操作。**Tools → Diagnostics** 在独立窗口中打开诊断。主窗口保留原来的选中项。Command-W 关闭窗口，点击 Dock 图标可重新打开工作区。Command-Q 等待任务收尾并停止本地宿主。

## 编写插件页面

在插件的 `ClientGui` 入口通过 `AddWorkspace<T>` 注册页面。`IWorkspacePage` 提供带稳定标识的条目、可用操作和筛选项，读取详情并调用业务操作。实现放在插件的 `Gui/` 目录。宿主提供页面。Universal 会话按条目标识维护选择集，离开页面时取消请求，决定提交表单后是否将焦点交回列表。SwiftUI 管理表单、文本编辑和键盘焦点。具体功能需要 AppKit 时局部接入，例如通过 NSViewRepresentable 嵌入插件提供的 NSView。条目调整位置或更新进度时沿用原标识。批量操作接收触发时选中的条目，部分成功时可返回需要重新选中的条目。第三方插件也可提供自己的原生视图。[SDK 契约](../../src/LazyTuiHub.Sdk/Ui/) · [macOS 渲染器](../../src/LazyTuiHub.Desktop.Mac/)

操作可能永久删除数据时，通过能力或页面操作的 `DataLossNotice` 写清会丢失哪些数据。表单同时展示说明和输入项，用户明确选择后才执行。

## 验收通用组件

在 macOS 上运行 `mise -E development run demo:gallery`。从侧栏直接打开 **Layout → Grid**，比较 640 与 320 pt 的排布。工具栏支持按契约名（如 **UiBreadcrumbs**）和别名（如 **accordion**）搜索。**Navigation → Toolbar** 展示窗口命令，**Page templates → Game library** 可打开独立的游戏库窗口。展开预览下方的 **C# usage** 即可阅读或复制代码。

新增组件时，在 SDK 的 `Ui/Components/<用途>/` 声明公共接口，在 `WorkspaceUI/Components/<用途>/` 实现 macOS 渲染。将可编译的示例放入 Gallery 插件的 `Examples/`，在 `Catalogue` 登记。直接调用平台控件的组件也需提供示例。运行 `mise -E development run test:gallery` 可检查原生按钮、源码展开和独立示例窗口的交互。[组件库 Note](../../.agents/notes/2026-12-01-mvp-ui-components.zh.md)

## 验收

人工对照设计图时，在 Mac 上运行 `mise -E development run demo:desktop`。阅读器预置六篇文章，游戏库同时展示本地安装、离线 Steam 目录和模拟的 Bangumi 库存。选择 CLANNAD 可查看跨目录匹配、来源和个人修改。临时工作区位于 `.local/appkit-review/`。按 `⌘Q` 退出应用后，本地示例服务随之停止。

在有图形会话的 Mac 上运行 `mise -E development run test:appkit`。开发驱动编译产品和测试插件，以临时工作区打开产品窗口，操作原生登录、退出和表单，抓取 RSS 并标记已读，验证游戏落库、异步选择和插件自定义视图。驱动扫描 42 个本地游戏目录，从离线 Steam 快照关联示例元数据。每次运行的窗口截图保存在 `.local/appkit-review/run.*/`。可将空工作区、阅读器、游戏库、编辑面板、窄屏详情、别名搜索、来源设置和超宽窗口与[六张设计图](../../.agents/notes/2026-11-30-mvp-macos-desktop-design.zh.md)逐项对照。[桌面 UI 自查指南](desktop-ui-review.zh.md)列出了原生窗口和此前渲染器各自适用的检查。
