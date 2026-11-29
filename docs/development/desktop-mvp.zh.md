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

- **Reader** 按来源和阅读状态筛选已保存的文章，打开正文可选取文字或标记已读。**Load More** 获取下一页。装有 RSS 数据源时，**Add Subscription** 接收订阅地址和可选标题。选择来源后可用 **Fetch Articles** 抓取文章。
- **Games** 同时展示本地安装和在线游戏库，可按可用状态筛选，按标题、最近游玩或游玩时长排序。选中游戏可查看来源、安装位置和元数据。有权限的账户可添加游戏或修改标题。平台账户等操作通过 **Operations** 调用。当前 Games 专用页面使用本地工作区。
- **Operations** 展示与 CLI 相同的能力目录。选择操作后可查看参数并执行。搜索作用于当前页面已加载的条目。Command-F 聚焦搜索框，Command-R 刷新。

## 编写插件页面

在插件的 `ClientGui` 入口通过 `AddWorkspace<T>` 注册页面。`IWorkspacePage` 提供带稳定标识的条目、可用操作和筛选项，读取详情并调用业务操作。实现放在插件的 `Gui/` 目录。宿主提供页面。Universal 会话按条目标识维护选择集，离开页面时取消请求，决定提交表单后是否将焦点交回列表。SwiftUI 管理表单、文本编辑和键盘焦点。具体功能需要 AppKit 时局部接入，例如通过 NSViewRepresentable 嵌入插件提供的 NSView。条目调整位置或更新进度时沿用原标识。批量操作接收触发时选中的条目，部分成功时可返回需要重新选中的条目。第三方插件也可提供自己的原生视图。[SDK 契约](../../src/LazyTuiHub.Sdk/Ui/) · [macOS 渲染器](../../src/LazyTuiHub.Desktop.Mac/)

操作可能永久删除数据时，通过能力或页面操作的 `DataLossNotice` 写清会丢失哪些数据。表单同时展示说明和输入项，用户明确选择后才执行。

## 验收

在有图形会话的 Mac 上运行 `mise -E development run test:appkit`。开发驱动编译产品和测试插件，以临时工作区打开产品窗口，操作原生登录、退出和表单，抓取 RSS 并标记已读，验证游戏落库、异步选择和插件自定义视图。每次结果独立写入 `.local/appkit-review/`。[桌面 UI 自查指南](desktop-ui-review.zh.md)列出了原生窗口和此前渲染器各自适用的检查。
