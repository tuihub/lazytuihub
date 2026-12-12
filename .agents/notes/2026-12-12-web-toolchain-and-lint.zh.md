---
status: implemented
category: repository
---
# Web 工具链、仓库静态检查与已退役 UI 工具链

[English](2026-12-12-web-toolchain-and-lint.en.md) | 中文

本 Note 完整接续 [Web UI 工具链、仓库静态检查与已退役 UI 工具链](2026-12-12-web-ui-tooling.zh.md)，继续承接 [Web UI 工具链与 Avalonia 产品端退役](2026-12-11-web-ui-tooling.zh.md)、[退役产品原生 UI 工具链](2026-12-07-native-ui-tooling-retirement.zh.md)与 [Swift 源码检查](2026-11-29-swift-lint.zh.md)的全部覆盖范围。[MVP Web 前端架构决策](2026-12-11-mvp-web-frontend.zh.md)用内嵌于现有宿主和插件 `.dll` 中的纯 Web 前端取代已撤回的 [Avalonia 桌面 UI](2026-12-08-mvp-avalonia-universal-ui.zh.md)。本约定统一记录 Web 前端打包、仓库 JavaScript／TypeScript 静态检查与格式化、资源嵌入、测试依赖、CodeQL 覆盖、历史对照原型与辅助脚本移除，以及冻结 Note 的历史链接校验规则。

## 纯 Web 前端与仓库 JavaScript 工具链

| 责任范围 | 现行实现 |
| --- | --- |
| 工作区组织 | 根目录 [pnpm-workspace.yaml](../../pnpm-workspace.yaml) 管理 `src/LazyTuiHub.Web/web` 与 `plugins/*/web`。每个 `web/` 目录仅保留精简的 `package.json` 和 `src/`（宿主另含 `index.html`），不为各插件重复放置 Vite、TypeScript 或 lint 配置。构建产物（`**/web/dist/`、`**/.vite/`）保持 Git 忽略。 |
| 集中式 Web 与构建工具链 | [.agents/web/](../../.agents/web/) 集中维护 [tsconfig.base.json](../../.agents/web/tsconfig.base.json)、仅含类型的[插件契约](../../.agents/web/plugin-contract.d.ts)（`@lazytuihub/plugin-contract`）、[vite.shared.mjs](../../.agents/web/vite.shared.mjs)、[vite.host.mjs](../../.agents/web/vite.host.mjs)、[vite.plugin.mjs](../../.agents/web/vite.plugin.mjs) 与 [build-web.mjs](../../.agents/web/build-web.mjs)，配合根目录 [tsconfig.json](../../tsconfig.json) 使用。宿主插件打包脚本归入 [.agents/scripts/bundle-plugins.mjs](../scripts/bundle-plugins.mjs)，与其他仓库自动化脚本统一存放。 |
| 打包与字体合规 | Vite 8 负责打包宿主 SPA 与独立自包含的插件 ESM 产物（`dist/index.js` + `dist/style.css`），采用 React 19（通过 `@rolldown/plugin-babel` 和 `@vitejs/plugin-react` 的 `reactCompilerPreset()` 接入 `babel-plugin-react-compiler`）、`@react-spectrum/s2`（`unplugin-parcel-macros`、`@react-aria/optimize-locales-plugin`、`lightningcss`），以及 [vite.shared.mjs](../../.agents/web/vite.shared.mjs) 中的 `stripAdobeFontsPlugin()`。剥离 Spectrum 内置字体加载逻辑确保不打包专有的 Adobe Clean 字体、运行期不向 `use.typekit.net` 发起请求，样式表使用系统与开源字体栈。 |
| 静态检查、格式化与类型校验 | 单二进制 Biome（[biome.json](../../biome.json)）统一覆盖 `.agents/web/**`、`.agents/scripts/**`、`.agents/tests/**` 以及全部 Web 包（`src/LazyTuiHub.Web/web/` 与 `plugins/*/web/`）。Biome 与 `tsc --noEmit` 挂入 [mise.toml](../../mise.toml) 和[共享检查定义](../mise-checks.toml)中的 `check:web`（依赖 `check:files` 与 `build:web`）及 `format:web`。`check:code` 在原有 C# 分析器、格式与重复检查之外纳入 `check:web`；`format:code` 同时格式化 Web／工具链文件与 C# 源码。 |
| 单 DLL 资源嵌入 | [LazyTuiHub.Web.csproj](../../src/LazyTuiHub.Web/LazyTuiHub.Web.csproj) 将宿主 `web/dist/**/*` 作为 `EmbeddedResource` 嵌入 `LazyTuiHub.WebShell/*`；[LazyTuiHub.Sdk.targets](../../src/LazyTuiHub.Sdk/build/LazyTuiHub.Sdk.targets) 将插件 `web/dist/**/*` 嵌入 `LazyTuiHub.WebUi/*`，并在 `plugin.json` 中生成 `webEntry`。 |
| 资源校验与测试边界 | 普通 `dotnet build` 在尚未生成 `web/dist/` 时仍可通过，保持纯后端开发内循环速度，并让 CodeQL C# 手动构建提取无需执行 Node 打包。`mise run build`、`check:analyzers` 与 `mise -E production run release` 均先执行 `build:web` 再启用 `-p:RequireWebAssets=true`（`_IsPublishing=true` 同样强制校验 Web 产物存在）。[mise.toml](../../mise.toml) 中的 `[tasks.test]` 依赖 `build:web`，直接运行 xUnit，不再套用计时包装脚本。 |
| 安全扫描 | [.github/codeql/config.yml](../../.github/codeql/config.yml) 将 `javascript-typescript` 与 `actions` 扫描范围覆盖 `.agents/scripts`、`.agents/web`、`.github/workflows`、`src/LazyTuiHub.Web/web/src` 和 `plugins`，并排除 `**/dist/**`、`**/node_modules/**` 与 `**/Generated/**`。 |

## 已退役的 Avalonia 前端、对照原型与辅助脚本

转向内嵌 Web UI 后，退役 Avalonia 产品项目与任务：`LazyTuiHub.Desktop`、`LazyTuiHub.UniversalUi`、`LazyTuiHub.Sdk.Avalonia`、`.agents/prototypes/universal-ui-gallery/`、`run:desktop`、`test:desktop`、`gallery:ui`，以及 [release.mjs](../scripts/release.mjs) 中仅服务 Avalonia 的 macOS `.app`／`Info.plist` 包装。发布任务按 [.NET 工具链与发布交付](2026-12-12-dotnet-toolchain-delivery.zh.md)，在 Windows、Linux 和 macOS 统一输出 `host/` 与 `cli/` 目录。

历史对照原型（`.agents/prototypes/ui-comparison/` 与 `.agents/prototypes/design-baselines/`）、`.agents/skills/apple-hig/` skill 及 `.agents/scripts/time-test.mjs` 测试计时包装脚本亦已连同其可选开发任务从工作树移除。被撤回的 Avalonia 产品实现保留在 [Git 修订 `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f)；已移除的对照原型、视觉设计基线、`apple-hig` skill 与测试计时辅助脚本保留在 [Git 修订 `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35)。

现行 Web 运行契约、开发流程与真实浏览器核对旅程见 [MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)。退役早期工具链与原型本身不代表全部 Web 流程或浏览器环境均已验证。

## 承接的退役产品 Swift 工具链覆盖

本后继完整保留由 [Swift 源码检查](2026-11-29-swift-lint.zh.md)经[退役产品原生 UI 工具链](2026-12-07-native-ui-tooling-retirement.zh.md)、[Web UI 工具链与 Avalonia 产品端退役](2026-12-11-web-ui-tooling.zh.md)及 [Web UI 工具链、仓库静态检查与已退役 UI 工具链](2026-12-12-web-ui-tooling.zh.md)传承的全部退役约定：

| 原 Swift 工具链责任 | 延续处理 |
| --- | --- |
| 在产品、插件和测试中发现手写 Swift（排除 `*.generated.swift` 与原型），按 4 空格、120 列执行 `swift-format` | 产品 Swift 发现逻辑、格式配置与 `format:swift` 继续保持退役。`format:code` 覆盖现行产品语言（C# 与 Web／工具链文件）；工作树不再保留原生视觉样板。 |
| 在全新 DerivedData 编译独立的 Swift 6 工作区与审查目标；即使 Xcode 返回成功也因手写源码警告失败 | 两个产品目标、原生编译步骤与结构化结果检查继续移除。观察到的 Xcode 27.2 主线程隔离警告行为保留为历史证据，不成为现行构建要求。 |
| SwiftLint 所有权／任务／条件检查、产品强制操作规则（强制转换、try、解包）、函数行数／复杂度限制（100／30）及测试例外 | SwiftLint 安装、根目录与测试配置及 `check:swift` 随源码目标保持退役；不把 Swift 专用限制转为新的 C# 或 TypeScript 限制。 |
| 各平台按 150 token 检查产品 Swift 重复 | 继续在各平台执行现有产品 C# 重复检查，输入范围不包含产品 Swift。 |
| C ABI 审查：委托存活、UTF-8 借用参数及 `NSView` 引用转交 ARC | 产品 ABI、原生视图契约、绑定项目及 `review:swift-memory` 继续移除。这些所有权约定仅描述被撤回实现；未来若接入原生互操作，按实际边界重新定义所有权。 |
| runner 提供 `.xcode-version` 指定版本时运行原生 CI，否则报告缺失版本；保留跨平台重复检查 | 原生产品 CI、`.xcode-version`、`setup:macos`、产品 Swift／macOS 工作负载安装及对应项目诊断继续移除。常规构建、测试、lint、重复检查与 CodeQL 责任继续保留，不设仓库级 Xcode 版本固定或原生产品门禁。 |

已归档与已否决 Note 保持冻结正文不变。其中的历史链接描述决策当时的仓库状态，不代表现行命令或文件。退役 Swift 与 Avalonia 工具链反映对应产品实现已移除，不将旧检查解释为内存安全、原生正确性或行为等价的证明。

## 历史引用与历史链接规则

固定修订 `b8006f2529321028f0ddd9ec98848aa2b3388255` 继续保留 [Swift 任务实现](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.agents/scripts/swift.mjs)、[SwiftLint 规则](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swiftlint.yml) 与[格式配置](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swift-format)，Git 同时保留对应测试例外与原生源码。被撤回的 Avalonia 桌面、`UniversalUi` 与 `Sdk.Avalonia` 源码保留在 [Git 修订 `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f)。已移除的对照原型（`.agents/prototypes/ui-comparison/` 与 `.agents/prototypes/design-baselines/`）、`.agents/skills/apple-hig/` 及 `.agents/scripts/time-test.mjs` 保留在 [Git 修订 `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35)。

冻结的 `archived` 与 `rejected` Note 可以继续引用 `.agents/notes/` 之外已移除的文件，无需改写冻结正文。Markdown 检查（[remark-note-links.mjs](../scripts/remark-note-links.mjs)）仅将 `archived` 与 `rejected` Note 中解析到 `.agents/notes/` 之外且已不存在的相对非 Note、非图片链接按历史引用处理。指向 `.agents/notes/` 内部（包括 `.agents/notes/*.md`）的链接、图片、仍然存在的目标（包括锚点），以及 `proposed`、`implemented`、`superseded` 文件中的全部链接均保持严格检查。`superseded` Note 仍有未覆盖的生效内容，不享受此例外。这项定向处理保留历史证据，无需保留虚假文件，也不要求 CI 重建本地历史。
