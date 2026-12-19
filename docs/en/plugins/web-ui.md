---
title: "Step 5: Adding a Web Page & Global Search"
description: Mount a zero-dependency Vanilla TypeScript page for DailyJournal, jump across plugins on click, and wire up Cmd/Ctrl+K Global Search.
---

In this final step, we add **Daily Journal** to the left sidebar, build a clean two-pane view where collected activity cards jump directly to their source events or articles, and make every journal searchable via `Cmd/Ctrl+K`.

## Register the Sidebar Page

First, declare a sidebar entry in `DailyJournalPlugin.Configure` via `registration.Pages` (with localized titles and a sidebar icon):

```csharp
registration.Pages.Add(
    new DeclaredPage(
        Id: "journal",
        Title: "Daily Journal",
        Icon: "book",
        RequiredReadResource: new SpaceResourceAccess(
            PluginProject.Id,
            DailyJournalStore.EntriesCollection,
            AccessMode.Read
        ),
        Order: 45,
        LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "每日总结" }
    )
);
```

Next, add a `web/` directory inside the plugin project that builds `web/dist/index.js` (and optional `web/dist/style.css`). When you build the .NET project, `LazyTuiHub.Sdk` embeds those assets into the DLL automatically and serves them when the user opens `/plugins/lazytuihub.plugin.examples.daily-journal/journal`.

## Mount a Vanilla TypeScript View

Plugins do not share a UI framework with the host. Official plugins use React + Spectrum 2, while `DailyJournal` intentionally uses **zero-dependency Vanilla TypeScript + CSS** (zero runtime entries in `web/package.json`) to show that you are free to choose plain DOM APIs, Vue, Svelte, or React.

Your entry file `web/src/index.ts` exports `mount(container, context)`. The host passes a ready-to-use `context` carrying an authenticated API client, scoped sub-routing, sidebar badges, toasts, and cross-plugin navigation:

```ts
import type { PluginMountContext, PluginMountHandle } from '@lazytuihub/plugin-contract';
import './style.css';

export function mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle {
  const root = document.createElement('div');
  root.className = 'lth-journal-root';
  container.replaceChildren(root);

  const loadEntries = async () => {
    // Relative paths without a leading "/" resolve under /api/plugins/{pluginId}/ with auth & active Space
    const response = await context.api.fetchJson<{ entries: JournalEntryDto[] }>('entries');
    entries = response.entries;
    context.setPageBadge(entries.length > 0 ? entries.length : null);
    render();
  };

  const triggerGenerate = async (date: string) => {
    const generated = await context.api.fetchJson<JournalEntryDto>(
      `entries/${encodeURIComponent(date)}:generate`,
      { method: 'POST' },
    );
    context.navigation.navigate(`/entries/${generated.date}`);
    context.notify({ tone: 'positive', title: 'Daily journal updated', description: generated.title });
  };

  render();
  void loadEntries();

  return {
    update: render,
    unmount() {
      disposeListeners();
      container.replaceChildren();
    },
  };
}
```

Remember the `resourceUri` we attached to every `JournalActivityItem` back in Step 3? Clicking any collected event or article card needs just one call to `context.openResource(...)` to jump straight into Calendar or Reader without hardcoding peer routes:

```ts
activityButton.addEventListener('click', () => {
  context.openResource(activity.resourceUri);
});
```

## React to Theme, Locale, Shortcuts, and Live Events

When the user toggles light/dark theme or language in Settings—or when the background schedule finishes generating a journal (publishing `journal.updated` from `DailyJournalGenerator` in Step 4)—the host notifies your mounted view in place without remounting:

```ts
const cleanups: Array<() => void> = [
  context.theme.subscribe(() => {
    root.dataset.colorScheme = context.theme.get();
  }),
  context.locale.subscribe(render),
  context.navigation.subscribe(() => {
    const routeDate = parseRouteDate(context.navigation.path);
    if (routeDate) {
      activeDate = routeDate;
      render();
    }
  }),
  context.events.subscribe('journal.updated', () => {
    void loadEntries();
  }),
  context.shortcuts.register('Mod+Enter', (event) => {
    event.preventDefault();
    void triggerGenerate(activeDate);
  }),
];
```

In `web/src/style.css`, scope all custom properties and rules under `.lth-journal-root` and `.lth-journal-root[data-color-scheme='dark']` so your UI adapts cleanly to the host theme without leaking global styles.

## Connect Global Search and Incoming Deep-Links

Now let's close the loop so pressing `Cmd/Ctrl+K`—or clicking the Calendar milestone we wrote in Step 3—lands directly on that day's journal entry:

1. Add `SqliteFtsIndex.CreateTableSql(PluginProject.Id, "entries_search")` to `DailyJournalStore.InitialMigration`, and call `searchIndex.Index(connection, transaction, space, draft.Date, searchText)` inside `Save`'s transaction.
2. Register `registration.ResourceLinks` (mapping `entries/{date}` to sub-route `/entries/{date}`) and `registration.Search` in `DailyJournalPlugin.Configure`:

```csharp
var pluginKey = ResourceUri.PluginKey(PluginProject.Id);
registration.ResourceLinks.Add(new(pluginKey, "entries/{date}", "journal", "/entries/{date}"));
registration.ResourceLinks.Add(new(pluginKey, "entries", "journal", ""));

registration.Search = (services, query, _) =>
    ValueTask.FromResult(
        services.GetRequiredService<DailyJournalStore>().SearchWorkspaceHits(query.Text, query.Limit)
    );
```

Everything now connects seamlessly in both directions: clicking an activity card inside `DailyJournal` jumps into `Calendar` or `Articles`, while clicking a `Calendar` milestone or a `Cmd/Ctrl+K` Global Search hit routes straight back to `/plugins/lazytuihub.plugin.examples.daily-journal/journal/entries/2026-12-19`.

## Wrap-Up and Complete Project

You have now walked through every core part of a LazyTuiHub plugin from scratch. Explore the full working source and integration test in the repository:

- Complete example plugin: `examples/LazyTuiHub.Plugin.Examples.DailyJournal/`
- End-to-end integration test: `tests/LazyTuiHub.Tests/Plugins/DailyJournalExampleTests.cs`

When you need specialized capabilities beyond a standalone feature plugin, continue to these focused guides:

- [Extending Domain Libraries & Auth SPIs](./extensions.md): Extend Games, Gallery, or Audio, or implement custom `IAuthProvider` / `IPermissionProvider` plugins.
- [Core Contracts & Advanced Reference](./reference.md): Look up URL quadrants, fine-grained `ReadScope` filtering, idempotency receipts, signed `?ticket=` media streaming, remote CLI clients, and the complete `PluginMountContext` table.
