---
status: proposed
category: architecture
---
# macOS MVP desktop design

English | [中文](2026-11-30-mvp-macos-desktop-design.zh.md)

This design describes the next macOS desktop, starting from `feat/mvp` at `b8006f2`. The deployment target is macOS 15. SwiftUI supplies system scenes and controls, with AppKit for specific native facilities. The running OS and linked SDK determine their appearance. Official plugins supply content and actions. The shared C# session owns navigation, item identity, selection and pending work. The native renderer owns layout, keyboard focus, text composition and accessibility. The six plates illustrate the proposed experience. The [desktop guide](../../docs/development/desktop-mvp.en.md) describes the running application. The [desktop architecture Note](2026-11-17-mvp-ui-comparison.en.md) describes the layer boundaries and third-party native views. [Apple HIG on designing for macOS](https://developer.apple.com/design/human-interface-guidelines/designing-for-macos)

## Workspace, windows and commands

One hierarchical sidebar groups destinations by task. Reader contains Unread, Today, All Articles and individual subscriptions. Games contains All Games, Installed, Online, Needs Match and individual sources. Unread and Needs Match can show counts. The footer identifies the workspace and its connection and provides access to Settings. An empty workspace opens on Unread or the appropriate empty state for its available capabilities. On return, restore the last section. When returning to Reader with new articles, open Unread and retain an article the user can resume. The sidebar and menus switch destinations. The column-aligned toolbar holds frequent actions for the current content. The system sidebar toggle sits beside the window controls and search occupies the trailing end. [Sidebars](https://developer.apple.com/design/human-interface-guidelines/sidebars) · [Toolbars](https://developer.apple.com/design/human-interface-guidelines/toolbars)

**Closing and quitting have distinct lifetimes.** The close button or `⌘W` closes the current window. After the last window closes, the app remains in the Dock and configured local background tasks keep running. Clicking its Dock icon reopens the workspace. Quit from the application menu or `⌘Q` cancels and drains pending work, stops the local host and releases the database. When connected to a remote workspace, quitting ends the local client.

| Menu | Principal commands |
| --- | --- |
| Application | Settings (`⌘,`), lock or sign out, Quit (`⌘Q`). |
| File | New Subscription or New Game for the active section (`⌘N`), Add Local Scan Folder (`⇧⌘O`), Close Window (`⌘W`). |
| Edit | System editing commands and search within the active section (`⌘F`). Selected article text supports Copy, Look Up and Translate. |
| View | Show or hide the sidebar (`⌥⌘S`) or inspector (`⌥⌘I`), game grid or table (`⌘1` / `⌘2`), Reload (`⌘R`). |
| Actions | Reader offers Mark Read/Unread (`M`), Mark All Read, Open Original in Browser (`⇧⌘B`) and Manage Subscriptions. Games offers Edit (`⌘E`), Identify, Auto-fill and Follow News. |
| Tools | Run Operation (`⌘K`) searches the same capability catalog as the CLI. A separate diagnostics window covers workflows, execution plans, plugins and DAO state. |

Toolbar and contextual actions share their menu commands and enablement. Commands remain discoverable when the toolbar is hidden. `⌃⇥` cycles focus through the main workspace regions. While editing or composing text, the active control handles `M`, Space and Return. Diagnostics remains available in Tools. macOS assigns the draft's `⌥⌘D` shortcut to showing or hiding the Dock, so the app leaves it to the system. [The menu bar](https://developer.apple.com/design/human-interface-guidelines/the-menu-bar) · [Apple keyboard shortcuts](https://support.apple.com/en-us/102650)

## Reader

![Reader with its source sidebar, article stream and centered reading column](2026-11-30-mvp-macos-desktop-design.assets/plate-1-reader.webp)

- **From an empty library to the first article.** An empty workspace presents one primary action, Add First Subscription. The sheet accepts a URL and optional title. Saving the subscription starts its first fetch. When articles arrive, show the list and open the first article. If the network request fails, retain the subscription, mark the source and offer Retry in the list. Explain when the RSS plugin is disabled.
- **Daily reading.** Unread articles appear in reverse publication order. Each row shows an unread indicator, source and relative time, followed by up to two lines each of title and plain-text summary. Arrow keys change articles, Space pages through the body and `M` toggles read status. Marking an article read in Unread updates the list and count while keeping the open body and scroll position until the reader moves on. Within five rows of the end, fetch the next page by cursor. Offer an inline retry on failure.
- **Search and subscription management.** `⌘F` searches titles, summaries and bodies in the current source or across all articles, including pages not yet loaded. Escape clears search and returns focus to the list. Reload, read status, Open Original and search are the frequent commands. Add a subscription from the group header or File menu. Each source offers refresh, rename, copy feed address and unsubscribe. Manage Subscriptions collects actions on stale sources.
- **Article body.** Sanitize feed HTML and map it to native paragraphs, headings, quotations, monospaced code blocks, lists and links. Apply the app's reading typography and system appearance. Discard source styles and scripts. Hovering a link reveals its destination and activating it opens the default browser. Preserve space for an image that fails to load. In-app requests for remote content follow the [third-party access policy](2026-11-26-third-party-access.en.md).

## Game library

![The library with mixed-length titles, a missing cover and the provenance inspector](2026-11-30-mvp-macos-desktop-design.assets/plate-2-games-library.webp)

An empty library offers to connect an online account or scan a local folder. Browse by cover or switch to a native table sortable by title, status, linked sources, playtime, last played and release year. Right-align playtime with monospaced digits. Filter by category or provider from the filter menu, or choose a category in the inspector. Search matches primary titles and multilingual aliases.

In a wide window, selecting a cover updates the adjacent inspector. Hiding the inspector gives its space back to the library. The inspector opens with the cover, title, aliases, total playtime and last played, with commands to edit, identify, auto-fill and follow game news. Each local installation lists its device, path and detection evidence. Each online holding identifies its account, external entry and available play history. A final section explains cross-catalog matches and the source or personal override behind each field. A correction belongs to the individual record it affects. [Game metadata and sources](2026-11-23-mvp-games.en.md)

![Metadata editing preserves the shelf and inspector and offers a per-field source reset](2026-11-30-mvp-macos-desktop-design.assets/plate-3-games-edit-sheet.webp)

| Task | Interaction |
| --- | --- |
| Edit metadata | The sheet uses trailing-aligned labels and shows personal overrides alongside upstream values. Restore Source Value clears the override so the field follows future source updates. Failure keeps other edits and reports the error inline. Closing the sheet preserves the card and inspector and returns focus to Edit. |
| Identify | Start with candidates inferred from local evidence. Switch between Steam, Bangumi and VNDB, search by the prefilled title and compare cover, original title, year and developer. Link a candidate, refresh a linked snapshot or unlink a source in place. |
| Reassign | Open the sheet from one installation or online holding. Search existing games to receive that record, or split it into a new game with its original title prefilled. Confirmation applies to the record that opened the sheet. |

## Window widths, visual hierarchy and input

![Search expansion and detail navigation in a 560 pt game window](2026-11-30-mvp-macos-desktop-design.assets/plate-4-narrow-window.webp)

![Reader and Games from narrow to ultrawide, including how each allocates extra space](2026-11-30-mvp-macos-desktop-design.assets/plate-6-responsive-spectrum.webp)

The default window is 1120 × 700 pt and the minimum is 560 × 420 pt. The following breakpoints are product decisions measured against the available window width. Native split views, inspectors, grids and search controls handle dragging, animation and focus. The renderer changes the navigation structure at the breakpoints. On expansion, restore panes that collapsed for lack of space while respecting panes the user closed. [Split views](https://developer.apple.com/design/human-interface-guidelines/split-views) · [Layout](https://developer.apple.com/design/human-interface-guidelines/layout)

| Window width | Layout and allocation of space |
| --- | --- |
| Reader ≥ 980 pt | Source sidebar, article list and body. Sidebar minimum/ideal/maximum widths are 200/210/260 pt and list widths are 280/310/380 pt. The reading pane takes the extra width. The whole pane scrolls with the scrollbar at its trailing edge. Center the text at a maximum width of 560 pt with equal surplus space and usual margins of 32 pt. |
| Reader 720 to < 980 pt | Collapse the sidebar and let the user call it up temporarily. The list takes about 280–300 pt and the body takes the remainder with 24–32 pt margins. |
| Reader 560 to < 720 pt | Show a single article list. Click or press Return to push the body, and go back without losing the reading position. Preserve the open article when returning to two columns. |
| Games ≥ 960 pt | Sidebar, shelf and optional inspector. Inspector minimum/ideal/maximum widths are 320/358/420 pt. The shelf takes additional space and adds columns. |
| Games 760 to < 960 pt | With the inspector open, collapse the sidebar first. Keep the shelf and provenance visible together. When the user has hidden the inspector, the sidebar can stay open down to 760 pt. |
| Games 560 to < 760 pt | Collapse the inspector and give the full content width to the shelf. Three covers fit at 560 pt. Double-click or press Return to push details. Back, `⌘[` or Escape restores the original card’s scroll anchor and keyboard focus. |

The plates use a 52 pt unified toolbar, 28 pt compact icons and a 36 pt sidebar footer as references. Empty, unfocused search collapses. Focus expands it and a nonempty query keeps it open. Reserve about 160–280 pt of flexible space for expanded search while keeping the sidebar toggle, view switch and sort visible. Secondary detail actions may move into More. Subscription and metadata sheets have ideal widths of 440 and 600 pt respectively and adapt to a narrow window. Center empty-state copy within the current content area at a maximum width of 360 pt. [Search fields](https://developer.apple.com/design/human-interface-guidelines/search-fields) · [Sheets](https://developer.apple.com/design/human-interface-guidelines/sheets)

Use system fonts, SF Symbols, semantic colors and native materials. Default type references are 22/29 pt for article titles, 15/24 pt for body text, 18–20 pt for inspector titles, 13/18 pt for list titles and 11–12 pt for metadata (size/line height where paired). Sidebar rows are 26–28 pt tall. Title weight distinguishes unread from read, and counts use monospaced digits. Covers are 2:3 and 156–196 pt wide with a 168 pt ideal, about 18 pt between columns, 24 pt between rows and symmetric 20–24 pt outer margins. Reserve two title lines and one status line to align cover edges across rows. Missing artwork uses the same footprint with a title and detection evidence. A fine inner stroke separates light and dark covers from their backgrounds. Follow the system accent color. Pair the semantic colors for healthy connections, offline or unverified states and destructive actions with text or symbols. Check the result with larger text, Increase Contrast and Reduce Motion. [Typography](https://developer.apple.com/design/human-interface-guidelines/typography) · [Collections](https://developer.apple.com/design/human-interface-guidelines/collections) · [Accessibility](https://developer.apple.com/design/human-interface-guidelines/accessibility)

## Settings, workspaces and available capabilities

![First launch, connection feedback and the native Settings window](2026-11-30-mvp-macos-desktop-design.assets/plate-5-onboarding-and-workspace.webp)

Settings groups Workspace & Accounts, Sources, Plugins and Storage Retention. Steam opens the default browser for OpenID and accepts a personal Web API key if the host has no configured key. Show the waiting state and Cancel in the settings row, then start the first inventory sync on success. Bangumi and VNDB accept account tokens. A system directory picker selects a local game folder. Scanning runs in the background with cancelable progress in Settings and the main window footer. Show how many games were recognized and which unreadable directories were skipped. Keep existing records. Mark changed plugin switches as taking effect on next launch and offer Restart Now. Required Core and Storage.Sqlite entries show a locked state. Cleanup that loses data explains its effect before confirmation. [Plugin lifecycle](2026-11-17-mvp-plugins.en.md)

Sign-in names the local workspace or remote host, accepts a username and password, and offers a way to switch to a local workspace. A transient disconnection shows a nonmodal banner, keeps the current account’s open article and position, disables operations requiring the server and offers Retry. An expired session offers sign-in and lets the same account resume. A change of identity reloads content under the new identity. A read-only account can read and search. Expose actions according to granted permissions and explain restricted access in Settings. Stored articles remain readable without RSS. Stored game metadata remains accessible without its provider, while the corresponding sync and lookup actions disappear. Remote workspaces expose the capabilities actually available through their connection. [Accounts and permissions](2026-11-19-mvp-account-identity.en.md)

## Six extensions to the Universal contract

The [UI component library and development gallery](2026-12-01-mvp-ui-components.en.md) proposal describes how pages compose these capabilities and how to exercise them in a native window.

| User need | Semantics shared by the plugin and framework |
| --- | --- |
| Navigate by source | Grouped child destinations with stable IDs, icon roles, counts and node actions. |
| Article stream, covers and tables | Collection presentation choices with per-item unread state, metadata, artwork or fallback evidence and sortable columns. |
| Long articles and record-level corrections | Controlled reading blocks, sections, key/value provenance and child records with their own identities and actions. |
| Edit and restore source data | Single-line, multiline, secret, choice, tag and local-folder fields. Distinguish clearing an override from entering a value. An action result may suggest a destination. |
| Identify and reassign | An open sheet can query candidates asynchronously, change the source and invoke actions on individual results. |
| Search the collection and keep reading | Send the query text, scope and cursor to the plugin. The shared session retains the active article by ID until the user changes it. |

These capabilities serve the flows above. The macOS renderer maps them to SwiftUI controls, widths and keyboard commands. Third parties retain the native-view extension. [Current SDK](../../src/LazyTuiHub.Sdk/Ui/)

## Acceptance scenarios

| Flow | Inspect in a plate, control tree or session | Confirm on a Mac |
| --- | --- | --- |
| Subscribe and read | Saving and fetching opens the first article. A failed fetch retries the saved subscription. Marking it read updates the row and count and preserves the active body and scroll anchor. | Return during Chinese text composition accepts the candidate. Select and copy article text and follow a link in the default browser. |
| Resize and search | Drag from 1720 pt to 560 pt and back. Check all four breakpoints, pane caps, centered text and manual versus automatic collapse. Essential controls stay visible and the menu still works with a hidden toolbar. | Search expands without displacing adjacent buttons, Reduce Motion changes transitions and background updates preserve input-method candidates. |
| Browse and edit games | Mix short, long and missing-cover entries. Check alignment and cover edges on both backgrounds. Record actions target the right ID. A source reset restores the upstream value and a failed save keeps the draft. | Enter details at the 40th cover in a narrow window and return. The same card remains visible and receives arrow keys. Check focus after editing, two-dimensional navigation and light/dark materials. |
| Workspace and quit | A disconnection preserves loaded content and exposes retry and permission state. Close the last window while background work continues, reopen it from the Dock and verify that quitting releases the database. | VoiceOver can move between sidebar, collection and body/inspector. A card reads as one item. Focus stays in a sheet. Errors and reconnections are announced without repeated interruptions from progress updates. |

## Implementation and review

Reader and Games share a C# session contract. Plugins provide navigation scopes, authorized counts, reading blocks, catalog provenance and record-level actions. Reader obtains source counts through the same local and HTTPS article API. A failed first fetch leaves the subscription available for retry. Settings, Run Operation and Diagnostics have independent sessions. A restored main window resumes the saved plugin page when it is available.

SwiftUI renders the workspace, reading column, inspector and sheets. An AppKit collection view manages poster selection, keyboard navigation and scrolling. Its layout fits 2:3 covers to the available width and reserves a fixed caption area. Metadata editing distinguishes personal overrides from linked values and can restore a single field. The inspector distinguishes unique dataset mappings from possible matches. Source settings show the visible game count and available actions for each account and folder.

The native review uses a temporary workspace, a loopback RSS feed, a folder scan, an offline Steam catalog and simulated Bangumi account responses. The interactive preview and the automated review use the same sample data. The cases exercise the four breakpoints, a 560 pt shelf, a 1720 pt window, alias search, keyboard navigation and a metadata sheet with a personal override. Each run saves window captures alongside the fixture database. Live input-method composition, VoiceOver, accessibility display settings and sign-in to real provider accounts require separate review. [Run the desktop review](../../docs/development/desktop-mvp.en.md)
