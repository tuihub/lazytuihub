# Universal UI Gallery

[English](README.en.md)

这份独立组件手册只使用 `LazyTuiHub.UniversalUi` 公共类型和标准 Avalonia 控件，不需要业务数据库、插件或产品宿主。

## 打开图库

```sh
mise -E development run gallery:ui
mise -E development run gallery:ui -- --design fluent --theme light --width 1280
mise -E development run gallery:ui -- --design macos --component workspace-scaffold
mise -E development run gallery:ui -- --design material --theme dark --width 390
```

默认选择 `Automatic`，由 `UniversalStyles.ResolveDesign` 按真实宿主系统解析。每个进程通过 `UniversalStyles.CreateTheme` 安装一套完整设计，比较其他设计时另开进程。Light / Dark / System、Reduce Motion 和四档宽度按钮即时更新当前窗口；系统辅助功能偏好仍参与正式库的实际减弱动效设置。

直接项目入口是 `.agents/prototypes/universal-ui-gallery/UniversalUiGallery.csproj`：

```sh
mise exec -- dotnet run --project .agents/prototypes/universal-ui-gallery/UniversalUiGallery.csproj -- --design fluent
```

`--list` 列出所有条目 ID，`--component <id>` 直接打开指定条目。`--width <DIP>` 设置初始窗口宽度；顶部提供 `390 Compact`、`720 Medium`、`1024 Expanded`、`1280 Large` 四档按钮。`--reduced-motion` 设置初始用户偏好。

## 浏览完整目录

导航按 **Tokens & Typography**、**Layout Scaffolds**、**Actions & Dialogs**、**Inputs & Forms**、**Lists & Cards**、**Feedback & Empty States** 六组排列。类别页列出组内条目。图库自身直接使用 AppShellScaffold 和 PageScaffold，导航自适应交给正式骨架，不在图库监听尺寸重排布局。

每个条目展示已挂载的正式控件、相关启用/错误/忙碌或选择状态，以及标准值和命令绑定。四个骨架条目可操作导航、检查器、抽屉、校验与草稿保留；忙碌预览会在两秒后结束，避免查看状态时被锁在模态里。ActionButton 和 ActionMenuItem 通过真实 Confirmation 确认标准命令，图库不实现另一套目标捕获协议。RemoteImage 仅使用本应用生成的本地图像和一个故意缺失的本地资源。

**Source** 展示并可复制该示例实际编译的 AXAML 和 ViewModel 源文件。所有视图及 DataTemplate 均声明编译绑定类型；语义资源和字阶全部来自正式库，图库不复制第三方主题资产。

CommandBar 显式分组：primary 横向滚动，secondary 留在更多菜单。SegmentedSelector 在同一上下文选择范围或模式；单项动态禁用后的选择变化遵循标准 ListBox 行为。

## 复现 PRD 验收

```sh
mise -E development run test:gallery -- --design fluent
mise -E development run test:gallery -- --design macos
mise -E development run test:gallery -- --design material
```

每次调用在 Avalonia.Headless 中冷启动一套设计，创建真实 GalleryWindow，再通过实际主题选择器和尺寸按钮执行 Light / Dark × 390 / 720 / 1024 / 1280。驱动记录全部目录条目，并用鼠标/键盘操作有状态组件，检查明暗与宽度变化时的编辑框身份、清空/标签绑定、确认取消与目标捕获、实际更多菜单命令、骨架 Esc/焦点回归及忙碌保护、抽屉草稿、图片成功/失败和反馈。

默认产物写入 `.local/universal-ui-gallery/prd/<requested-design>/verification.json` 与 PNG。`--output <directory>` 指定其他运行目录；`--component <id>` 可缩小诊断范围。此开发任务不接默认检查或 CI。

报告记录真实 OS、Avalonia 和正式库构建、尺寸、缩放、输入结果、焦点控件身份和实际排版文本片段。无头证据与正常平台窗口审阅分别记录；通过或失败以实际报告为准。
