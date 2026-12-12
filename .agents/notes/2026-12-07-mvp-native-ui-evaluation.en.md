---
status: proposed
category: architecture
---
# Native UI evaluation and return to Avalonia

English | [中文](2026-12-07-mvp-native-ui-evaluation.zh.md)

## Decision

*(Subsequent update: the Avalonia restoration recorded here and elaborated in the rejected [Avalonia Universal UI proposal](2026-12-08-mvp-avalonia-universal-ui.en.md) was later superseded by the [MVP embedded pure Web frontend](2026-12-11-mvp-web-frontend.en.md) and [Web UI tooling](2026-12-11-web-ui-tooling.en.md). The native-UI withdrawal evidence and framework-usability conclusions below remain valid.)*

At the time of this evaluation, Avalonia was restored as the product UI foundation while withdrawing the product SwiftUI/AppKit host, macOS binding project, renderer-neutral Universal component/session layer, and its Gallery. Their product-only toolchain and checks retired under [native UI tooling retirement](2026-12-07-native-ui-tooling-retirement.en.md) (now superseded by [Web UI tooling](2026-12-11-web-ui-tooling.en.md)). Keep independent official visual specimens and earlier framework comparisons where they remain useful. These are development references, not a second product frontend. [Web workspace guide](../../docs/development/desktop-mvp.en.md)

The MVP makes no compatibility promise for the discarded UI contracts. The decision concerns whether LazyTuiHub should maintain this abstraction as a public foundation. It does not claim that C# cannot interoperate with SwiftUI or that native controls cannot work.

## Observed evidence

The committed native desktop and Gallery are retained in Git through `a08a4e4`; the later binding and composition experiments also produced the evidence below. Times use Asia/Shanghai. [Selected execution excerpts](attachments/2026-12-07-native-ui/execution-excerpts.txt)

| Observation | Supported conclusion |
| --- | --- |
| The first search-region scene reached the page but displayed no input. Its initial nil value produced `EmptyView`, and the attached task did not complete the first mount. A real waiting view repaired that path. [Captured scene](attachments/2026-12-07-native-ui/search-region-mount.png) | This was a SwiftUI mounting/lifecycle fault, not a failed string getter or setter. |
| On December 3 around 02:00, three mount callbacks reported the same nonzero native object. Real editing, changed plugin results, input identity and focus passed. That run subsequently failed the four-column Grid check. | Shared C#/native text and local result rebuilding worked in this scenario. The later layout failure is not evidence of binding failure. |
| A later accessibility capture contained both `AXTextField Search items` with `gAm` and `AXUnknown Gamma`. | The value and result had changed. The wrong accessibility role required correction; it must not be counted as another binding failure. |
| On December 7 at 23:20, the process crashed with `EXC_BAD_ACCESS` in `objc_retain`, reached from `CompactToolbarSearch.ToolbarObserver.attach(_:)`. Review located the failure in toolbar rebuilding while the old search field and layout-constraint lifetimes crossed. | Native object and view lifetimes remained a separate integration responsibility even after text binding worked. The crash does not by itself establish a defect in SwiftUI or Avalonia. |
| The later December 7 Gallery run completed, including live text, result updates, input identity and focus. | The mechanism was repairable. A successful Gallery run does not settle its suitability as the ordinary third-party plugin contract. |

Stable component identity, re-declaration, closing and remounting regions, KVO subscriptions and retain/dispose ownership needed explicit lifecycle design. Some of that work arose during review rather than repeated observed crashes. There is no work-time breakdown, so this decision assigns no hours, cost ratio or failure frequency.

## Why the public foundation is rejected

A simple input-driven result region required reasoning across a C# declaration and builder, shared session state, native binding and observation, SwiftUI mounting, AppKit editing/focus, layout serialization and accessibility projection. Each layer could pass a narrow check while the assembled behavior still failed elsewhere. The framework would have to keep those semantics coherent for ordinary plugin authors as its component coverage and platforms grew.

This is future maintenance exposure: ownership, cancellation, live state, view identity, platform exceptions and diagnostics would remain project responsibilities. It is not an argument for preserving the earlier Avalonia investment or avoiding the cost of rewriting this prototype. A public layer is not adequate merely because its maintainers can repair a demonstration by debugging every lower layer. The [framework usability standard](2026-12-07-framework-usability.en.md) requires consumers to be able to use, reason about and begin diagnosing the promised capability at their supported abstraction.

Avalonia gives plugin authors the established control, binding, styling, layout and tooling model directly. LazyTuiHub continues to own the actual integration and application behavior; selecting Avalonia does not certify every control, platform, theme or future use case.

## Experience retained and concessions made

Preserve useful product goals: clear content hierarchy, responsive reading and game browsing, visible errors, stable item identity, editable failed drafts, deliberate focus return and understandable plugin availability. Preserve the native design plates as reference material. The restored desktop does not claim that every native experiment feature, shortcut, sheet or window lifetime has been reproduced.

Avalonia themes are drawn controls, not a promise of AppKit/SwiftUI equivalence. Native materials, system toolbar/search behavior, menu integration, text rendering, accessibility and input methods require evidence for the chosen implementation. The current desktop guide describes actual behavior and remaining limits. Review differences honestly rather than making native parity a prerequisite for every ordinary plugin page. [Design-system evaluation](2026-11-18-mvp-design-systems.en.md)

Subscription rename and unsubscribe without deleting saved articles, source unread counts, mark-unread and permission-aware account queries retain business value independent of the renderer. Their business/API entry points remain; this does not claim a dedicated Avalonia control for every operation. Dataset preparation, workspace paths and test timing also retain their independent purposes. Native-only Games badge projections and unused presentation wrappers retire with their only consumer.

A cross-platform component handbook remained useful during the Avalonia period (`gallery:ui`, preserved at `622bc9f`), before the move to Adobe Spectrum 2 and the native DOM plugin mount contract removed the need for a project-maintained component gallery. [Component decision](2026-12-01-mvp-ui-components.en.md)
