---
status: proposed
category: architecture
---
# MVP UI framework selection and desktop integration

English | [中文](2026-11-17-mvp-ui-comparison.zh.md)

## Product desktop

Avalonia is again the product desktop and official GUI plugin framework. Plugins register `AddDesktopPage<TPage>` through `LazyTuiHub.Sdk.Avalonia`, supplying an Avalonia `Control` written in C#/AXAML. They own page layout, bindings and state. The host mounts and caches pages, integrates navigation and tracks desktop operations. Services, DAO, HTTP and CLI stay independent of the UI toolkit. Local desktop mode shares the workspace and services in one process without an HTTP listener. The HTTPS frontend selects its available capabilities before composing pages. [Desktop guide](../../docs/development/desktop-mvp.en.md)

The SwiftUI/AppKit product, its macOS binding layer and renderer-neutral Universal/Gallery contract were withdrawn after the [native UI evaluation](2026-12-07-mvp-native-ui-evaluation.en.md). Corrected native text binding and the Gallery did work; the decision concerns future public-framework maintenance and consumer usability, not technical impossibility or sunk effort. Product Swift tooling retires under its own [repository successor](2026-12-07-native-ui-tooling-retirement.en.md).

The restored desktop uses its Avalonia responsive panes, themes and page lifetimes. It does not promise native AppKit/SwiftUI controls or preservation of every native experiment feature. The [design-system evaluation](2026-11-18-mvp-design-systems.en.md) distinguishes theme behavior, native evidence and platform limits. Preserve clear error reporting, plugin availability, data ownership and purposeful selection/focus behavior in actual pages; assess these through supported Avalonia APIs and the [UI review workflow](../../docs/development/desktop-ui-review.en.md).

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
