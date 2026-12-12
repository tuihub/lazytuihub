---
status: proposed
category: architecture
---
# Native UI evaluation and framework usability

English | [中文](2026-12-07-mvp-native-ui-evaluation.zh.md)

## Decision

This evaluation withdrew the product SwiftUI/AppKit host, macOS binding project, renderer-neutral Universal component/session layer, and its Gallery after observing that ordinary plugin work could not be reasoned about or diagnosed at the offered abstraction. Their product-only Swift toolchain and checks retired under [native UI tooling retirement](2026-12-07-native-ui-tooling-retirement.en.md). The interim Avalonia desktop restoration documented at the time—and later elaborated in the rejected [Avalonia Universal UI proposal](2026-12-08-mvp-avalonia-universal-ui.en.md)—was subsequently replaced by the [MVP embedded pure Web frontend](2026-12-11-mvp-web-frontend.en.md) and [Web UI tooling](2026-12-12-web-ui-tooling.en.md). See the [Web workspace guide](../../docs/development/web-workspace.en.md) for the current product frontend.

The MVP makes no compatibility promise for the discarded UI contracts. This evaluation concerns whether LazyTuiHub should maintain that cross-layer native abstraction as a public foundation; it does not claim that C# cannot interoperate with SwiftUI or that native controls cannot work.

## Observed evidence

The committed native desktop and Gallery remain preserved in Git through [revision `a08a4e4`](https://github.com/tuihub/lazytuihub/tree/a08a4e4); the later binding and composition experiments also produced the evidence below (the raw execution excerpts and captured scene remain preserved at [revision `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35/.agents/notes/attachments/2026-12-07-native-ui)). Times use Asia/Shanghai.

| Observation | Supported conclusion |
| --- | --- |
| The first search-region scene reached the page but displayed no input. Its initial nil value produced `EmptyView`, and the attached task did not complete the first mount. A real waiting view repaired that path. | This was a SwiftUI mounting/lifecycle fault, not a failed string getter or setter. |
| On December 3 around 02:00, three mount callbacks reported the same nonzero native object. Real editing, changed plugin results, input identity and focus passed. That run subsequently failed the four-column Grid check. | Shared C#/native text and local result rebuilding worked in this scenario. The later layout failure is not evidence of binding failure. |
| A later accessibility capture contained both `AXTextField Search items` with `gAm` and `AXUnknown Gamma`. | The value and result had changed. The wrong accessibility role required correction; it must not be counted as another binding failure. |
| On December 7 at 23:20, the process crashed with `EXC_BAD_ACCESS` in `objc_retain`, reached from `CompactToolbarSearch.ToolbarObserver.attach(_:)`. Review located the failure in toolbar rebuilding while the old search field and layout-constraint lifetimes crossed. | Native object and view lifetimes remained a separate integration responsibility even after text binding worked. The crash does not by itself establish a defect in SwiftUI or Avalonia. |
| The later December 7 Gallery run completed, including live text, result updates, input identity and focus. | The mechanism was repairable. A successful Gallery run does not settle its suitability as the ordinary third-party plugin contract. |

Stable component identity, re-declaration, closing and remounting regions, KVO subscriptions and retain/dispose ownership needed explicit lifecycle design. Some of that work arose during review rather than repeated observed crashes. There is no work-time breakdown, so this evaluation assigns no hours, cost ratio or failure frequency.

## Why the public foundation is rejected

A simple input-driven result region required reasoning across a C# declaration and builder, shared session state, native binding and observation, SwiftUI mounting, AppKit editing/focus, layout serialization and accessibility projection. Each layer could pass a narrow check while the assembled behavior still failed elsewhere. The framework would have to keep those semantics coherent for ordinary plugin authors as its component coverage and platforms grew.

This is future maintenance exposure: ownership, cancellation, live state, view identity, platform exceptions and diagnostics would remain project responsibilities. It is not an argument about preserving sunk effort or avoiding prototype rework. A public layer is not adequate merely because its maintainers can repair a demonstration by debugging every lower layer. The [framework usability standard](2026-12-07-framework-usability.en.md) requires consumers to be able to use, reason about and begin diagnosing the promised capability at their supported abstraction.

## Experience retained and concessions made

Useful product goals carried forward independently of the renderer: clear content hierarchy, responsive reading and game browsing, visible errors, stable item identity, editable failed drafts, deliberate focus return, and understandable plugin availability. Native materials, text rendering, accessibility, and input methods require evidence for the chosen implementation rather than being assumed from screenshots or narrow demos. Review differences honestly rather than making native parity a prerequisite for every ordinary plugin page.

Subscription rename and unsubscribe without deleting saved articles, source unread counts, mark-unread, permission-aware account queries, dataset preparation, and explicit workspace paths retained independent business and operational value. Native-only Games badge projections and unused presentation wrappers retired with their only consumer. The product UI now builds directly on the standard browser platform and the framework-agnostic native DOM plugin mount contract documented in [MVP embedded pure Web frontend](2026-12-11-mvp-web-frontend.en.md).
