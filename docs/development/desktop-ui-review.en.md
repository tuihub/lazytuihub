# Desktop UI review

English | [中文](desktop-ui-review.zh.md)

Review the capability at the abstraction its consumer uses. A reusable control needs a usable contract and default interaction; a delivered business page must let users finish its task. Component completion does not require migrating an unrelated plugin page. [Framework usability](../../.agents/notes/2026-12-07-framework-usability.en.md)

## Review the owning layer

Use the [Universal UI gallery](universal-ui.en.md) for component/scaffold states and the [desktop](desktop-mvp.en.md) for connection, settings, Reader and Games journeys. Correct a defect in its owner: base-theme adaptation, reusable component/scaffold, or business state/operation. Business pages must not acquire a private skin or layout-event workaround to repair a shared component.

Review each selected design in a fresh process. Exercise light/dark, reduced motion and the 390/720/1024/1280-DIP width presets for responsive changes. Check clear hierarchy, readable mixed Chinese/English text, keyboard focus, hover, selection, disabled/busy/error states, reachable actions, drawer dismissal and focus return. Confirmation must keep the target shown to the user even if background selection changes.

Use appropriate official references: Apple HIG for macOS, WinUI 3/Windows desktop Fluent for Fluent, and Material 3 for Material. Fluent Web is a separate reference, not a replacement for WinUI. A selected design is not a host OS. Record the actual backend, OS, design, scale and exercised states. Headless rendering does not establish IME, assistive-technology announcements, compositor effects or native window behavior; verify those on the relevant host when claimed.

## Exercise product journeys

```sh
mise -E development run gallery:ui -- --design fluent
mise -E development run test:desktop
mise run check
```

Use isolated workspaces and controlled fixtures. Drive actual controls and inspect state through public bindings and operations. Keep assertions tied to meaningful behavior: command availability, captured target, failed draft, selected item, pane visibility, reachable overflow or restoration of useful focus. A screenshot confirms what was rendered in that frame; a popup absent from a computer-use image alone does not establish an application defect.

The delivery review covers:

- Connection selection without a default developer database, local open, remote authentication, session expiry, reconnect feedback and settings persistence. Design/plugin changes take effect after restart; color and motion change immediately.
- Reader source counts, subscription and first fetch, full-text search, safe native article blocks and external links, read/unread behavior, pagination and narrow list/detail return.
- Games scope/source navigation, aligned 2:3 posters with missing and long-title cases, keyboard/list access, and each separate drawer's operation and failed draft.

These are acceptance obligations, not a declaration that the current checkout has passed. Report commands actually run, failures, corrections and the scope of any targeted rerun. Do not turn a partial rerun into a claimed complete successful suite.

## Retired pixel-report workflow

The former `review:desktop`, `DesktopVisualScene` declarations, business-control-name report coupling and pixel-noise/glyph-center assertions retire with the old presentation. Do not restore them to reproduce an obsolete score. Normal font rasterization, optical-center and native-versus-Skia differences do not justify 0.5-DIP page patches.

Retain meaningful behavior/layout regressions under product tests and use images for visual review. Independent [design references](../../.agents/prototypes/design-baselines/README.en.md) and [framework comparisons](ui-comparison.en.md) remain optional evidence with their own prerequisites. They do not impose another product toolchain or certify the new desktop.
