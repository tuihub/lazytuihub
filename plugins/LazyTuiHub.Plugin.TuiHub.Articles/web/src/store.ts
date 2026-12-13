import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { useStore } from 'zustand';
import { createStore, type StoreApi } from 'zustand/vanilla';
import type { ActiveDialog, Article, LayoutMode, ReaderScope } from './types';

const SCOPE_STORAGE_KEY = 'reader.scope';
const SIDEBAR_OPEN_KEY = 'reader.sidebarOpen';
const SOURCES_WIDTH_KEY = 'reader.sourcesWidth';
const STREAM_WIDTH_KEY = 'reader.streamWidth';

export const SOURCES_MIN_WIDTH = 196;
export const SOURCES_MAX_WIDTH = 320;
export const STREAM_MIN_WIDTH = 268;
export const STREAM_MAX_WIDTH = 460;
export const DETAIL_MIN_WIDTH_WIDE = 420;
export const DETAIL_MIN_WIDTH_MEDIUM = 340;

function clampWidth(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, value));
}

export interface ReaderPaneWidths {
  readonly sourcesWidth: number;
  readonly streamWidth: number;
  readonly sourcesMaxDrag: number;
  readonly streamMaxDrag: number;
}

export function resolveReaderPaneWidths(
  containerWidth: number,
  layoutMode: LayoutMode,
  preferredSourcesWidth: number | null,
  preferredStreamWidth: number | null,
  sourcesOpen: boolean,
): ReaderPaneWidths {
  const defaultSources = clampWidth(Math.round(containerWidth * 0.18), 212, 252);
  const defaultStream =
    layoutMode === 'medium'
      ? clampWidth(Math.round(containerWidth * 0.39), 280, 340)
      : clampWidth(Math.round(containerWidth * 0.27), 304, 368);

  const wantSources = clampWidth(
    preferredSourcesWidth ?? defaultSources,
    SOURCES_MIN_WIDTH,
    SOURCES_MAX_WIDTH,
  );
  const wantStream = clampWidth(
    preferredStreamWidth ?? defaultStream,
    STREAM_MIN_WIDTH,
    STREAM_MAX_WIDTH,
  );

  if (layoutMode === 'medium') {
    const mediumBudget = Math.max(
      STREAM_MIN_WIDTH,
      Math.floor(containerWidth) - DETAIL_MIN_WIDTH_MEDIUM,
    );
    const streamWidth = clampWidth(
      Math.min(wantStream, mediumBudget),
      STREAM_MIN_WIDTH,
      STREAM_MAX_WIDTH,
    );
    const streamMaxDrag = clampWidth(mediumBudget, STREAM_MIN_WIDTH, STREAM_MAX_WIDTH);
    return {
      sourcesWidth: wantSources,
      streamWidth,
      sourcesMaxDrag: SOURCES_MAX_WIDTH,
      streamMaxDrag,
    };
  }

  if (layoutMode === 'narrow') {
    return {
      sourcesWidth: wantSources,
      streamWidth: wantStream,
      sourcesMaxDrag: SOURCES_MAX_WIDTH,
      streamMaxDrag: STREAM_MAX_WIDTH,
    };
  }

  const budget = Math.max(
    SOURCES_MIN_WIDTH + STREAM_MIN_WIDTH,
    Math.floor(containerWidth) - DETAIL_MIN_WIDTH_WIDE,
  );

  let sourcesWidth = wantSources;
  let streamWidth = wantStream;

  if (sourcesOpen) {
    if (wantSources + wantStream > budget) {
      const flexSources = Math.max(0, wantSources - SOURCES_MIN_WIDTH);
      const flexStream = Math.max(0, wantStream - STREAM_MIN_WIDTH);
      const flexTotal = flexSources + flexStream;
      const overflow = wantSources + wantStream - budget;
      if (flexTotal <= 0 || overflow >= flexTotal) {
        sourcesWidth = SOURCES_MIN_WIDTH;
        streamWidth = STREAM_MIN_WIDTH;
      } else {
        const ratio = overflow / flexTotal;
        sourcesWidth = clampWidth(
          Math.round(wantSources - flexSources * ratio),
          SOURCES_MIN_WIDTH,
          SOURCES_MAX_WIDTH,
        );
        streamWidth = clampWidth(budget - sourcesWidth, STREAM_MIN_WIDTH, STREAM_MAX_WIDTH);
      }
    }
  } else {
    streamWidth = clampWidth(Math.min(wantStream, budget), STREAM_MIN_WIDTH, STREAM_MAX_WIDTH);
  }

  const sourcesMaxDrag = sourcesOpen
    ? clampWidth(budget - streamWidth, SOURCES_MIN_WIDTH, SOURCES_MAX_WIDTH)
    : SOURCES_MAX_WIDTH;
  const streamMaxDrag = clampWidth(
    sourcesOpen ? budget - sourcesWidth : budget,
    STREAM_MIN_WIDTH,
    STREAM_MAX_WIDTH,
  );

  return { sourcesWidth, streamWidth, sourcesMaxDrag, streamMaxDrag };
}

interface ReaderState {
  scope: ReaderScope;
  searchInput: string;
  appliedSearch: string;
  selectedArticleName: string | null;
  pinnedArticle: Article | null;
  narrowPane: 'list' | 'detail';
  sourcesDrawerOpen: boolean;
  sidebarOpen: boolean;
  preferredSourcesWidth: number | null;
  preferredStreamWidth: number | null;
  feedErrors: Record<string, unknown>;
  refreshingFeeds: Record<string, boolean>;
  dialog: ActiveDialog;
  lastNavKind: 'push' | 'replace';

  setScope(scope: ReaderScope): void;
  setSearchInput(value: string): void;
  setAppliedSearch(value: string): void;
  clearSearch(): void;
  selectArticle(
    article: Article | null,
    options?: { openDetail?: boolean; replace?: boolean },
  ): void;
  applyRouteState(input: {
    scope: ReaderScope;
    selectedArticleName: string | null;
    query: string;
  }): void;
  syncPinnedArticle(article: Article): void;
  setNarrowPane(pane: 'list' | 'detail'): void;
  setSourcesDrawerOpen(open: boolean): void;
  toggleSourcesDrawer(): void;
  setWideSidebarOpen(open: boolean): void;
  toggleWideSidebar(): void;
  setPreferredSourcesWidth(width: number | null): void;
  setPreferredStreamWidth(width: number | null): void;
  setFeedError(source: string, error: unknown): void;
  setFeedRefreshing(source: string, refreshing: boolean): void;
  setDialog(dialog: ActiveDialog): void;
}

function isValidScope(value: unknown): value is ReaderScope {
  if (!value || typeof value !== 'object') {
    return false;
  }
  const candidate = value as Record<string, unknown>;
  if (candidate.kind === 'unread' || candidate.kind === 'today' || candidate.kind === 'all') {
    return true;
  }
  return (
    candidate.kind === 'source' &&
    typeof candidate.source === 'string' &&
    candidate.source.length > 0
  );
}

function loadInitialScope(storage: PluginScopedStorage): ReaderScope {
  try {
    const saved = storage.get<unknown>(SCOPE_STORAGE_KEY);
    if (isValidScope(saved)) {
      return saved;
    }
  } catch {
    // Fall back to Unread when storage contains unreadable data.
  }
  return { kind: 'unread' };
}

function loadStoredBool(storage: PluginScopedStorage, key: string, fallback: boolean): boolean {
  try {
    const saved = storage.get<boolean>(key);
    return typeof saved === 'boolean' ? saved : fallback;
  } catch {
    return fallback;
  }
}

function loadStoredOptionalWidth(
  storage: PluginScopedStorage,
  key: string,
  min: number,
  max: number,
): number | null {
  try {
    const raw = storage.get<number>(key);
    return typeof raw === 'number' && Number.isFinite(raw)
      ? clampWidth(Math.round(raw), min, max)
      : null;
  } catch {
    return null;
  }
}

function safeStoreSet(storage: PluginScopedStorage, key: string, value: unknown): void {
  try {
    storage.set(key, value);
  } catch {
    // Ignore storage quota or serialization issues without disrupting reading.
  }
}

function safeStoreRemove(storage: PluginScopedStorage, key: string): void {
  try {
    storage.remove(key);
  } catch {
    // Ignore storage issues without disrupting reading.
  }
}

export function isSameScope(left: ReaderScope, right: ReaderScope): boolean {
  if (left.kind !== right.kind) {
    return false;
  }
  if (left.kind === 'source' && right.kind === 'source') {
    return left.source === right.source;
  }
  return true;
}

export function createReaderStore(storage: PluginScopedStorage): StoreApi<ReaderState> {
  const initialScope = loadInitialScope(storage);

  return createStore<ReaderState>((set) => ({
    scope: initialScope,
    searchInput: '',
    appliedSearch: '',
    selectedArticleName: null,
    pinnedArticle: null,
    narrowPane: 'list',
    sourcesDrawerOpen: false,
    sidebarOpen: loadStoredBool(storage, SIDEBAR_OPEN_KEY, true),
    preferredSourcesWidth: loadStoredOptionalWidth(
      storage,
      SOURCES_WIDTH_KEY,
      SOURCES_MIN_WIDTH,
      SOURCES_MAX_WIDTH,
    ),
    preferredStreamWidth: loadStoredOptionalWidth(
      storage,
      STREAM_WIDTH_KEY,
      STREAM_MIN_WIDTH,
      STREAM_MAX_WIDTH,
    ),
    feedErrors: {},
    refreshingFeeds: {},
    dialog: null,
    lastNavKind: 'replace',

    setScope(scope) {
      safeStoreSet(storage, SCOPE_STORAGE_KEY, scope);
      set((state) => ({
        scope,
        sourcesDrawerOpen: false,
        narrowPane: 'list',
        lastNavKind: 'push',
        ...(isSameScope(state.scope, scope)
          ? {}
          : { selectedArticleName: null, pinnedArticle: null }),
      }));
    },

    setSearchInput(value) {
      set({ searchInput: value });
    },

    setAppliedSearch(value) {
      set({ appliedSearch: value, lastNavKind: 'replace' });
    },

    clearSearch() {
      set({ searchInput: '', appliedSearch: '', lastNavKind: 'replace' });
    },

    selectArticle(article, options) {
      const navKind = options?.replace ? 'replace' : 'push';
      if (!article) {
        set({
          selectedArticleName: null,
          pinnedArticle: null,
          narrowPane: 'list',
          lastNavKind: navKind,
        });
        return;
      }
      set({
        selectedArticleName: article.name,
        pinnedArticle: article,
        narrowPane: options?.openDetail === false ? 'list' : 'detail',
        lastNavKind: navKind,
      });
    },

    applyRouteState({ scope, selectedArticleName, query }) {
      safeStoreSet(storage, SCOPE_STORAGE_KEY, scope);
      set((state) => ({
        scope,
        searchInput: query,
        appliedSearch: query,
        selectedArticleName,
        pinnedArticle:
          selectedArticleName && state.pinnedArticle?.name === selectedArticleName
            ? state.pinnedArticle
            : null,
        narrowPane: selectedArticleName ? 'detail' : 'list',
        sourcesDrawerOpen: false,
        lastNavKind: 'replace',
      }));
    },

    syncPinnedArticle(article) {
      set((state) => {
        if (state.selectedArticleName !== article.name) {
          return state;
        }
        return { pinnedArticle: article };
      });
    },

    setNarrowPane(pane) {
      set({ narrowPane: pane });
    },

    setSourcesDrawerOpen(open) {
      set({ sourcesDrawerOpen: open });
    },

    toggleSourcesDrawer() {
      set((state) => ({ sourcesDrawerOpen: !state.sourcesDrawerOpen }));
    },

    setWideSidebarOpen(open) {
      safeStoreSet(storage, SIDEBAR_OPEN_KEY, open);
      set({ sidebarOpen: open });
    },

    toggleWideSidebar() {
      set((state) => {
        const next = !state.sidebarOpen;
        safeStoreSet(storage, SIDEBAR_OPEN_KEY, next);
        return { sidebarOpen: next };
      });
    },

    setPreferredSourcesWidth(width) {
      if (width === null) {
        safeStoreRemove(storage, SOURCES_WIDTH_KEY);
        set({ preferredSourcesWidth: null });
        return;
      }
      const next = clampWidth(Math.round(width), SOURCES_MIN_WIDTH, SOURCES_MAX_WIDTH);
      safeStoreSet(storage, SOURCES_WIDTH_KEY, next);
      set({ preferredSourcesWidth: next });
    },

    setPreferredStreamWidth(width) {
      if (width === null) {
        safeStoreRemove(storage, STREAM_WIDTH_KEY);
        set({ preferredStreamWidth: null });
        return;
      }
      const next = clampWidth(Math.round(width), STREAM_MIN_WIDTH, STREAM_MAX_WIDTH);
      safeStoreSet(storage, STREAM_WIDTH_KEY, next);
      set({ preferredStreamWidth: next });
    },

    setFeedError(source, error) {
      set((state) => {
        const next = { ...state.feedErrors };
        if (error !== null && error !== undefined) {
          next[source] = error;
        } else {
          delete next[source];
        }
        return { feedErrors: next };
      });
    },

    setFeedRefreshing(source, refreshing) {
      set((state) => {
        const next = { ...state.refreshingFeeds };
        if (refreshing) {
          next[source] = true;
        } else {
          delete next[source];
        }
        return { refreshingFeeds: next };
      });
    },

    setDialog(dialog) {
      set({ dialog });
    },
  }));
}

export const ReaderStoreContext = createContext<StoreApi<ReaderState> | null>(null);

export function useReaderStore<T>(selector: (state: ReaderState) => T): T {
  const store = useContext(ReaderStoreContext);
  if (!store) {
    throw new Error('ReaderStoreContext is missing.');
  }
  return useStore(store, selector);
}
