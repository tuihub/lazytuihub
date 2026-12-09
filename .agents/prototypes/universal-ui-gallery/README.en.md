# Universal UI Gallery

[中文](README.zh.md)

This independent component handbook uses only the public `LazyTuiHub.UniversalUi` library and standard Avalonia controls. It needs no workspace database, plugin or product host.

## Open the gallery

```sh
mise -E development run gallery:ui
mise -E development run gallery:ui -- --design fluent --theme light --width 1280
mise -E development run gallery:ui -- --design macos --component workspace-scaffold
mise -E development run gallery:ui -- --design material --theme dark --width 390
```

The default design is `Automatic`, resolved by `UniversalStyles.ResolveDesign` for the actual host OS. Each process installs one complete design with `UniversalStyles.CreateTheme`. Open a new process to compare another design. Light / Dark / System, Reduce Motion and the four width buttons update the existing window immediately. System accessibility preferences remain part of the library's effective Reduce Motion setting.

The direct project entry is `.agents/prototypes/universal-ui-gallery/UniversalUiGallery.csproj`. For example:

```sh
mise exec -- dotnet run --project .agents/prototypes/universal-ui-gallery/UniversalUiGallery.csproj -- --design fluent
```

`--list` prints all entry IDs. `--component <id>` opens an entry directly. `--width <DIP>` sets its initial window width; the preset buttons use `390 Compact`, `720 Medium`, `1024 Expanded` and `1280 Large`. `--reduced-motion` enables the initial user preference.

## Browse the complete catalogue

The six navigation groups are **Tokens & Typography**, **Layout Scaffolds**, **Actions & Dialogs**, **Inputs & Forms**, **Lists & Cards**, and **Feedback & Empty States**. Category pages list their entries. The gallery shell itself uses AppShellScaffold and PageScaffold. Its navigation response belongs to the public scaffold rather than gallery resize handlers.

Each entry contains mounted public controls, relevant enabled/error/busy or selection states, and standard value or command bindings. Four scaffold entries exercise navigation, inspectors, drawers, validation and preserved drafts. Their timed busy previews end after two seconds so a modal preview remains recoverable. ActionButton and ActionMenuItem apply a real Confirmation to their standard command; the gallery does not implement its own target-capture protocol. RemoteImage uses only an original bundled image and a deliberately missing local resource.

**Source** shows the exact embedded AXAML and ViewModel files compiled into that example, with copy actions. Every view and DataTemplate declares its compiled binding type. Semantic resources and text classes come from the formal library; no third-party theme assets are copied into this application.

CommandBar keeps explicitly grouped primary and secondary items. Primary items scroll horizontally; secondary items stay in More. SegmentedSelector selects a mode or range in one context using standard ListBox selection. Individual disabled-option changes follow ListBox behavior.
