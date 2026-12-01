---
status: proposed
category: architecture
---
# MVP UI component library and development gallery

English | [中文](2026-12-01-mvp-ui-components.zh.md)

Official plugins compose pages from Universal components and templates. A plugin chooses content, actions, business order and presentation priorities. Components implement shared design rules. Each platform renders them with native controls. Reviewers browse, compare and interact with real UI in a shared cross-platform catalogue. The platform-independent plugin provides both live and C# usage demos for every Universal component. macOS is the first renderer. The [desktop design Note](2026-11-30-mvp-macos-desktop-design.en.md) defines the product experience and whole-window acceptance scenarios.

## Source layout

| Location | Responsibility |
| --- | --- |
| `src/LazyTuiHub.Sdk/Ui/Components/<purpose>/` | Public C# contracts that plugins can compose. Add groups as the product needs them, such as Actions, Records, Feedback, Forms, Collections and Navigation. |
| `src/LazyTuiHub.Sdk/Ui/Templates/` | Page and panel composition. For example, an inspector accepts a summary, actions and ordered record sections. |
| `src/LazyTuiHub.Desktop.Mac/Native/WorkspaceUI/` | Matching implementations under `Components/<purpose>/` and `Templates/`. Window code, the bridge and private helpers follow their own responsibilities. |
| `src/LazyTuiHub.Ui/` | Shared session behavior, including selection, command dispatch, requests and logical return positions. |
| `plugins/<project>/Gui/` | Template selection, content and actions for each slot, and business-specific composition. Third-party plugins retain the native view extension point. |

For example, `Components/Actions/UiActionGroup.cs` maps to `Components/Actions/ActionGroup.swift`, and `Templates/UiInspector.cs` maps to `Templates/Inspector.swift`. The directory convention covers public capabilities. A SwiftUI button style or AppKit focus helper can live entirely inside the macOS renderer. Use the existing projects. Add another platform's directories as capabilities become available there.

Templates establish the order of regions, how they adapt to space and where focus goes when navigating. A page can omit optional regions, choose component variants, order record sections and compose specialized content within a slot. Typography, alignment within rows and padding come from the component or platform defaults. Expose a parameter in the SDK when a plugin needs to choose its value. Official plugins share this library. The Games plugin still supplies domain-specific content such as game detection evidence.

## How a product uses a component

Consider game details. The plugin assigns Edit Metadata to the primary slot, Identify to the frequent slot and the remaining commands to overflow, then orders the record sections. When space permits, the action group shows the first two commands side by side. As space shrinks, it moves the frequent command into the menu first. Command identity, availability and dispatch follow the original action. A source account record can supply its own actions to the same group. Games determines whether a catalog match is unique and supplies the presentation state to the record component. Translated titles and different icons preserve that state.

Start from the existing `UiAction`, `UiRecord`, `UiSection` and page session. Model ordered action groups and inspector content explicitly. Pass them through the existing C# session and Swift state bridge to the production renderer. Each component accepts its input values and a command callback. The enclosing page connects that callback to the current session. Both a product page and a specimen can render the same implementation.

## Catalogue and navigation

The Gallery is a component handbook for plugin authors. Its grouped sidebar opens each entry directly. Overview links to the same entries in the same order. Search matches component names, public C# types, purposes and aliases. Each page shows its SDK type, links back to its group and Overview, and offers previous and next destinations. Pages with three or more examples provide visible section links.

| Catalogue family | Groups | Entry boundary |
| --- | --- | --- |
| Universal components | Foundations, Layout, Actions, Forms & inputs, Data display, Navigation, Feedback & overlays | Give a recognizable control or layout behavior its own page. A radio group and a select have distinct gestures even though both use the picker contract. Compare emphasis, disabled states and content variations on the same page. |
| Architecture & domain | Workspace shell, Domain kits, Page templates | Document the host’s split view and inspector, then domain components such as metadata provenance, then complete pages such as the reader. Plugins can open whole-window examples with their own sessions. |

Layout examples use labeled content and real groups. A width ruler and presets belong on examples where changing the available space changes the arrangement. A toolbar example uses a workspace with its actual commands and selection. Overlay entries show the panel anatomy at rest and the same implementation on activation. The Gallery header and footer use public breadcrumb and pagination components. Each example pairs the rendered component with the C# expression captured at compilation. An example that hosts a full page shows that page’s construction. Include platform-supplied controls in the catalogue so reviewers can compare the same input on every platform.

The directory follows name-based lookup in daisyUI, Bootstrap’s separation of layout and forms, Tailwind’s illustrated layout pages and shadcn/ui’s separate collections of components and assembled blocks. The native renderer follows platform guidance for presentation and interaction. [daisyUI](https://daisyui.com/components/) · [Bootstrap](https://getbootstrap.com/docs/5.3/layout/grid/) · [Tailwind CSS](https://tailwindcss.com/docs/grid-template-columns) · [shadcn/ui](https://ui.shadcn.com/docs/components) · [Apple HIG](https://developer.apple.com/design/human-interface-guidelines/components)

## Development and review

The optional Gallery registers a platform-independent C# client GUI entry. Its examples and in-memory data live in the plugin. The SDK owns reusable component and document contracts. The host owns native rendering, commands and window lifetimes. Official plugins use the shared library. Third-party plugins may supply their own native views.

Run `mise -E development run demo:gallery` on macOS. The task builds a development host with Core, Storage.Sqlite and the Gallery under `.local/ui-gallery/`. Open Grid to observe reflow, search for *accordion* to find Disclosure, or open the full Reader window from Page templates. Expand **C# usage** to read and copy the implementation.

The managed catalogue check follows the links, verifies compiled examples and checks coverage of public component types. The native interaction check covers behavior that the C# contract cannot demonstrate on its own, including layout changes, activating a command and returning from a specimen window. Human review assesses discoverability, visual hierarchy and native interaction. The desktop design plates guide review of complete product windows. [Desktop guide](../../docs/development/desktop-mvp.en.md) · [Native review](../../docs/development/desktop-ui-review.en.md)
