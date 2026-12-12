---
status: proposed
category: architecture
---
# Design-system ownership and comparison evidence

English | [中文](2026-11-18-mvp-design-systems.zh.md)

## Current design contract

The [MVP Web frontend decision](2026-12-11-mvp-web-frontend.en.md) replaces the rejected [Avalonia Universal UI proposal](2026-12-08-mvp-avalonia-universal-ui.en.md) and selects **Adobe Spectrum 2 (`@react-spectrum/s2`)** for the Host Web Shell and official bundled Web plugins (Reader and Games). Instead of emulating three separate native desktop themes behind a project-owned Avalonia wrapper, the official Web UI adopts one cohesive, Apache-2.0 desktop-grade design system built on React Aria primitives, compile-time atomic style macros (`unplugin-parcel-macros` + `lightningcss`), and live Light/Dark and reduced-motion preferences.

Build tooling strips Spectrum's built-in `Adobe Clean` loader and `@font-face` rules so zero proprietary fonts are bundled and zero runtime requests reach `use.typekit.net`; stylesheets apply system and open-source UI/monospace font stacks across macOS, Windows, and Linux. Third-party plugins are not forced onto Spectrum 2—they mount into a native DOM container through the framework-agnostic `mount(container, context)` contract. [Web UI tooling](2026-12-11-web-ui-tooling.en.md)

## Compensation boundary

Because mature browsers own text shaping, CJK input methods, scrolling, clipboard, and accessibility trees—and Spectrum 2 owns component interaction states and focus rings—LazyTuiHub no longer maintains a multi-theme control-compensation layer (`LazyTuiHub.UniversalUi`). Official Web modules root their own Spectrum `<Provider elementType="div">` synced from `context.theme` and keep layout styling scoped within their own bundle without cross-plugin CSS leakage.

Review readable hierarchy, coherent Light/Dark surfaces, visible keyboard focus and interaction states, aligned grids, and usable end-to-end business operations rather than pixel-offset or glyph-center assertions. The [UI verification guide](../../docs/development/desktop-ui-review.en.md) records the Web review workflow.

## Retained experimental evidence

The [independent specimens](../prototypes/design-baselines/README.en.md) include Microsoft Fluent UI React, Google Material Web, native AppKit and direct Avalonia package samples. Web Fluent is not WinUI desktop. The AppKit sample is a native reference, not another theme running through Skia. Their commands and prerequisites remain optional; they do not become product gates.

Earlier macOS runs observed different resolved fonts across packages even when every requested weight was Normal. AppKit view-cache images could lose compositor content. Headless render/capture and requested-font metadata did not establish real IME, screen-reader behavior, per-character fallback or native rasterization. This remains a reason to distinguish observed appearance from an inferred font-weight bug.

The original application also replaced useful vendor button behavior with shared templates and mixed palette resources. Those were integration defects, not evidence that the ecosystem lacked buttons, states or themes. The current ownership rule addresses the cause: one theme/component layer supplies consistent presentation and business views consume it.

The detached-theme experiment retained four removed FluentAvalonia themes; its implementation subscribed to platform color changes without matching unsubscription. Other sampled libraries released their tested theme objects after the appropriate lifecycle. This was weak-reference evidence for repeated theme replacement, not a heap estimate or general leak certificate. Cold-start-only design selection removes that replacement operation from the product contract. It does not claim that the old experiment passed or that every library lifetime is proven.

Material.Avalonia's 3.x package used an earlier visual vocabulary. CCSWE supplied M3 controls but required deliberate palette, typography and state integration. Devolutions supplied Avalonia templates and classic/glass resources, not NSButton/NSPopover identity. Its standard initialization must be honored; a probe that omitted `BeginInit`/`EndInit` was a harness error. These distinctions prevent a package limitation or misuse from becoming a claim about the whole framework.

The native, Web and headless observations recorded in the specimen README and the retired A/B experiment in Git history remain historical. They do not certify the new scaffolds or migrated Reader/Games workflows. The [native UI evaluation](2026-12-07-mvp-native-ui-evaluation.en.md) records why the separate SwiftUI bridge was withdrawn.

## Reference sources

- Windows desktop: [NavigationView](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/navigationview), [Typography](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/typography), [Color](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/color), and [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery).
- Apple: the [HIG skill](../skills/apple-hig/SKILL.md), [sidebars](https://developer.apple.com/design/human-interface-guidelines/sidebars), [search](https://developer.apple.com/design/human-interface-guidelines/search-fields) and [alerts](https://developer.apple.com/design/human-interface-guidelines/alerts).
- Material: [M3](https://m3.material.io/), [adaptive navigation](https://developer.android.com/develop/ui/compose/layouts/adaptive/build-adaptive-navigation) and the [official Android catalog](https://github.com/material-components/material-components-android).
- Inspected implementations: [FluentAvalonia theme lifecycle](https://github.com/amwx/FluentAvalonia/blob/215ee0481e8b0e6d396cbe2a0f33dc791c5646ab/src/FluentAvalonia/Styling/Core/FluentAvaloniaTheme.axaml.cs), [Devolutions classic resources](https://github.com/Devolutions/avalonia-extensions/blob/7ef3ab09b1696938009c7923efda44490a848445/src/Devolutions.AvaloniaTheme.MacOS/README.md), and [CCSWE buttons](https://github.com/CCSWE-Avalonia/CCSWE.Avalonia.Material/blob/b75cfa8a65ecb02560888a57ea517cf5bf3bf284/src/CCSWE.Avalonia.Material/Controls/Button.axaml).

Keep original source units and measured Avalonia DIP distinct. State which implementation, host, design and interaction were actually reviewed. No source or theme name alone proves complete design-system or native conformance.
