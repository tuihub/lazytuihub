# Universal UI

English | [中文](universal-ui.zh.md)

`LazyTuiHub.UniversalUi` owns the desktop's design resources, reusable controls and responsive scaffolds. Plugins compose business content through ordinary Avalonia properties, compiled bindings, commands and data templates. The library does not interpret a second page language or reference business/framework models. The [UI decision](../../.agents/notes/2026-12-08-mvp-avalonia-universal-ui.en.md) records the adopted boundary; [desktop development](desktop-mvp.en.md) covers workspace and plugin integration.

## Install one design

An independent Avalonia application references [the library](../../src/LazyTuiHub.UniversalUi/) and installs its theme once, before creating controls:

```csharp
Styles.Add(UniversalStyles.CreateTheme(UniversalDesign.Fluent));
```

Automatic resolves to MacOS on macOS, Material on Android and Fluent otherwise. An explicit choice is independent of the host OS. FluentAvalonia, Devolutions and CCSWE namespaces and their theme packages stay inside UniversalUi; plugins, SDK consumers and desktop settings do not depend on their APIs.

The process keeps its startup design. Save design changes and show a restart-required banner; do not unload styles or replace windows to switch designs. System/Light/Dark changes use `RequestedThemeVariant` immediately. Reduce Motion also applies immediately. Host services own actual OS modifiers, menus, input methods and platform integration; selecting a design does not certify another OS.

## Compose with scaffolds

| Scaffold | Responsibility |
| --- | --- |
| `AppShellScaffold` | Plugin destinations, fixed infrastructure entries, global connection banner and current module. Owns sidebar, rail, compact overlay and Material bottom-navigation presentation. |
| `WorkspaceScaffold` | Subnavigation, main content, inspector and form drawer. Owns pane collapse, narrow detail/back navigation, modal scrim, focus containment and focus return. |
| `PageScaffold` | Semantic title/subtitle, search, commands, filters, banner, stable busy indicator, empty content and body. Owns header reflow. |
| `DrawerFormScaffold` | Fixed title/close area, scrollable fields, visible error and fixed submit/cancel actions. Keeps failed drafts and exposes busy state through bindings. |

The framework classifies available width as Compact below 600 DIP, Medium from 600, Expanded from 840 and Large from 1200. Compact/Medium show one main pane with overlays or detail navigation; Expanded allows two inline panes; Large allows subnavigation, content and inspector together. Drawers remain framework-owned at every width. Plugins select slots and layout intent; they do not listen to `SizeChanged` to move controls or rewrite grid rows.

The standard desktop starts at 1240 × 800 DIP with a 480 × 520 minimum. Ultrawide collections may add columns. Reading uses a centered, bounded text column; forms and single-column details remain bounded rather than stretching editors across the window. The shared resources own these dimensions, including the 1600-DIP ultrawide policy. They are project layout decisions, not physical-device certification.

## Use semantic resources

Use `DynamicResource` values and text classes rather than page-specific skin patches. The spacing resources are:

| Resource | Fluent | MacOS | Material |
| --- | --- | --- | --- |
| `UniversalSpaceXs` | 4 | 4 | 4 |
| `UniversalSpaceSm` | 8 | 6 | 8 |
| `UniversalSpaceMd` | 12 | 10 | 12 |
| `UniversalSpaceLg` | 16 | 14 | 16 |
| `UniversalSpaceXl` | 24 | 20 | 24 |
| `UniversalSpace2Xl` | 32 | 28 | 32 |
| `UniversalPagePadding` | 24,20 | 20,16 | 24,20 |
| `UniversalCardPadding` | 16 | 14 | 16 |
| `UniversalRowPadding` | 12,8 | 10,6 | 16,10 |

Use `page-title`, `headline`, `section-title`, `item-title`, `body`, `reading`, `caption` and `mono` for text. The theme owns size, weight, line height and CJK font fallback. Normal text inherits `body`; code, paths and identifiers use `mono`.

Color roles cover window/canvas/surface/elevated backgrounds, scrim, dividers, primary/secondary foreground, accent, hover, selection, selected foreground and success/warning/danger feedback. `SymbolIcon` maps semantic symbols through the selected design's licensed vector dictionary. Put accessible names and tooltips on the actionable control, including icon-only buttons.

Compensation has two permitted homes: base-theme adaptation for fonts/colors/control states, and UniversalUi components/scaffolds for composition and interaction. Plugin `Gui/`, connection pages and settings pages only bind state and compose content. They must not define `ControlTheme`/`ControlTemplate`, branch on a design identifier, hard-code colors/fonts, or add negative/optical-offset spacing patches. Local spacing uses shared resources or the agreed 0/4/8/12/16/24/32 grid. Data templates remain normal business presentation.

Fix missing focus indicators, indistinguishable disabled states and unreadable text at the owning layer. Do not compensate for a 0.5–1.5 DIP glyph-center difference or force Skia text to match AppKit pixels. Keep meaningful selection/focus behavior without complex subpixel scroll-restoration machinery.

## Component families

| Family | Public purpose |
| --- | --- |
| Actions and confirmation | `ActionButton` separates consequence from visual emphasis. `CommandBar` keeps caller-ordered direct and overflow groups. Confirmation owns action arrangement, modal interaction and the captured command target; initial focus and Enter default remain separate decisions. |
| Inputs | `Field` supplies label, description, error and header accessory around an ordinary editor. `SearchField` retains TextBox editing/binding and built-in clear. `TokenField` owns token entry, focus and removal. |
| Content and selection | `Card`, `InteractiveCard`, `ListTile`, `ExpansionTile` and `SegmentedSelector` provide surfaces, interactive collection items and selection. `RemoteImage` centralizes asynchronous loading, bounded decoding, cancellation and placeholders. |
| Feedback | `StatusBanner` keeps actionable failures and restart notices visible. `ToastHost` presents transient notifications. `EmptyState` gives contextual recovery actions. `ProgressIndicator` distinguishes known progress from unknown work. |

Use themed Avalonia `TextBox`, `ComboBox`, `CheckBox`, `ToggleSwitch`, `ScrollViewer` and collection controls directly. Do not create wrappers without a distinct semantic responsibility. Shared image loading uses the application's truthful HTTP identity; business plugins do not maintain separate HTTP bitmap caches. Article HTML parsing belongs to the reader's AngleSharp projection, not the generic control library.

## Keep views and state small

Use CommunityToolkit.Mvvm observable properties and commands, named dependent-property notifications and command availability. Inject services into view models. Views have parameterless constructors and normally only call `InitializeComponent`; polymorphic data templates choose their views. Do not broadcast `PropertyChanged("")`, add `ready`/`restoring` event locks, or construct forms imperatively in code-behind. Humanizer and Avalonia's built-in/function converters cover readable values and simple projections.

The agreed review bounds are 140 lines for an ordinary child AXAML view, 200 for a complex composition, 35 for code-behind, 180 for a child view model and 220 for a workspace coordinator. Split by responsibility, not arbitrary partial files. Views and templates declare `x:DataType`; do not retain AVLN3001 suppression to accommodate injected view constructors. The repository's 1 MiB file and 16 handwritten-C#-files-per-directory gates remain unchanged.

## Browse and review

```sh
mise -E development run gallery:ui -- --design fluent
mise -E development run gallery:ui -- --design macos
mise -E development run gallery:ui -- --design material
```

The independent gallery groups tokens/typography, scaffolds, actions/dialogs, inputs/forms, lists/cards and feedback. Review live controls, public parameter changes, source examples, light/dark, reduced motion and the 390/720/1024/1280-DIP width presets. Design changes require a fresh process. A rendering smoke run is not proof of interaction, native behavior or all width/state combinations. Follow the [UI review guide](desktop-ui-review.en.md) and report the actual coverage.
