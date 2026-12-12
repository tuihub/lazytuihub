---
status: archived
superseded_by:
  - 2026-12-12-web-ui-tooling.en.md
category: repository
---
# Web UI toolchain and Avalonia product retirement

English | [中文](2026-12-11-web-ui-tooling.zh.md)

This Note is the complete successor to [native UI tooling retirement](2026-12-07-native-ui-tooling-retirement.en.md), which itself superseded [Swift source checks](2026-11-29-swift-lint.en.md). The [MVP Web frontend decision](2026-12-11-mvp-web-frontend.en.md) replaces the withdrawn [Avalonia desktop UI](2026-12-08-mvp-avalonia-universal-ui.en.md) with an embedded pure Web frontend delivered inside the existing host and plugin `.dll` binaries. Repository tooling follows the product source that remains and adds unified linting, type checking, bundling, asset embedding, and CodeQL coverage for the Web frontend.

## Pure Web frontend toolchain

| Responsibility | Current implementation |
| --- | --- |
| Workspace layout | Root [pnpm-workspace.yaml](../../pnpm-workspace.yaml) manages `src/LazyTuiHub.Web/web` and `plugins/*/web`. Each `web/` directory holds only a lean `package.json` and `src/` (plus `index.html` for the host shell), without per-plugin Vite, TypeScript, or linter configs. Build output (`**/web/dist/`, `**/.vite/`) stays Git-ignored. |
| Centralized Web tooling | [.agents/web/](../../.agents/web/) centralizes [tsconfig.base.json](../../.agents/web/tsconfig.base.json), the type-only [plugin contract](../../.agents/web/plugin-contract.d.ts) (`@lazytuihub/plugin-contract`), [vite.shared.mjs](../../.agents/web/vite.shared.mjs), [vite.host.mjs](../../.agents/web/vite.host.mjs), [vite.plugin.mjs](../../.agents/web/vite.plugin.mjs), and [build-web.mjs](../../.agents/web/build-web.mjs), paired with root [tsconfig.json](../../tsconfig.json). |
| Bundling and font hygiene | Vite 8 builds the host SPA and self-contained plugin ESM bundles (`dist/index.js` + `dist/style.css`) using React 19 (`babel-plugin-react-compiler` via `@rolldown/plugin-babel` and `@vitejs/plugin-react` `reactCompilerPreset()`), `@react-spectrum/s2` (`unplugin-parcel-macros`, `@react-aria/optimize-locales-plugin`, `lightningcss`), and `stripAdobeFontsPlugin()` in [vite.shared.mjs](../../.agents/web/vite.shared.mjs). Stripping Spectrum's built-in font loader ensures zero proprietary Adobe Clean files are bundled and zero runtime requests are sent to `use.typekit.net`; stylesheets apply system and open-source font stacks. |
| Linting, formatting, and type checks | Single-binary Biome ([biome.json](../../biome.json)) and `tsc --noEmit` run under `check:web` (which depends on `check:files` and `build:web`) and `format:web` in [mise.toml](../../mise.toml) and [the shared check definitions](../mise-checks.toml). `check:code` includes `check:web` alongside C# analyzers, formatting, and duplication; `format:code` formats both Web and C# source. |
| Single-DLL resource embedding | [LazyTuiHub.Web.csproj](../../src/LazyTuiHub.Web/LazyTuiHub.Web.csproj) embeds `web/dist/**/*` as `EmbeddedResource` entries under `LazyTuiHub.WebShell/*`, and [LazyTuiHub.Sdk.targets](../../src/LazyTuiHub.Sdk/build/LazyTuiHub.Sdk.targets) embeds plugin `web/dist/**/*` under `LazyTuiHub.WebUi/*` while declaring `webEntry` in `plugin.json`. |
| Asset-requirement boundary | Plain `dotnet build` succeeds without pre-built `web/dist/` so backend-only inner loops and CodeQL C# extraction require no Node bundle step. `mise run build`, `check:analyzers`, and `mise -E production run release` run `build:web` first and enforce `-p:RequireWebAssets=true` (`_IsPublishing=true` also validates required Web outputs). |
| Security analysis | [.github/codeql/config.yml](../../.github/codeql/config.yml) scans `.agents/scripts`, `.agents/web`, `.github/workflows`, `src/LazyTuiHub.Web/web/src`, and `plugins` for `javascript-typescript` and `actions`, while excluding `**/dist/**`, `**/node_modules/**`, and `**/Generated/**`. |

## Retired Avalonia product frontend

With the shift to embedded Web UI, the Avalonia product projects and tasks are retired: `LazyTuiHub.Desktop`, `LazyTuiHub.UniversalUi`, `LazyTuiHub.Sdk.Avalonia`, `.agents/prototypes/universal-ui-gallery/`, `run:desktop`, `test:desktop`, `gallery:ui`, and the Avalonia-only macOS `.app` / `Info.plist` wrapper in [release.mjs](../scripts/release.mjs). Release builds produce uniform `host/` and `cli/` directories for Windows, Linux, and macOS under the unchanged [.NET delivery policy](2026-11-24-dotnet-delivery.en.md).

The withdrawn Avalonia product implementation remains preserved at [Git revision `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f). Independent comparison specimens in `.agents/prototypes/ui-comparison/` and `.agents/prototypes/design-baselines/` remain optional historical references outside the product solution and default CI.

Use the [Web workspace guide](../../docs/development/desktop-mvp.en.md) for current development commands and the [UI verification guide](../../docs/development/desktop-ui-review.en.md) for browser and product-journey review. Retiring the Avalonia toolchain does not by itself declare every Web workflow or browser environment verified.

## Inherited coverage of retired product Swift tooling

This successor retains complete coverage of every retired Swift tooling obligation inherited from [Swift source checks](2026-11-29-swift-lint.en.md) through [native UI tooling retirement](2026-12-07-native-ui-tooling-retirement.en.md):

| Previous Swift responsibility | Continuing disposition |
| --- | --- |
| Discover handwritten Swift in product, plugins, and tests (excluding `*.generated.swift` and prototypes); apply four-space / 120-column `swift-format` | Product Swift discovery, formatter configuration, and `format:swift` remain retired. `format:code` covers the active product languages (C# and Web). Independent native visual specimens remain outside product style checks. |
| Build separate Swift 6 workspace and review targets in fresh DerivedData; fail handwritten-source warnings even when Xcode reports success | Both product targets, native compilation, and structured-result inspection remain removed. The observed Xcode 27.2 main-actor warning behavior remains historical evidence, not a requirement on current builds. |
| SwiftLint ownership/task/condition checks, product forced-operation rules (casts, tries, unwraps), function line/complexity limits (100 / 30), and test exceptions | SwiftLint installation, root/test configurations, and `check:swift` remain retired with their source targets. Do not translate Swift-specific limits into new C# or TypeScript restrictions. |
| Product Swift duplication checks on every platform at 150 tokens | Existing product C# duplication checks continue on every platform without product Swift in scope; retained development specimens remain experiments. |
| C ABI review; live callback delegates, borrowed UTF-8 arguments, and retained `NSView` transfer into ARC | The product ABI, native-view contract, binding project, and `review:swift-memory` remain removed. Those ownership rules describe the withdrawn implementation; any future native interop must define ownership for its actual boundary. |
| Run native CI only when the runner provides `.xcode-version`, otherwise report the missing version; keep cross-platform duplication checks | Native product CI, `.xcode-version`, `setup:macos`, product Swift/macOS workload setup, and corresponding project diagnostics remain removed. Ordinary build, test, lint, duplication, and CodeQL responsibilities continue. Independent native visual specimens still need Xcode command-line tools and their own supported macOS runtime only when explicitly invoked, imposing no repository-wide Xcode pin or native product gate. |

Archived Notes retain their frozen bodies unchanged. Their historical source links describe the repository at that decision rather than current commands or files. Retiring the Swift and Avalonia toolchains reflects removal of their product implementations and does not imply the old checks proved memory safety, native correctness, or parity.

## Historical references and archived-link rule

The [Swift task implementation](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.agents/scripts/swift.mjs), [SwiftLint rules](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swiftlint.yml), and [format configuration](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swift-format) remain preserved at fixed revision `b8006f2529321028f0ddd9ec98848aa2b3388255`, alongside the associated test exceptions and native source in Git. The withdrawn Avalonia desktop, `UniversalUi`, and `Sdk.Avalonia` sources remain preserved at [Git revision `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f).

A completely archived Note may continue referencing removed implementation files without rewriting its frozen body. Markdown validation ([remark-note-links.mjs](../scripts/remark-note-links.mjs)) treats only missing relative non-Markdown source/configuration links in `archived` Notes as historical. Images, Markdown/Note links, and existing targets retain normal validation, including anchors. `superseded` Notes receive no exception because their uncovered content remains effective. This narrowly scoped rule preserves historical evidence without keeping dummy source files or requiring CI to reconstruct local history.
