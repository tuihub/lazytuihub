import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { useStore } from 'zustand';
import { createStore, type StoreApi } from 'zustand/vanilla';
import type {
  ActiveDialog,
  GamesLayoutMode,
  MainSection,
  ShelfScope,
  ShelfSort,
  ViewMode,
} from './types';

const STORAGE_VIEW_MODE = 'viewMode';
const STORAGE_SIDEBAR_OPEN = 'sidebarOpen';
const STORAGE_INSPECTOR_OPEN = 'inspectorOpen';
const STORAGE_SIDEBAR_WIDTH = 'sidebarWidth';
const STORAGE_INSPECTOR_WIDTH = 'inspectorWidth';
const STORAGE_SORT = 'sort';

export const SIDEBAR_MIN_WIDTH = 200;
export const SIDEBAR_MAX_WIDTH = 332;
export const INSPECTOR_MIN_WIDTH = 300;
export const INSPECTOR_MAX_WIDTH = 460;
export const STAGE_MIN_WIDTH = 480;

const VALID_VIEW_MODES: ReadonlySet<string> = new Set(['grid', 'compact', 'table']);
const VALID_SORTS: ReadonlySet<string> = new Set(['Title', 'Recently played', 'Most played']);

function clampWidth(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, value));
}

export interface WidePanelWidths {
  readonly sidebarWidth: number;
  readonly inspectorWidth: number;
  readonly sidebarMaxDrag: number;
  readonly inspectorMaxDrag: number;
}

export function resolveWidePanelWidths(
  containerWidth: number,
  preferredSidebarWidth: number | null,
  preferredInspectorWidth: number | null,
  sidebarOpen: boolean,
  inspectorOpen: boolean,
): WidePanelWidths {
  const defaultSidebar = clampWidth(Math.round(containerWidth * 0.175), 216, 256);
  const defaultInspector = clampWidth(Math.round(containerWidth * 0.25), 324, 380);
  const wantLeft = clampWidth(
    preferredSidebarWidth ?? defaultSidebar,
    SIDEBAR_MIN_WIDTH,
    SIDEBAR_MAX_WIDTH,
  );
  const wantRight = clampWidth(
    preferredInspectorWidth ?? defaultInspector,
    INSPECTOR_MIN_WIDTH,
    INSPECTOR_MAX_WIDTH,
  );
  const budget = Math.max(
    SIDEBAR_MIN_WIDTH + INSPECTOR_MIN_WIDTH,
    Math.floor(containerWidth) - STAGE_MIN_WIDTH,
  );

  let sidebarWidth = wantLeft;
  let inspectorWidth = wantRight;

  if (sidebarOpen && inspectorOpen) {
    if (wantLeft + wantRight > budget) {
      const flexLeft = Math.max(0, wantLeft - SIDEBAR_MIN_WIDTH);
      const flexRight = Math.max(0, wantRight - INSPECTOR_MIN_WIDTH);
      const flexTotal = flexLeft + flexRight;
      const overflow = wantLeft + wantRight - budget;
      if (flexTotal <= 0 || overflow >= flexTotal) {
        sidebarWidth = SIDEBAR_MIN_WIDTH;
        inspectorWidth = INSPECTOR_MIN_WIDTH;
      } else {
        const ratio = overflow / flexTotal;
        sidebarWidth = clampWidth(
          Math.round(wantLeft - flexLeft * ratio),
          SIDEBAR_MIN_WIDTH,
          SIDEBAR_MAX_WIDTH,
        );
        inspectorWidth = clampWidth(
          budget - sidebarWidth,
          INSPECTOR_MIN_WIDTH,
          INSPECTOR_MAX_WIDTH,
        );
      }
    }
  } else if (sidebarOpen) {
    sidebarWidth = clampWidth(Math.min(wantLeft, budget), SIDEBAR_MIN_WIDTH, SIDEBAR_MAX_WIDTH);
  } else if (inspectorOpen) {
    inspectorWidth = clampWidth(
      Math.min(wantRight, budget),
      INSPECTOR_MIN_WIDTH,
      INSPECTOR_MAX_WIDTH,
    );
  }

  const sidebarMaxDrag = clampWidth(
    inspectorOpen ? budget - inspectorWidth : budget,
    SIDEBAR_MIN_WIDTH,
    SIDEBAR_MAX_WIDTH,
  );
  const inspectorMaxDrag = clampWidth(
    sidebarOpen ? budget - sidebarWidth : budget,
    INSPECTOR_MIN_WIDTH,
    INSPECTOR_MAX_WIDTH,
  );

  return { sidebarWidth, inspectorWidth, sidebarMaxDrag, inspectorMaxDrag };
}

interface GamesState {
  layoutMode: GamesLayoutMode;
  section: MainSection;
  scope: ShelfScope;
  connectionId: string | null;
  query: string;
  appliedQuery: string;
  category: string | null;
  provider: string | null;
  sort: ShelfSort;
  viewMode: ViewMode;
  sidebarOpen: boolean;
  inspectorOpen: boolean;
  preferredSidebarWidth: number | null;
  preferredInspectorWidth: number | null;
  overlaySidebarOpen: boolean;
  overlayInspectorOpen: boolean;
  selectedGameId: string | null;
  activeDialog: ActiveDialog | null;

  setLayoutMode(mode: GamesLayoutMode): void;
  setSection(section: MainSection): void;
  selectScope(scope: ShelfScope): void;
  selectConnection(connectionId: string | null): void;
  setQuery(query: string): void;
  setAppliedQuery(query: string): void;
  setCategory(category: string | null): void;
  setProvider(provider: string | null): void;
  setSort(sort: ShelfSort): void;
  setViewMode(viewMode: ViewMode): void;
  setSidebarOpen(open: boolean): void;
  toggleSidebar(): void;
  setInspectorOpen(open: boolean): void;
  toggleInspector(): void;
  setPreferredSidebarWidth(width: number | null): void;
  setPreferredInspectorWidth(width: number | null): void;
  closeOverlays(): void;
  selectGame(gameId: string | null, openInspector?: boolean): void;
  applyRouteState(input: {
    section: MainSection;
    scope: ShelfScope;
    connectionId: string | null;
    selectedGameId: string | null;
    query: string;
    category: string | null;
    provider: string | null;
    sort: ShelfSort;
  }): void;
  openDialog(dialog: ActiveDialog): void;
  closeDialog(): void;
  clearFilters(): void;
}

function readStoredViewMode(storage: PluginScopedStorage): ViewMode {
  const stored = storage.get<string>(STORAGE_VIEW_MODE);
  return stored && VALID_VIEW_MODES.has(stored) ? (stored as ViewMode) : 'grid';
}

function readStoredBool(storage: PluginScopedStorage, key: string, fallback: boolean): boolean {
  const stored = storage.get<boolean>(key);
  return typeof stored === 'boolean' ? stored : fallback;
}

function readStoredOptionalWidth(
  storage: PluginScopedStorage,
  key: string,
  min: number,
  max: number,
): number | null {
  const raw = storage.get<number>(key);
  return typeof raw === 'number' && Number.isFinite(raw)
    ? clampWidth(Math.round(raw), min, max)
    : null;
}

function readStoredSort(storage: PluginScopedStorage): ShelfSort {
  const stored = storage.get<string>(STORAGE_SORT);
  return stored && VALID_SORTS.has(stored) ? (stored as ShelfSort) : 'Title';
}

export function createGamesStore(storage: PluginScopedStorage): StoreApi<GamesState> {
  return createStore<GamesState>((set) => ({
    layoutMode: 'wide',
    section: 'library',
    scope: 'All',
    connectionId: null,
    query: '',
    appliedQuery: '',
    category: null,
    provider: null,
    sort: readStoredSort(storage),
    viewMode: readStoredViewMode(storage),
    sidebarOpen: readStoredBool(storage, STORAGE_SIDEBAR_OPEN, true),
    inspectorOpen: readStoredBool(storage, STORAGE_INSPECTOR_OPEN, true),
    preferredSidebarWidth: readStoredOptionalWidth(
      storage,
      STORAGE_SIDEBAR_WIDTH,
      SIDEBAR_MIN_WIDTH,
      SIDEBAR_MAX_WIDTH,
    ),
    preferredInspectorWidth: readStoredOptionalWidth(
      storage,
      STORAGE_INSPECTOR_WIDTH,
      INSPECTOR_MIN_WIDTH,
      INSPECTOR_MAX_WIDTH,
    ),
    overlaySidebarOpen: false,
    overlayInspectorOpen: false,
    selectedGameId: null,
    activeDialog: null,

    setLayoutMode(layoutMode) {
      set((state) => {
        if (state.layoutMode === layoutMode) {
          return state;
        }
        return {
          layoutMode,
          overlaySidebarOpen: false,
          overlayInspectorOpen: false,
        };
      });
    },

    setSection(section) {
      set((state) => ({
        section,
        overlaySidebarOpen: false,
        overlayInspectorOpen: section === 'sources' ? false : state.overlayInspectorOpen,
      }));
    },

    selectScope(scope) {
      set({
        section: 'library',
        scope,
        connectionId: null,
        overlaySidebarOpen: false,
      });
    },

    selectConnection(connectionId) {
      set((state) => ({
        section: 'library',
        scope: 'All',
        connectionId: state.connectionId === connectionId ? null : connectionId,
        overlaySidebarOpen: false,
      }));
    },

    setQuery(query) {
      set({ query });
    },

    setAppliedQuery(appliedQuery) {
      set({ appliedQuery });
    },

    setCategory(category) {
      set((state) => ({
        category,
        section: 'library',
        overlayInspectorOpen: state.layoutMode === 'wide' ? state.overlayInspectorOpen : false,
      }));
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

    setSidebarOpen(open) {
      set((state) => {
        if (state.layoutMode === 'wide') {
          storage.set(STORAGE_SIDEBAR_OPEN, open);
          return { sidebarOpen: open };
        }
        return {
          overlaySidebarOpen: open,
          overlayInspectorOpen: open ? false : state.overlayInspectorOpen,
        };
      });
    },

    toggleSidebar() {
      set((state) => {
        if (state.layoutMode === 'wide') {
          const next = !state.sidebarOpen;
          storage.set(STORAGE_SIDEBAR_OPEN, next);
          return { sidebarOpen: next };
        }
        const next = !state.overlaySidebarOpen;
        return {
          overlaySidebarOpen: next,
          overlayInspectorOpen: next ? false : state.overlayInspectorOpen,
        };
      });
    },

    setInspectorOpen(open) {
      set((state) => {
        if (state.layoutMode === 'wide') {
          storage.set(STORAGE_INSPECTOR_OPEN, open);
          return { inspectorOpen: open };
        }
        return {
          overlayInspectorOpen: open,
          overlaySidebarOpen: open ? false : state.overlaySidebarOpen,
        };
      });
    },

    toggleInspector() {
      set((state) => {
        if (state.layoutMode === 'wide') {
          const next = !state.inspectorOpen;
          storage.set(STORAGE_INSPECTOR_OPEN, next);
          return { inspectorOpen: next };
        }
        const next = !state.overlayInspectorOpen;
        return {
          overlayInspectorOpen: next,
          overlaySidebarOpen: next ? false : state.overlaySidebarOpen,
        };
      });
    },

    setPreferredSidebarWidth(width) {
      if (width === null) {
        storage.remove(STORAGE_SIDEBAR_WIDTH);
        set({ preferredSidebarWidth: null });
        return;
      }
      const next = clampWidth(Math.round(width), SIDEBAR_MIN_WIDTH, SIDEBAR_MAX_WIDTH);
      storage.set(STORAGE_SIDEBAR_WIDTH, next);
      set({ preferredSidebarWidth: next });
    },

    setPreferredInspectorWidth(width) {
      if (width === null) {
        storage.remove(STORAGE_INSPECTOR_WIDTH);
        set({ preferredInspectorWidth: null });
        return;
      }
      const next = clampWidth(Math.round(width), INSPECTOR_MIN_WIDTH, INSPECTOR_MAX_WIDTH);
      storage.set(STORAGE_INSPECTOR_WIDTH, next);
      set({ preferredInspectorWidth: next });
    },

    closeOverlays() {
      set({ overlaySidebarOpen: false, overlayInspectorOpen: false });
    },

    selectGame(gameId, openInspector = true) {
      set((state) => {
        if (!gameId) {
          return { selectedGameId: null };
        }
        if (state.layoutMode === 'wide') {
          const nextOpen = openInspector ? true : state.inspectorOpen;
          if (nextOpen !== state.inspectorOpen) {
            storage.set(STORAGE_INSPECTOR_OPEN, nextOpen);
          }
          return {
            selectedGameId: gameId,
            inspectorOpen: nextOpen,
          };
        }
        return {
          selectedGameId: gameId,
          overlayInspectorOpen: openInspector ? true : state.overlayInspectorOpen,
          overlaySidebarOpen: openInspector ? false : state.overlaySidebarOpen,
        };
      });
    },

    applyRouteState({
      section,
      scope,
      connectionId,
      selectedGameId,
      query,
      category,
      provider,
      sort,
    }) {
      storage.set(STORAGE_SORT, sort);
      set((state) => {
        const openGameInspector = section === 'library' && Boolean(selectedGameId);
        if (state.layoutMode === 'wide') {
          const nextInspectorOpen = openGameInspector ? true : state.inspectorOpen;
          if (nextInspectorOpen !== state.inspectorOpen) {
            storage.set(STORAGE_INSPECTOR_OPEN, nextInspectorOpen);
          }
          return {
            section,
            scope,
            connectionId,
            selectedGameId,
            query,
            appliedQuery: query,
            category,
            provider,
            sort,
            inspectorOpen: nextInspectorOpen,
            overlaySidebarOpen: false,
          };
        }
        return {
          section,
          scope,
          connectionId,
          selectedGameId,
          query,
          appliedQuery: query,
          category,
          provider,
          sort,
          overlaySidebarOpen: false,
          overlayInspectorOpen: openGameInspector,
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
        appliedQuery: '',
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
