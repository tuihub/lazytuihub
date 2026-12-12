---
status: proposed
category: architecture
---
# UI components and the withdrawn renderer-neutral Gallery

English | [中文](2026-12-01-mvp-ui-components.zh.md)

## Current component boundary

The [MVP Web frontend decision](2026-12-11-mvp-web-frontend.en.md) replaces the rejected [Avalonia `UniversalUi` proposal](2026-12-08-mvp-avalonia-universal-ui.en.md). Instead of maintaining a project-owned cross-platform widget library or component gallery, the Host Web Shell and official bundled Web plugins build directly on **Adobe Spectrum 2 (`@react-spectrum/s2`)** (Apache-2.0 components and compile-time style macros, with proprietary `Adobe Clean` fonts stripped in favor of system/open-source font stacks).

Plugin UI integration uses the framework-agnostic native DOM `mount(container, context)` contract defined in [plugin-contract.d.ts](../../.agents/web/plugin-contract.d.ts). Each plugin ships a self-contained ESM bundle (`LazyTuiHub.WebUi/*`), keeps its own component library and React/state lifecycle isolated inside its mount container, and interacts with the host strictly through `PluginMountContext` (`api`, `storage`, `navigation`, `shortcuts`, `events`, `theme`, `browseDirectory`, `setPageBadge`, `notify`). The retired `LazyTuiHub.UniversalUi` library and `gallery:ui` prototype remain preserved at [Git revision `622bc9f`](https://github.com/tuihub/lazytuihub/tree/622bc9f). [Web UI tooling](2026-12-11-web-ui-tooling.en.md) · [Framework usability](2026-12-07-framework-usability.en.md)

## Withdrawn experiment

The renderer-neutral Universal component/session layer, native macOS renderer and former Universal Gallery are not supported plugin contracts. They separated C# declarations from SwiftUI/AppKit controls using region builders, stable identities and observable bindings. Corrected live text, result changes, input identity and focus worked, and the later Gallery run completed. Maintaining mounting, native ownership, observation and platform-specific semantics across that abstraction remained unsuitable for the ordinary plugin-author boundary. [Native evaluation](2026-12-07-mvp-native-ui-evaluation.en.md)

[Git preserves the former Gallery](https://github.com/tuihub/lazytuihub/tree/a08a4e4c22221c6198e9d0edef30feed140850e9/plugins/LazyTuiHub.Plugin.TuiHub.UiGallery). Its `demo:gallery`, `test:gallery` and component-coverage gate retired with that contract. Neither the rejected Avalonia library (`622bc9f`) nor the current Web frontend restores the old vocabulary to preserve an inventory.

The [native design plates](2026-11-30-mvp-macos-desktop-design.en.md) and independent [design specimens](../prototypes/design-baselines/README.en.md) remain references with their recorded scope. They do not certify current components. Use the [UI review guide](../../docs/development/desktop-ui-review.en.md) for the selected implementation and actual evidence.
