import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { useStore } from 'zustand';
import { createStore, type StoreApi } from 'zustand/vanilla';
import type { ActiveDialog, MainSection, ShelfScope, ShelfSort, ViewMode } from './types';

const STORAGE_VIEW_MODE = 'viewMode';
const STORAGE_INSPECTOR_OPEN = 'inspectorOpen';
const STORAGE_SORT = 'sort';

const VALID_VIEW_MODES: ReadonlySet<string> = new Set(['grid', 'table']);
const VALID_SORTS: ReadonlySet<string> = new Set(['Title', 'Recently played', 'Most played']);

export interface GamesState {
  section: MainSection;
  scope: ShelfScope;
  connectionId: string | null;
  query: string;
  category: string | null;
  provider: string | null;
  sort: ShelfSort;
  viewMode: ViewMode;
  inspectorOpen: boolean;
  selectedGameId: string | null;
  activeDialog: ActiveDialog | null;

  setSection(section: MainSection): void;
  selectScope(scope: ShelfScope): void;
  selectConnection(connectionId: string | null): void;
  setQuery(query: string): void;
  setCategory(category: string | null): void;
  setProvider(provider: string | null): void;
  setSort(sort: ShelfSort): void;
  setViewMode(viewMode: ViewMode): void;
  setInspectorOpen(open: boolean): void;
  toggleInspector(): void;
  selectGame(gameId: string | null, openInspector?: boolean): void;
  openDialog(dialog: ActiveDialog): void;
  closeDialog(): void;
  clearFilters(): void;
}

function readStoredViewMode(storage: PluginScopedStorage): ViewMode {
  const stored = storage.get<string>(STORAGE_VIEW_MODE);
  return stored && VALID_VIEW_MODES.has(stored) ? (stored as ViewMode) : 'grid';
}

function readStoredInspectorOpen(storage: PluginScopedStorage): boolean {
  const stored = storage.get<boolean>(STORAGE_INSPECTOR_OPEN);
  return typeof stored === 'boolean' ? stored : true;
}

function readStoredSort(storage: PluginScopedStorage): ShelfSort {
  const stored = storage.get<string>(STORAGE_SORT);
  return stored && VALID_SORTS.has(stored) ? (stored as ShelfSort) : 'Title';
}

export function createGamesStore(storage: PluginScopedStorage): StoreApi<GamesState> {
  return createStore<GamesState>((set) => ({
    section: 'library',
    scope: 'All',
    connectionId: null,
    query: '',
    category: null,
    provider: null,
    sort: readStoredSort(storage),
    viewMode: readStoredViewMode(storage),
    inspectorOpen: readStoredInspectorOpen(storage),
    selectedGameId: null,
    activeDialog: null,

    setSection(section) {
      set({ section });
    },

    selectScope(scope) {
      set({
        section: 'library',
        scope,
        connectionId: null,
      });
    },

    selectConnection(connectionId) {
      set((state) => ({
        section: 'library',
        scope: 'All',
        connectionId: state.connectionId === connectionId ? null : connectionId,
      }));
    },

    setQuery(query) {
      set({ query });
    },

    setCategory(category) {
      set({ category, section: 'library' });
    },

    setProvider(provider) {
      set({ provider, section: 'library' });
    },

    setSort(sort) {
      storage.set(STORAGE_SORT, sort);
      set({ sort });
    },

    setViewMode(viewMode) {
      storage.set(STORAGE_VIEW_MODE, viewMode);
      set({ viewMode, section: 'library' });
    },

    setInspectorOpen(open) {
      storage.set(STORAGE_INSPECTOR_OPEN, open);
      set({ inspectorOpen: open });
    },

    toggleInspector() {
      set((state) => {
        const next = !state.inspectorOpen;
        storage.set(STORAGE_INSPECTOR_OPEN, next);
        return { inspectorOpen: next };
      });
    },

    selectGame(gameId, openInspector = true) {
      set((state) => {
        if (!gameId) {
          return { selectedGameId: null };
        }
        const nextOpen = openInspector ? true : state.inspectorOpen;
        if (nextOpen !== state.inspectorOpen) {
          storage.set(STORAGE_INSPECTOR_OPEN, nextOpen);
        }
        return {
          selectedGameId: gameId,
          inspectorOpen: nextOpen,
        };
      });
    },

    openDialog(dialog) {
      set({ activeDialog: dialog });
    },

    closeDialog() {
      set({ activeDialog: null });
    },

    clearFilters() {
      set({
        query: '',
        category: null,
        provider: null,
        connectionId: null,
        scope: 'All',
      });
    },
  }));
}

export const GamesStoreContext = createContext<StoreApi<GamesState> | null>(null);

export function useGamesStore<T>(selector: (state: GamesState) => T): T {
  const store = useContext(GamesStoreContext);
  if (!store) {
    throw new Error('useGamesStore must be used inside GamesStoreContext.');
  }
  return useStore(store, selector);
}
