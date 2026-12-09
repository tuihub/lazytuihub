---
status: proposed
category: architecture
---
# Avalonia UI composition, cold-start designs and delivery boundaries

English | [中文](2026-12-08-mvp-avalonia-universal-ui.zh.md)

## Adopted direction

The complete Avalonia UI PRD replaces the earlier exploratory agreements for desktop layout, design switching, plugin presentation and visual compensation. Avalonia remains the only product UI foundation. UniversalUi owns reusable controls **and** the four layout scaffolds; plugins own business content, view models and operations within those slots. This is ordinary Avalonia composition, not a return to the withdrawn renderer-neutral `UiPage`/SwiftUI runtime. [Native evaluation](2026-12-07-mvp-native-ui-evaluation.en.md)

A component remains a useful iteration unit: its caller contract, defaults and lifecycle must be usable independently. Its completion does not require an unrelated plugin migration. The complete PRD delivery also includes the specified AppShell, Reader and Games journeys; component completion alone does not satisfy that larger scope. The [framework usability standard](2026-12-07-framework-usability.en.md) applies to both.

## Design lifecycle and ownership

The selected bases are Avalonia 12.1.6, FluentAvaloniaUI 3.1.0, Devolutions.AvaloniaTheme.MacOS 2026.11.5 and CCSWE.Avalonia.Material 12.2.1. Third-party theme APIs stay inside `LazyTuiHub.UniversalUi`. Its base adapters own fonts/CJK fallback, semantic colors, licensed icons and missing control states. Its components/scaffolds own design-specific composition and behavior. Business `Gui/`, connection and settings views do not contain design branches, control skins or visual compensation.

Resolve and install one design at application startup. Automatic selects MacOS on macOS, Material on Android and Fluent elsewhere; explicit selection remains independent of the host. Saving another design displays a restart-required banner. Runtime theme unloading and window replacement for design changes are removed. `RequestedThemeVariant` and reduced motion still change live. This removes the need to preserve page/modal state across a design hot swap; it does not prove arbitrary theme replacement safe.

Visual design, host integration and run support remain separate. Fluent on macOS may use Fluent action arrangement and macOS cancellation/modifier conventions together. An affirmative slot, destructive consequence, visual emphasis, initial focus and Enter default are distinct. A dialog's order is not a global sorting rule for toolbars or page actions. Actual OS services own menus, IME, clipboard, file pickers and external links.

## Framework and application responsibilities

| Owner | Adopted responsibility |
| --- | --- |
| UniversalUi | `AppShellScaffold`, `WorkspaceScaffold`, `PageScaffold`, `DrawerFormScaffold`; actions/confirmation, command groups, input/token controls, content/selection, shared images and feedback. No dependency on workspace or business models. |
| Sdk.Avalonia | One module descriptor model for local/remote workspaces, optional settings-section registration, view-model support and host-service contracts. |
| Desktop | Window-first startup, connection/authentication, workspace session lifetime, unified settings, global command palette, platform services and tracked shutdown. |
| Business plugins | Module subnavigation, data projection, small view models, typed operations and business-specific forms composed into scaffold slots. |

The framework owns the 600/840/1200-DIP width classes and the ultrawide content policy. Scaffolds own pane collapse, drawer scrims, busy-close protection, keyboard containment and useful focus return. Business views select intent and bind state instead of rewriting grid rows on resize. Preserve selected items and meaningful drafts; do not add complex subpixel scroll-restoration machinery.

AppShell reserves connection/authentication and settings. Activated and permitted plugins supply all main destinations. Workflows, Plugins and Operations move into settings; Cmd/Ctrl+K keeps the operation palette accessible. Plugin settings contributions are optional. Module instances belong to a workspace session and are released on workspace change/sign-out, not transported across replacement windows.

Local desktop launch without a database or endpoint opens connection selection. Local builds never silently open a per-user database; explicit arguments, environment or file selection choose the workspace. CI distributions retain their documented default exception. CLI/server requirements do not change. Network loss preserves loaded content with reconnect feedback; authentication expiry uses the login flow.

The implemented read-only `InspectSession` supplies startup, account settings and reconnect with the bearer session's username, effective account, expiry, ownership and explicit URI grants; its response contains no credentials. Module and settings declarations use `RequiredReadResource` for visibility through local authorization or the remote summary. Server operations still enforce permissions. Reconnect inspects the session rather than repeating an uncertain write. [Account and transport contract](2026-11-19-mvp-account-identity.en.md)

## Business delivery

Reader uses source/Unread/Today navigation, source counts, full-text search and cursor continuation. It keeps explicit read/unread changes separate from keyboard selection. Subscription creation, first fetch, rename and unsubscribe have dedicated state; unsubscribe retains collected articles. AngleSharp projects sanitized HTML into native reading blocks without JavaScript, external styles or active embedded documents. Links use the platform service and images share `RemoteImage`.

Games uses scope/source navigation, poster/list presentation, an inspector and six independent drawers: add, connect account, scan, identify, edit and reassign. Every poster keeps a 2:3 cover, fixed title/metadata slots and aligned row geometry, including missing covers and long titles. Shared interactive controls own focus/selection visuals. Field provenance, failed drafts and captured reassignment targets remain understandable. Catalog/key diagnostics may contribute settings, while routine source operations stay in Games. Executable launching and live process timing are outside this increment.

## Authoring and compensation

Use CommunityToolkit.Mvvm generated properties/commands and named dependent notifications. Inject services into view models; views use parameterless construction and compiled, typed data templates. Replace all-property broadcasts, event reentrancy flags, imperative parameter-form construction and the associated AVLN3001 suppression. Humanizer and Avalonia converters handle routine display projections. Shared image loading replaces per-plugin HTTP/bitmap caches.

The [Universal UI guide](../../docs/development/universal-ui.en.md) owns the token vocabulary, scaffold roles and agreed view/model size bounds. Business views use semantic text/color/icon resources and the closed spacing grid. Fix inaccessible focus, disabled states or unreadable text in the theme/component owner. Do not add optical-center offsets, page-local skins or pixel-noise gates to imitate a different renderer.

## Retired implementation and evidence

The cleanup removes obsolete native/DSL product remnants, duplicated Desktop theme dictionaries, `ReplaceWindow`/runtime `ReplaceTheme`, manual navigation reparenting, `RemotePage`, `AdaptivePane`, the old all-property `PageModel`, monolithic Reader/Games views and private game-image caches. It also removes the business-name-coupled `review:desktop` pixel workflow. Meaningful product behavior tests remain; independent native and framework specimens remain optional references.

The earlier [A/B prototype](../prototypes/avalonia-universal/README.en.md) established useful search, input, command and modal behavior on macOS Headless. A real macOS backend probe separately established the observed owner/focus behavior with explicit limits on OS input and assistive technology. Its design identifiers were initially mixed with host shortcut policy; later separate-host-policy cases corrected that interpretation. Those results belong to their recorded versions and paths, not the new product.

The prototype also reproduced a Material-confirmation-then-design-switch transition exception. Detaching the old page first did not fix it. An earlier same-window composition success covered only its own path. A separate pointer-confirmation teardown issue was repaired through the package's public button theme without disabling animation. These observations inform lifecycle choices; cold-start design selection does not rewrite them as successful hot-switch evidence.

Waiter supplies useful component/scaffold separation, not a universal primary-action order. Its committed dialog once consumed design-specific ordering for both designs; a later Fluent path computed the order but rendered the original actions. Toolbar primary/secondary means visible/overflow groups. Local uncommitted macOS branches were not a published baseline. [Committed dialog](https://github.com/tuihub/waiter/blob/e08d05ae47b54ae7c1c1137aee128f7c7ce03ecc/packages/universal_ui/lib/src/dialog.dart) · [Earlier ordering](https://github.com/tuihub/waiter/blob/d516ad0d3630954760629a5a4609acc9bde6e49a/lib/view/universal/dialog.dart)

## Verification boundary

The [desktop guide](../../docs/development/desktop-mvp.en.md) describes the adopted workflow; the [review guide](../../docs/development/desktop-ui-review.en.md) defines component and complete-product acceptance. Review fresh-process designs, light/dark, reduced motion and 390/720/1024/1280-DIP layouts, then connection/settings, Reader and Games journeys. Keep the existing repository checks. No prior prototype count, successful build or rendering smoke is a completion declaration for this PRD. Record actual results and remaining gaps when running the new implementation.

The current component gallery was run separately for all three designs on macOS 26.6.2 with Avalonia 12.1.6 Headless. Its final reports under `.local/universal-ui-gallery/prd-final/` passed all 26 entries across Light/Dark and four widths: 208 component/environment records and four startup checks per design. They include actual clear/token bindings, captured confirmation targets, overflow actions, drawer drafts/focus/busy protection and four-direction navigation through 32 cards. Independent review of the final Fluent source panel, MacOS narrow drawer and Material wide grid found readable content, visible drawer actions and aligned long-title cards; short gallery labels resolved the observed arbitrary word breaks in the Material rail. Reproduce through `mise -E development run test:gallery -- --design fluent` (or `macos`/`material`); the [gallery guide](../prototypes/universal-ui-gallery/README.en.md) explains its reports. This evidence covers the component gallery, not the complete product journeys. Normal macOS-window review remains incomplete because the machine was locked; native IME composition and assistive-technology behavior are not established by the Headless input driver.
