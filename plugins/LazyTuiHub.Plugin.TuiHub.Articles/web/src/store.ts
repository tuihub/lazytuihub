import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { useStore } from 'zustand';
import { createStore, type StoreApi } from 'zustand/vanilla';
import type { ActiveDialog, Article, ReaderScope } from './types';

const SCOPE_STORAGE_KEY = 'reader.scope';

interface ReaderState {
  scope: ReaderScope;
  searchInput: string;
  appliedSearch: string;
  selectedArticleName: string | null;
  pinnedArticle: Article | null;
  narrowPane: 'list' | 'detail';
  sourcesDrawerOpen: boolean;
  sidebarCollapsedByUser: boolean;
  feedErrors: Record<string, unknown>;
  refreshingFeeds: Record<string, boolean>;
  dialog: ActiveDialog;

  setScope(scope: ReaderScope): void;
  setSearchInput(value: string): void;
  setAppliedSearch(value: string): void;
  clearSearch(): void;
  selectArticle(article: Article | null, options?: { openDetail?: boolean }): void;
  syncPinnedArticle(article: Article): void;
  setNarrowPane(pane: 'list' | 'detail'): void;
  setSourcesDrawerOpen(open: boolean): void;
  toggleSourcesDrawer(): void;
  toggleWideSidebar(): void;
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

function persistScope(storage: PluginScopedStorage, scope: ReaderScope): void {
  try {
    storage.set(SCOPE_STORAGE_KEY, scope);
  } catch {
    // Ignore storage quota or serialization issues without disrupting reading.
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
    sidebarCollapsedByUser: false,
    feedErrors: {},
    refreshingFeeds: {},
    dialog: null,

    setScope(scope) {
      persistScope(storage, scope);
      set((state) => ({
        scope,
        sourcesDrawerOpen: false,
        narrowPane: 'list',
        ...(isSameScope(state.scope, scope)
          ? {}
          : { selectedArticleName: null, pinnedArticle: null }),
      }));
    },

    setSearchInput(value) {
      set({ searchInput: value });
    },

    setAppliedSearch(value) {
      set({ appliedSearch: value });
    },

    clearSearch() {
      set({ searchInput: '', appliedSearch: '' });
    },

    selectArticle(article, options) {
      if (!article) {
        set({ selectedArticleName: null, pinnedArticle: null, narrowPane: 'list' });
        return;
      }
      set({
        selectedArticleName: article.name,
        pinnedArticle: article,
        narrowPane: options?.openDetail === false ? 'list' : 'detail',
      });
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

    toggleWideSidebar() {
      set((state) => ({ sidebarCollapsedByUser: !state.sidebarCollapsedByUser }));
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
