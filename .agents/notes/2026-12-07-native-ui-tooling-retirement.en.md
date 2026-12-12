---
status: archived
superseded_by:
  - 2026-12-11-web-ui-tooling.en.md
category: repository
---
# Retire the product-native UI toolchain

English | [中文](2026-12-07-native-ui-tooling-retirement.zh.md)

This is the complete successor to [Swift source checks](2026-11-29-swift-lint.en.md). The [native UI evaluation](2026-12-07-mvp-native-ui-evaluation.en.md) withdraws the product SwiftUI/AppKit implementation and native review driver. The tooling follows the product source that remains; it does not retain an unused language or binding architecture merely to keep its checks active.

## Coverage of the retired agreement

| Previous responsibility | Successor disposition |
| --- | --- |
| Discover handwritten Swift in product, plugins and tests, excluding generated files and prototypes; apply four-space/120-column swift-format | Retire product Swift discovery, formatter configuration and `format:swift`. `format:code` covers the remaining product language. Independent native visual specimens remain outside product style checks. |
| Build separate Swift 6 workspace and review targets in fresh DerivedData; fail handwritten-source warnings even when Xcode reports success | Remove both product targets, the native compilation step and structured-result inspection. The observed Xcode 27.2 warning behavior remains historical evidence, not a requirement on the Avalonia build. |
| SwiftLint ownership/task/condition checks, product forced-operation rules, function limits and test exceptions | Retire SwiftLint installation, root/test configurations and `check:swift` with their source targets. Do not translate Swift-specific limits into new C# restrictions. |
| Product Swift duplication checks on every platform at 150 tokens | Continue existing product C# duplication checks. Remove product Swift from their input scope; retained development specimens remain experiments. |
| C ABI review; live callback delegates, borrowed UTF-8 arguments and retained NSView transfer into ARC | Remove the product ABI, native-view contract, binding project and `review:swift-memory`. Those ownership rules describe the withdrawn implementation; they are not promises of the restored Avalonia page contract. Any future interop must define ownership for its actual boundary. |
| Run native CI only when the runner provides the selected Xcode, otherwise report the missing version; keep cross-platform duplication checks | Remove native product CI, `.xcode-version`, the macOS workload setup and corresponding project diagnostics. Retain the ordinary build, test, lint, duplication and CodeQL responsibilities. |

The historical Note's body remains unchanged when archived. Its old source links describe the repository at that decision, not current commands or files. The successor intentionally retires those responsibilities because their product implementation is removed; it does not imply that the old checks proved memory safety or complete native correctness.

## Current product and optional references

The product returns to its regular .NET/Avalonia build and self-contained JIT packaging under the unchanged [.NET delivery policy](2026-11-24-dotnet-delivery.en.md). Neither `setup:macos` nor a product Swift/macOS workload is required. The independent native visual specimens still need Xcode command-line tools and their own supported macOS runtime when explicitly invoked; they impose no repository-wide Xcode pin or native product gate.

Use the [desktop guide](../../docs/development/desktop-mvp.en.md) for current commands and the [UI review guide](../../docs/development/desktop-ui-review.en.md) for interaction and visual evidence. Retiring the old tooling does not declare restored product behavior or native parity verified.

## Historical references

The [Swift task implementation](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.agents/scripts/swift.mjs), [SwiftLint rules](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swiftlint.yml) and [format configuration](https://github.com/tuihub/lazytuihub/blob/b8006f2529321028f0ddd9ec98848aa2b3388255/.swift-format) remain available at the fixed decision revision. Git preserves the associated test exceptions and native source as well.

A completely archived Note may reference removed implementation files without rewriting its frozen body. Markdown validation treats only missing relative non-Markdown source/configuration links in archived Notes as historical. Images, Markdown/Note links and existing targets retain normal validation, including anchors. Superseded Notes receive no exception because their uncovered content remains effective. This narrowly scoped treatment preserves historical evidence without keeping fake source files or requiring CI to reconstruct local history.
