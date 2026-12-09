---
status: proposed
category: architecture
---
# Design-system ownership and comparison evidence

English | [中文](2026-11-18-mvp-design-systems.zh.md)

## Current design contract

The [Avalonia UI decision](2026-12-08-mvp-avalonia-universal-ui.en.md) selects FluentAvalonia, Devolutions macOS and CCSWE Material behind UniversalUi. Designs load once at cold start; color mode and reduced motion remain live. The library owns fonts, CJK fallback, colors, icons, control-state compensation and responsive scaffolds. Business content uses the shared resources and slots. It does not define local control skins or use its own design-dependent breakpoints.

Fluent targets WinUI 3/Windows desktop composition; macOS targets the classic macOS 15 desktop guidance; Material targets M3. Selecting a design does not change the host OS or promise native widgets. Actual modifiers, menus, clipboard, IME and assistive technology remain platform concerns. [Universal UI guide](../../docs/development/universal-ui.en.md)

## Compensation boundary

Adapt missing focus/disabled states, unreadable colors and incorrect font fallback in the base-theme layer. Keep action slots, navigation presentation, input affordances, drawer behavior and common spacing in the semantic component/scaffold layer. Plugin and host business views bind state and compose slots without private themes, raw typography/color overrides or resize-driven reparenting.

Native and Skia engines can produce different text widths, optical centers, antialiasing and material effects. Do not add 0.5-DIP offsets or pixel-noise assertions to make one resemble the other. Review readable hierarchy, coherent surfaces, visible interaction states, meaningful alignment and usable behavior. The [review guide](../../docs/development/desktop-ui-review.en.md) replaces the old `review:desktop` business-name-coupled report.

## Retained experimental evidence

The [independent specimens](../prototypes/design-baselines/README.en.md) include Microsoft Fluent UI React, Google Material Web, native AppKit and direct Avalonia package samples. Web Fluent is not WinUI desktop. The AppKit sample is a native reference, not another theme running through Skia. Their commands and prerequisites remain optional; they do not become product gates.

Earlier macOS runs observed different resolved fonts across packages even when every requested weight was Normal. AppKit view-cache images could lose compositor content. Headless render/capture and requested-font metadata did not establish real IME, screen-reader behavior, per-character fallback or native rasterization. This remains a reason to distinguish observed appearance from an inferred font-weight bug.

The original application also replaced useful vendor button behavior with shared templates and mixed palette resources. Those were integration defects, not evidence that the ecosystem lacked buttons, states or themes. The current ownership rule addresses the cause: one theme/component layer supplies consistent presentation and business views consume it.

The detached-theme experiment retained four removed FluentAvalonia themes; its implementation subscribed to platform color changes without matching unsubscription. Other sampled libraries released their tested theme objects after the appropriate lifecycle. This was weak-reference evidence for repeated theme replacement, not a heap estimate or general leak certificate. Cold-start-only design selection removes that replacement operation from the product contract. It does not claim that the old experiment passed or that every library lifetime is proven.

Material.Avalonia's 3.x package used an earlier visual vocabulary. CCSWE supplied M3 controls but required deliberate palette, typography and state integration. Devolutions supplied Avalonia templates and classic/glass resources, not NSButton/NSPopover identity. Its standard initialization must be honored; a probe that omitted `BeginInit`/`EndInit` was a harness error. These distinctions prevent a package limitation or misuse from becoming a claim about the whole framework.

The native, Web and headless observations recorded in the specimen README and the [A/B experiment](../prototypes/avalonia-universal/README.en.md) remain historical. They do not certify the new scaffolds or migrated Reader/Games workflows. The [native UI evaluation](2026-12-07-mvp-native-ui-evaluation.en.md) records why the separate SwiftUI bridge was withdrawn.

## Reference sources

- Windows desktop: [NavigationView](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/navigationview), [Typography](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/typography), [Color](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/color), and [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery).
- Apple: the [HIG skill](../skills/apple-hig/SKILL.md), [sidebars](https://developer.apple.com/design/human-interface-guidelines/sidebars), [search](https://developer.apple.com/design/human-interface-guidelines/search-fields) and [alerts](https://developer.apple.com/design/human-interface-guidelines/alerts).
- Material: [M3](https://m3.material.io/), [adaptive navigation](https://developer.android.com/develop/ui/compose/layouts/adaptive/build-adaptive-navigation) and the [official Android catalog](https://github.com/material-components/material-components-android).
- Inspected implementations: [FluentAvalonia theme lifecycle](https://github.com/amwx/FluentAvalonia/blob/215ee0481e8b0e6d396cbe2a0f33dc791c5646ab/src/FluentAvalonia/Styling/Core/FluentAvaloniaTheme.axaml.cs), [Devolutions classic resources](https://github.com/Devolutions/avalonia-extensions/blob/7ef3ab09b1696938009c7923efda44490a848445/src/Devolutions.AvaloniaTheme.MacOS/README.md), and [CCSWE buttons](https://github.com/CCSWE-Avalonia/CCSWE.Avalonia.Material/blob/b75cfa8a65ecb02560888a57ea517cf5bf3bf284/src/CCSWE.Avalonia.Material/Controls/Button.axaml).

Keep original source units and measured Avalonia DIP distinct. State which implementation, host, design and interaction were actually reviewed. No source or theme name alone proves complete design-system or native conformance.
