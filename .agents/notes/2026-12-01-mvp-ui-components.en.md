---
status: proposed
category: architecture
---
# MVP UI components and the withdrawn Universal Gallery

English | [中文](2026-12-01-mvp-ui-components.zh.md)

## Current decision

Official GUI plugins compose C#/AXAML pages with Avalonia controls and register `AddDesktopPage<TPage>` through `LazyTuiHub.Sdk.Avalonia`, where `TPage : Avalonia.Controls.Control`. Plugins own their high-level page structure, state, actions and responsive priorities. The host mounts and caches pages and provides shared navigation, visual roles and its supported operation lifecycle. [Desktop guide](../../docs/development/desktop-mvp.en.md)

The renderer-neutral Universal component/session layer, native macOS renderer and Universal Gallery are withdrawn. They are not a second supported plugin contract. The [native UI evaluation](2026-12-07-mvp-native-ui-evaluation.en.md) records the observed failures, successful repairs and maintenance decision; the [framework usability standard](2026-12-07-framework-usability.en.md) applies to the replacement as well.

## What the experiment established

The experiment separated plugin-owned templates from reusable controls. Plugins declared actions, inputs, collections, layout, navigation and feedback in C#, while SwiftUI/AppKit implemented native controls. Shared sessions coordinated selection, requests and navigation. Region builders, stable component identities and observable native bindings attempted to let local state changes update a mounted region without replacing its input or focus.

Gallery supplied interactive component specimens, their C# examples and assembled reader/library/editor scenarios. Corrected live text binding, changed results, input identity and focus were exercised successfully, and the later Gallery review completed. That result established a working demonstration. It did not remove the need to maintain mounting, identity, ownership, observation, platform-specific focus and accessible roles across the public abstraction.

The [historical source at a08a4e4](https://github.com/tuihub/lazytuihub/tree/a08a4e4c22221c6198e9d0edef30feed140850e9/plugins/LazyTuiHub.Plugin.TuiHub.UiGallery) preserves the committed Gallery. Subsequent binding experiments are described by the execution evidence in the evaluation Note. The old `demo:gallery`, `test:gallery` and component-coverage gate retire with the contract they exercised.

## Reusable goals and remaining work

A useful component handbook remains a valid developer need: show real controls, state transitions, composition and the corresponding supported code. The former Gallery teaches a removed contract, so retaining it as current documentation would mislead Avalonia plugin authors. The real Articles and Games pages and independent [design-system specimens](../prototypes/design-baselines/README.en.md) remain available. They do not constitute a complete Avalonia component handbook.

Keep high-level business templates in their plugins. Reuse Avalonia's established controls, binding and styling model directly; shared application controls should earn their maintenance cost through real uses. Do not recreate a renderer-neutral vocabulary merely to preserve the former component inventory. Any later handbook or abstraction must meet consumer needs under the usability standard.

The [macOS design plates](2026-11-30-mvp-macos-desktop-design.en.md) preserve experience goals and native reference scenarios. They do not turn every SwiftUI/AppKit interaction into an implemented Avalonia promise. Validate the pages actually delivered through the [desktop review workflow](../../docs/development/desktop-ui-review.en.md).
