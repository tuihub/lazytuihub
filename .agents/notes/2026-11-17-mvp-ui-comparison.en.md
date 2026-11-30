---
status: proposed
category: architecture
---
# MVP UI framework selection and desktop integration

English | [中文](2026-11-17-mvp-ui-comparison.zh.md)

## Product desktop

The native desktop targets macOS 15 or later. SwiftUI owns its window scene. NavigationSplitView supplies the system sidebar and its toggle, and searchable supplies the page search. The toolbar keeps one native search item. It prefers its compact width when empty and unfocused. AppKit animates the field as focus changes and keeps a nonempty query visible. Finder, the local desktop command and the HTTPS desktop client open the same single-process application. The host targets net10.0 for portable builds and net10.0-macos for desktop builds. The macOS workload packages the app and builds the Swift window framework using XcodeProject. Both targets share workspace services, composition and the plugin manifest. The package ships a self-contained JIT and the managed cold-start plugins. Record an Xcode version when adopting or updating it. The deployment target sets the oldest supported API surface. The linked SDK and running OS determine the system presentation. Other graphical frontends await redesign.

Official plugins register Universal page models through the shared SDK. Plugins own data, stable item identities, actions, validation and the business outcome of a batch. The host supplies local or remote destinations. LazyTuiHub.Ui depends on the plugin SDK and owns navigation state, selection, subscriptions, in-flight operations and logical focus return. The macOS renderer sends user actions to this session and renders its state. SwiftUI owns the window, native gestures, keyboard focus, text composition, menus and sheets. Use AppKit for a specific platform facility outside those views. The reader, game library and capability browser exercise this boundary. A trusted plugin can supply a retained NSView for a named slot or the content of a page. The renderer embeds it with NSViewRepresentable. [Development guide](../../docs/development/desktop-mvp.en.md)

Collection updates preserve visible selections by item ID. A batch captures the selection when submitted. Its completion may select remaining failures if the user still has the original selection. Changes to selection, destination, or identity take precedence over stale work. A failed form keeps the editable draft. Window-scoped UI work ends when its window closes. The [macOS desktop design](2026-11-30-mvp-macos-desktop-design.en.md) keeps the workspace host alive after the last window closes and drains its work on application quit.

Use the macOS window fixture to exercise the actual controls, SQLite workspace, capability dispatch, live updates and native extension. Compare compositor captures and inspect layout in the running window. VoiceOver, input-method composition and native platform behavior require dedicated checks for the cases under review. [UI self-review](../../docs/development/desktop-ui-review.en.md)

## Earlier framework comparison

The 2026-11-18 comparison led to the original Avalonia prototype. Its evidence below describes the tested framework versions on macOS. The [comparison guide](../../docs/development/ui-comparison.en.md) provides commands and matched interactions for the retained Avalonia and Uno examples.

## Comparison prototype implementation

Both implementations share a three-pane RSS reader fixture with 600 bilingual articles, reading state, graph positions, and a typed page-plugin contract. That count is a comparison workload, not an application limit. Framework-specific controls implement wrapping toolbars, page fades, light/dark themes, a draggable/zoomable five-node canvas, and independent managed DLL pages. The graph illustrates connections without executing product workflows.

Hosts build plugins with `ReferenceOutputAssembly="false"`, copy the entry DLL to `plugins/SamplePlugin.dll`, and cold-load it through the default assembly context with shared framework/contract types. Loaded views retain navigation state. Missing/disabled implementations keep the reader and diagnostics available. There is no hot unload or private dependency-version solver.

This experimental UI contract does not change the [product plugin contract](2026-11-17-mvp-plugins.en.md). Fixture data remains process-local; no product workspace is read or changed. SQLite, product routes, persistence, and a complete graphical workflow editor remain outside this comparison. Versions live in prototype build configuration rather than replacing the repository SDK baseline.

## Observed evidence

On 2026-11-24, Release builds and automated checks passed on macOS ARM64 with .NET 10.0 for Avalonia 12.1.6/Labs.Panels 12.1.0 and Uno 7.0.65/Toolkit 11.0.1. Uno also ran with Cupertino 9.0.1. Checks cover initial reader layout, search, viewport-based list realization, shared feed/read-state behavior, DLL-owned view creation, disabled-plugin startup, missing-DLL diagnostics, Flex wrapping/growth, and graph/zoom state.

At the fixed headless viewport, Avalonia realized 13 list containers and Uno Fluent 24 out of 600 items. This establishes that neither eagerly created every container in the fixture; buffering differences prevent interpreting the counts as a performance ranking. Uno requires XAML resource initialization and asynchronous search-event handling. Avalonia provides a layout-transform wrapper; the Uno prototype adjusts the scroll extent around a render transform.

The Avalonia prototype includes a native Reader/Workflow menu. The Uno prototype supplies in-window navigation. Native menus were evaluated only in Avalonia.

## Native comparison and remaining scope

A subsequent native macOS pass exercised both renderers with matched logical sizes. Uno's AppWindow physical-pixel sizing now uses XamlRoot.RasterizationScale, correcting the Retina mismatch in the prototype. Both applications actually supported filtering/search, read state, list scrolling, DLL-owned views with retained counters, node dragging before/after 115% zoom, reset, content theme changes, and wrapping toolbars around 500 logical units wide. Avalonia's native View menu actually switched to Workflow.

Two fresh Uno Fluent processes reproduced Return not inserting a newline and Command+F not focusing search from notes. Workflow → + also reduced the tool-reported accessibility tree to an unknown node while visual and pointer behavior remained available; Avalonia retained its tree. These are current prototype/tool/runtime observations, requiring independent input and accessibility verification before assigning root cause to the framework. They are not claims that Uno lacks multiline controls, shortcuts, or accessibility altogether.

The Cupertino variant explicitly exports implicit styles; the earlier resource-only setup had not applied them. Native captures now confirm changed basic controls and typography with mixed list styling. This does not provide a complete macOS shell. Its captured edge black area and Clip click without an observed counter update remain open layout/input/capture observations rather than a completed native interaction pass. The guide records exact scope and reproduction steps.

Chinese rendering/paste worked, but real input-method composition/candidate placement and GPU frame pacing were not established. Android, Windows, legacy Windows and Linux were not exercised. Tool timeouts or early coordinate errors are excluded from framework judgments. Headless Loaded timing, working-set snapshots and container counts remain diagnostic, not native first-frame time, peak memory, frame rate, or installation size.
