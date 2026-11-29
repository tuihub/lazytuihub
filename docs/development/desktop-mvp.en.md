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

- **Reader** lists stored articles, filters by source and read status, opens the body as selectable text and marks an article read. **Load More** retrieves the next API page. With an RSS source installed, **Add Subscription** accepts a feed URL and an optional title. Select a source to **Fetch Articles**.
- **Games** lists local and online library entries. Filter by availability or sort by title, recent play or play time. Select a game to see its sources, installations and metadata. Add a personal game or change its title when the account has permission. Provider operations are available through **Operations**. The dedicated Games page currently uses the local workspace.
- **Operations** discovers the same typed capabilities as the CLI. Choose an operation, review its arguments and run it. Search narrows the loaded items on the current page. Command-F focuses search and Command-R reloads.

## Implement a plugin page

Register a page in the plugin’s `ClientGui` entry with `AddWorkspace<T>`. An `IWorkspacePage` implementation returns keyed items, available actions and filters, retrieves details and invokes typed business operations. Put it in the plugin's `Gui/` directory. The host supplies the destinations. The Universal session tracks selection by item ID, cancels requests after navigation, and identifies when a form should return focus to the list. SwiftUI handles the sheet, editing and keyboard focus. Use AppKit when a feature needs a native facility such as an existing plugin NSView. Embed that view with NSViewRepresentable. Preserve item keys when data moves or a progress value changes. A batch action receives the selection at invocation and may return the subset to reselect after partial success. Third-party plugins can supply their own native views. [SDK contracts](../../src/LazyTuiHub.Sdk/Ui/) · [macOS renderer](../../src/LazyTuiHub.Desktop.Mac/)

When an operation can permanently delete data, use `DataLossNotice` on its capability or page action to identify what may be lost. The sheet displays that text beside any inputs and requires an explicit choice before proceeding.

## Verify

On a Mac with a graphical session, run `mise -E development run test:appkit`. The development driver builds the product and a fixture plugin, opens the product window with a temporary workspace, and exercises a complete RSS fetch/read cycle, native sign-in and sign-out, failed and successful forms, persistent games, asynchronous selection and a plugin-owned view. Each run writes its results under `.local/appkit-review/`. The [desktop UI self-review guide](desktop-ui-review.en.md) distinguishes native checks from the previous renderer’s tests.
