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
| `AppShellScaffold` | Plugin destinations, fixed infrastructure entries, global connection banner and current module. Owns design-authentic primary navigation and (in Fluent and MacOS) single-column merged workspace subnavigation (`MergeWorkspaceNavigation`, enabled by default), fallback toggle hosting, Material rail/bottom-bar presentation and module transitions. |
| `WorkspaceScaffold` | Subnavigation, main content, inspector and form drawer. Hands `SubNavigation` to `AppShellScaffold` when merged, or owns inline-vs-drawer collapse by its own available width in Material/standalone mode; owns narrow detail/back navigation, modal scrim, focus containment and focus return. |
| `PageScaffold` | Semantic title/subtitle, search, commands, filters, banner, stable busy indicator, empty content and body framing (`BodyLayout`: `Fill`, `Padded`, `Scrollable`, `Form`, `Reading`, plus `BodyMaxWidth`). Hosts the active navigation toggle seamlessly when navigation is collapsed and owns header reflow. |
| `DrawerFormScaffold` | Fixed title/close area, scrollable fields, visible error and fixed submit/cancel actions. Keeps failed drafts and exposes busy state through bindings. |
| `NavigationList` | Grouped sidebar container for `NavigationSection` lists with automatic cross-section single-selection exclusion, optional header/accessories and a sticky footer slot. Automatically strips redundant header/scroll chrome when embedded inside a merged shell sidebar. |

The framework classifies available width as Compact below 600 DIP, Medium from 600, Expanded from 840 and Large from 1200. Navigation follows each design system's primary conventions without forcing plugins to change their XAML:

- **MacOS**: Single-column merged sidebar (220–236 DIP) inline and collapsible at `≥ 840 DIP` (`Expanded`/`Large`), collapsing into an overlay drawer at `< 840 DIP` (`Medium`/`Compact`).
- **Fluent**: Single-column merged sidebar following `Left → LeftCompact → LeftMinimal` — 244 DIP expanded inline (collapsible to the 48 DIP rail) at `≥ 1200 DIP`, 48 DIP icon rail with 244 DIP overlay drawer on demand at `600–1199 DIP`, and hidden with hamburger overlay drawer below 600 DIP.
- **Material**: Fixed 80 DIP Navigation Rail at `≥ 600 DIP` and 64 DIP Bottom Navigation Bar below 600 DIP (up to five destinations, modal drawer beyond). `WorkspaceScaffold` keeps its own `SubNavigation` and decides inline versus overlay drawer from its own available width.

When navigation is hidden or collapsed, a single toggle button moves into the active `PageScaffold` header (or narrow `WorkspaceScaffold` back bar), falling back to a minimal shell/workspace toggle bar if a view omits `PageScaffold`. Framework motion — bidirectional drawer slide and scrim fade, inline pane expand/collapse, merged disclosure and chevron rotation, narrow detail push/pop, and `UniversalPageTransition` for module/view switching — uses each design's duration/easing tokens and collapses synchronously when `UniversalMotion.Reduced` is enabled. Plugins select slots and layout intent; they do not listen to `SizeChanged` to move controls or rewrite grid rows.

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

Compensation has two permitted homes: base-theme adaptation for fonts/colors/control states, and UniversalUi components/scaffolds for composition and interaction. Bundled business `Gui/`, connection pages and settings pages only bind state and compose content. They must not define `ControlTheme`/`ControlTemplate`, branch on a design identifier, hard-code colors/fonts, or add negative/optical-offset spacing patches. Local spacing uses shared resources or the agreed 0/4/8/12/16/24/32 grid. Data templates remain normal business presentation.

Fix missing focus indicators, indistinguishable disabled states and unreadable text at the owning layer. Do not compensate for a 0.5–1.5 DIP glyph-center difference or force Skia text to match AppKit pixels. Keep meaningful selection/focus behavior without complex subpixel scroll-restoration machinery.

## Component families

| Family | Public purpose |
| --- | --- |
| Actions and confirmation | `ActionButton` separates consequence from visual emphasis. `CommandBar` is an unstyled adaptive toolbar with design-aware spacing that automatically folds excess primary command buttons into `More` (preserving `Prominent` actions longest and keeping flyout triggers inline, configurable via `AutoOverflow` and `MaxVisiblePrimaryItems`). Confirmation owns action arrangement, modal interaction and the captured command target; initial focus and Enter default remain separate decisions. |
| Inputs | `Field` supplies label, description, error and header accessory around an ordinary editor. `SearchField` retains TextBox editing/binding and built-in clear. `TokenField` owns token entry, focus and removal. `TextBox.multiline` provides standard multi-line input sizing. |
| Content and selection | `Card`, `InteractiveCard`, `ListTile`, `Badge` (`BadgeTone` semantic pills/tags), `ExpansionTile` and `SegmentedSelector` provide surfaces, status/count chips, interactive collection items and selection. `RemoteImage` centralizes asynchronous loading, bounded decoding, cancellation and borderless placeholders. |
| Feedback | `StatusBanner` keeps actionable failures and restart notices visible. `ToastHost` presents transient notifications. `EmptyState` gives contextual recovery actions. `ProgressIndicator` distinguishes known progress from unknown work. |

Use themed Avalonia `TextBox`, `ComboBox`, `CheckBox`, `ToggleSwitch`, `ScrollViewer` and collection controls directly. Do not create wrappers without a distinct semantic responsibility. Shared image loading uses the application's truthful HTTP identity; business plugins do not maintain separate HTTP bitmap caches. Article HTML parsing belongs to the reader's AngleSharp projection, not the generic control library.

## Custom widgets and escape hatches

When a plugin needs bespoke visual presentation that scaffolds and atomic controls do not cover, `LazyTuiHub.UniversalUi` provides a controlled escape hatch without exposing third-party theme packages:

- `UniversalTheme.Of(control)` (and `TryGet`) returns a read-only snapshot of the active `Design`, `IsDark` state, semantic brushes, corner radii, control height and spacing resolved from UniversalUi resources. A custom control can stay single-implementation while remaining native to light/dark and all three designs.
- `DesignContent` accepts lazy `IDataTemplate` slots (`Default`, `Fluent`, `MacOS`, `Material`) and instantiates only the active design's template (falling back to `Default`). Plugin authors can ship one implementation or add selective per-design overrides without loading unselected trees.

Third-party theme packages (FluentAvalonia, Devolutions, CCSWE) remain strictly internal to `LazyTuiHub.UniversalUi`. Bundled product pages still prefer scaffolds, tokens and semantic controls without design branching.

## Keep views and state small

Use CommunityToolkit.Mvvm observable properties and commands, named dependent-property notifications and command availability. Inject services into view models. Views have parameterless constructors and normally only call `InitializeComponent`; polymorphic data templates choose their views. Use `CollectionSync.Reconcile` in `LazyTuiHub.Sdk.Avalonia` to update observable navigation/list collections in place without recreating containers or losing selection. Do not broadcast `PropertyChanged("")`, add `ready`/`restoring` event locks, or construct forms imperatively in code-behind. Humanizer and Avalonia's built-in/function converters cover readable values and simple projections.

The agreed review bounds are 140 lines for an ordinary child AXAML view, 200 for a complex composition, 35 for code-behind, 180 for a child view model and 220 for a workspace coordinator. Split by responsibility, not arbitrary partial files. Views and templates declare `x:DataType`; do not retain AVLN3001 suppression to accommodate injected view constructors. The repository's 1 MiB file and 16 handwritten-C#-files-per-directory gates remain unchanged.

## Browse and review

```sh
mise -E development run gallery:ui -- --design fluent
mise -E development run gallery:ui -- --design macos
mise -E development run gallery:ui -- --design material
```

The independent gallery groups tokens/typography, scaffolds, actions/dialogs, inputs/forms, lists/cards and feedback. Review live controls, public parameter changes, source examples, light/dark, reduced motion and the 390/720/1024/1280-DIP width presets. Design changes require a fresh process. A rendering smoke run is not proof of interaction, native behavior or all width/state combinations. Follow the [UI review guide](desktop-ui-review.en.md) and report the actual coverage.
