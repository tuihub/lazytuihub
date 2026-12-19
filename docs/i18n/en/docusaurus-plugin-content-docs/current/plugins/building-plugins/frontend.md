---
title: Web Frontend Integration
description: Declare sidebar pages, implement the framework-agnostic mount(container, context) contract, bundle assets with Vite, and avoid state or CSS leaks.
sidebar_position: 2
---

The host shell is **decoupled from any UI framework**. Official plugins use React and Spectrum 2, while third-party plugins may use Vanilla TypeScript, Vue, Svelte, or React—just emit a single ESM bundle at `web/dist/index.js` (plus optional `web/dist/style.css`) exporting `mount(container, context)`.

## Declaring a Sidebar Page

Register a `DeclaredPage` inside `Configure`; the host gates sidebar visibility automatically using `RequiredReadResource`:

```csharp
registration.Pages.Add(
    new DeclaredPage(
        Id: "bookmarks",
        Title: "Bookmarks",
        Icon: "bookmark",
        RequiredReadResource: new SpaceResourceAccess(PluginProject.Id, "items", AccessMode.Read),
        Order: 50,
        LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "书签" }
    )
);
```

If your page uses the server-side directory picker (`context.browseDirectory()`), add your plugin's own `SpaceResourceAccess` to `registration.FilesystemBrowsePermissions`.

## Implementing `mount(container, context)`

When a user opens `/plugins/{pluginId}/{pageId}/*`, the host imports `/plugins/{pluginId}/assets/index.js` and calls `mount`. Theme changes, locale switches, and SSE events update your mounted instance in place rather than remounting it:

```ts
import './style.css';

export function mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle {
  const root = document.createElement('div');
  root.className = 'acme-bookmarks-root';
  root.dataset.colorScheme = context.theme.get();
  container.replaceChildren(root);

  const load = async () => {
    const data = await context.api.fetchJson<{ items: Array<{ id: string; title: string }> }>('items');
    context.setPageBadge(data.items.length || null);
    render(data.items);
  };

  const cleanups = [
    context.theme.subscribe(() => {
      root.dataset.colorScheme = context.theme.get();
    }),
    context.locale.subscribe(() => render()),
    context.navigation.subscribe(() => render()),
    context.events.subscribe('bookmark.created', () => void load()),
    context.shortcuts.register('Mod+R', (event) => {
      event.preventDefault();
      void load();
    }),
  ];

  void load();
  return {
    update: () => render(),
    unmount() {
      for (const dispose of cleanups) dispose();
      container.replaceChildren();
    },
  };
}
```

## Mount Context & Non-Obvious Behaviors

`context` keeps a stable object identity across `mount()` and `update(context)`:

```ts
export interface PluginMountContext {
  readonly pluginId: string;
  readonly pageId: string;
  readonly locale: SubscribableValue<string>;          // 'en-US' | 'zh-CN'
  readonly theme: SubscribableValue<'light' | 'dark'>;
  readonly reducedMotion: boolean;
  readonly accessEnabled: boolean;
  readonly session: PluginSessionSummary | null;
  readonly activePluginIds: readonly string[];
  readonly signal: AbortSignal;                        // Aborts on unmount, space switch, or logout
  readonly storage: PluginScopedStorage;               // get / set / remove
  readonly navigation: PluginScopedNavigation;         // path / searchParams / navigate / subscribe
  readonly shortcuts: PluginShortcutRegistry;          // register(combo, handler)
  readonly events: PluginEventStream;                  // subscribe(type, fn) / subscribeAll(fn)
  readonly api: PluginApiClient;                       // fetch / fetchJson<T>
  readonly media: PluginMediaController;               // Persistent host <audio> queue
  notify(notification: HostNotification): void;
  browseDirectory(initialPath?: string): Promise<string | null>;
  setPageBadge(count: number | null): void;
  openResource(uri: string): boolean;
}
```

Behaviors not obvious from types alone:

- **URL resolution & cancellation**: In `context.api`, paths without a leading `/` resolve to `/api/plugins/{pluginId}/`, while `/`-prefixed paths resolve against the host root (for example `/api/plugins/<otherId>/v1/...`). Auth and space headers attach automatically, and requests abort with `context.signal`.
- **Scoped storage & foreground shortcuts**: Use `context.storage` (auto-prefixed by cluster and plugin ID) instead of `window.localStorage`. `context.shortcuts` fires only while the page is foregrounded with no input control, IME session, or host modal active.
- **Cross-plugin navigation**: Pass any `lazytuihub://` URI to `context.openResource(uri)` to jump directly to a peer plugin view without hardcoding its routes.

## Vite Library Build

Configure Vite under `web/` to emit a single ESM bundle, then build the .NET project (`LazyTuiHub.Sdk` embeds `web/dist/**/*` automatically):

```js
import { resolve } from 'node:path';
import { defineConfig } from 'vite';

export default defineConfig({
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    cssCodeSplit: false,
    lib: {
      entry: resolve(process.cwd(), 'src/index.ts'),
      formats: ['es'],
      fileName: () => 'index.js',
      cssFileName: 'style',
    },
  },
});
```

```sh
cd web && npm run build
cd .. && dotnet build -c Release -p:RequireWebAssets=true
```

## Common Pitfalls

- **Scope all CSS**: Prefix selectors and CSS variables under your plugin root (such as `.acme-bookmarks-root` and `[data-color-scheme="dark"]`); never emit global resets.
- **No module-level session state**: With React, Vue, TanStack Query, Zustand, or Pinia, create fresh stores inside `mount()` and tear them down in `unmount()` so switching spaces or logging out never leaks stale data.
- **Proto3 JSON omits defaults**: Official `/v1/*` Proto3 endpoints omit `false`, `0`, `""`, `[]`, and `{}`; normalize defaults when consuming them.
