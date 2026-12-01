# macOS desktop MVP

English | [中文](desktop-mvp.zh.md)

## Run

```sh
mise doctor project
mise run run:desktop
mise run run:desktop -- --database /absolute/path/to/workspace.db
mise run run:desktop -- --endpoint https://SERVER
```

Run one desktop command at a time. The mise tasks pass a workspace path under the checkout’s `.local/workspace/` directory. Local mode uses the same plugins, SQLite workspace and data-protection keys as the CLI. The window and application services share one process. Remote mode opens an HTTPS client and exposes the pages and operations available for that connection. In an authenticated workspace, sign in before opening business pages.

Run `mise -E development run setup:macos` to install the macOS workload for the pinned SDK. Install the Xcode release recorded in `.xcode-version`. Use `DEVELOPER_DIR` in `mise.local.toml` to select a particular installation. On macOS, the project doctor and native build check the selected Xcode. The build uses its macOS SDK. The desktop deployment target is macOS 15. SwiftUI supplies the system window, navigation, toolbars, search and sheets. The running OS and linked SDK determine their appearance. Windows and other desktop renderers await redesign. [Release guide](release.en.md)

## Use the workspace

- **Reader** opens on Unread. Choose Today, All Articles or a subscription in the sidebar. Add a subscription to fetch its first articles. If the fetch fails, select the saved source and refresh it. Command-F searches stored titles and content across pages. Choose Actions → Search Scope to search across sources. The list fetches the next page as you approach its end. Marking an article read keeps its body open.
- **Games** shows the local workspace’s installed and online games as a cover grid or sortable table. The inspector shows installations, account holdings, linked catalogs and personal overrides. Edit metadata, identify a game or reassign an individual record there. At compact widths, open details from the shelf and use Back to return.
- **Settings** contains workspace accounts, contributed source settings and the available plugin and storage controls. Connect provider accounts or choose a local folder in Sources. Changes to plugin enablement take effect after restart.
- **Tools → Run Operation** (Command-K) searches the same capabilities as the CLI. **Tools → Diagnostics** opens a separate window. Both keep the main window’s selection. Command-W closes a window. Reopen the workspace from the Dock. Command-Q drains work and stops the local host.

## Implement a plugin page

Register a page in the plugin’s `ClientGui` entry with `AddWorkspace<T>`. An `IWorkspacePage` implementation returns keyed items, available actions and filters, retrieves details and invokes typed business operations. Put it in the plugin's `Gui/` directory. The host supplies the destinations. The Universal session tracks selection by item ID, cancels requests after navigation, and identifies when a form should return focus to the list. SwiftUI handles the sheet, editing and keyboard focus. Use AppKit when a feature needs a native facility such as an existing plugin NSView. Embed that view with NSViewRepresentable. Preserve item keys when data moves or a progress value changes. A batch action receives the selection at invocation and may return the subset to reselect after partial success. Third-party plugins can supply their own native views. [SDK contracts](../../src/LazyTuiHub.Sdk/Ui/) · [macOS renderer](../../src/LazyTuiHub.Desktop.Mac/)

When an operation can permanently delete data, use `DataLossNotice` on its capability or page action to identify what may be lost. The sheet displays that text beside any inputs and requires an explicit choice before proceeding.

## Review Universal components

Run `mise -E development run demo:gallery` on macOS. Open **Layout → Grid** directly in the sidebar and compare 640 and 320 pt. Search by contract name (such as **UiBreadcrumbs**) or by alias (**accordion**). Open **Navigation → Toolbar** for window commands, or **Page templates → Game library** for a working library in its own window. Expand **C# usage** below a preview to read or copy the code.

Add a new component under the SDK’s `Ui/Components/<purpose>/` and put its macOS implementation under `WorkspaceUI/Components/<purpose>/`. Add a compiled example under the Gallery plugin’s `Examples/` and register it in `Catalogue`. Include examples for controls supplied by the platform. Run `mise -E development run test:gallery` for the native button, source disclosure and secondary-window interaction check. [Component library Note](../../.agents/notes/2026-12-01-mvp-ui-components.en.md)

## Verify

For a manual comparison with the plates, run `mise -E development run demo:desktop` on a Mac. Reader opens with six articles. Games combines local installations, an offline Steam catalog and a simulated Bangumi collection. Select CLANNAD to inspect the cross-catalog match, holdings and personal override. The preview uses a fresh workspace under `.local/appkit-review/`. Quit with `⌘Q` to stop the app and its local sample server.

On a Mac with a graphical session, run `mise -E development run test:appkit`. The development driver builds the product and a fixture plugin, opens the product window with a temporary workspace, and exercises a complete RSS fetch/read cycle, native sign-in and sign-out, failed and successful forms, persistent games, asynchronous selection and a plugin-owned view. Each run scans 42 local game folders and links sample metadata through an offline Steam snapshot. It writes window captures under `.local/appkit-review/run.*/`. Compare the empty workspace, Reader, game shelf, metadata sheet, compact detail, alias search, source settings and wide windows with the [six design plates](../../.agents/notes/2026-11-30-mvp-macos-desktop-design.en.md). The [desktop UI self-review guide](desktop-ui-review.en.md) distinguishes native checks from the previous renderer’s tests.
