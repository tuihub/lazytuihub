---
status: archived
superseded_by:
  - 2026-12-07-native-ui-tooling-retirement.en.md
category: repository
---
# Swift source checks

English | [中文](2026-11-29-swift-lint.zh.md)

`mise run check:code` checks product Swift and the native test driver on macOS. `mise run format:code` applies the Xcode toolchain’s swift-format with four-space indentation and a 120-column target. Both commands discover handwritten Swift files under `src/`, `plugins/` and `tests/`, including new files visible to Git. Generated `*.generated.swift` files and development prototypes are outside the style rules. [Formatter configuration](../../.swift-format)

The workspace framework and the review driver are separate Xcode targets. Both use Swift 6 language mode and the product’s macOS deployment target. The native check builds both in fresh DerivedData with warnings treated as errors and reads each structured build result. Xcode 27.2 returned success for main-actor isolation warnings in both targets, so a warning attributed to a handwritten Swift file also fails the check. The check compiles the review driver without launching a window or preparing a database. [Native checks](../scripts/swift.mjs)

SwiftLint checks for discarded block-based notification observers, unhandled throwing tasks, duplicate conditions and identical operands in product and test code. Product rules also flag forced casts, forced tries and forced unwraps. SwiftLint allows up to 100 counted lines per function and a cyclomatic complexity of 30. Test directories, including those under plugins, can use forced operations and keep a scenario in one function. On every platform jscpd checks product Swift with the same 150-token threshold as C#. [Product rules](../../.swiftlint.yml) · [Test exceptions](../../tests/.swiftlint.yml) · [Duplicate checks](../../.jscpd.json)

For changes to the C ABI, run `mise -E development run review:swift-memory` on macOS and review the reported pointer operations with their managed callers. The host keeps callback delegates alive until the native run returns. Each callback borrows its UTF-8 arguments for the duration of the call. A plugin transfers a retained NSView that Swift takes into ARC. These ownership agreements require review on both sides. [Managed caller](../../src/LazyTuiHub.Desktop.Mac/NativeWorkspace.cs) · [Plugin view contract](../../src/LazyTuiHub.Sdk/Ui/Mac/IAppKitContent.cs)

The main-branch macOS CI job runs the native check when its runner provides the Xcode release in `.xcode-version`. Otherwise it records the missing version in a warning and the job summary. The cross-platform duplication check still runs in the quality job. [CI workflow](../../.github/workflows/ci.yml)
