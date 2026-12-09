---
status: proposed
category: architecture
---
# UI components and the withdrawn renderer-neutral Gallery

English | [中文](2026-12-01-mvp-ui-components.zh.md)

## Current component boundary

The [current UI decision](2026-12-08-mvp-avalonia-universal-ui.en.md) assigns reusable controls and four responsive scaffolds to `LazyTuiHub.UniversalUi`. Plugins own business content, view models and typed actions and compose those scaffold slots through Avalonia bindings/templates. The SDK registers modules and optional settings sections; the desktop owns connection, unified settings and the workspace session. This replaces the earlier expectation that every plugin should own its responsive page machinery.

The independent `gallery:ui` is the current component handbook: real supported controls, variants, parameters, lifecycle and corresponding code. Component usability can be reviewed without implementing a business plugin. The full desktop PRD separately requires its business journeys. [Component guide](../../docs/development/universal-ui.en.md) · [Framework usability](2026-12-07-framework-usability.en.md)

## Withdrawn experiment

The renderer-neutral Universal component/session layer, native macOS renderer and former Universal Gallery are not supported plugin contracts. They separated C# declarations from SwiftUI/AppKit controls using region builders, stable identities and observable bindings. Corrected live text, result changes, input identity and focus worked, and the later Gallery run completed. Maintaining mounting, native ownership, observation and platform-specific semantics across that abstraction remained unsuitable for the ordinary plugin-author boundary. [Native evaluation](2026-12-07-mvp-native-ui-evaluation.en.md)

[Git preserves the former Gallery](https://github.com/tuihub/lazytuihub/tree/a08a4e4c22221c6198e9d0edef30feed140850e9/plugins/LazyTuiHub.Plugin.TuiHub.UiGallery). Its `demo:gallery`, `test:gallery` and component-coverage gate retired with that contract. The new Avalonia library does not restore the old vocabulary to preserve an inventory.

The [native design plates](2026-11-30-mvp-macos-desktop-design.en.md) and independent [design specimens](../prototypes/design-baselines/README.en.md) remain references with their recorded scope. They do not certify current components. Use the [UI review guide](../../docs/development/desktop-ui-review.en.md) for the selected implementation and actual evidence.
