import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { useStore } from 'zustand';
import { createStore, type StoreApi } from 'zustand/vanilla';
import { stepAnchorDate, todayDateKey } from './dateUtils';
import type {
  ActiveCalendarDialog,
  CalendarLayoutMode,
  CalendarOccurrenceItem,
  CalendarViewMode,
} from './types';

const KEY_VIEW_MODE = 'viewMode';
const KEY_SIDEBAR_OPEN = 'sidebarOpen';
const KEY_INSPECTOR_OPEN = 'inspectorOpen';

const VALID_VIEWS: ReadonlySet<string> = new Set(['day', 'week', 'month', 'year']);

interface CalendarState {
  layoutMode: CalendarLayoutMode;
  viewMode: CalendarViewMode;
  anchorDateKey: string;
  selectedOccurrence: CalendarOccurrenceItem | null;
  searchQuery: string;
  sidebarOpen: boolean;
  inspectorOpen: boolean;
  overlaySidebarOpen: boolean;
  overlayInspectorOpen: boolean;
  activeDialog: ActiveCalendarDialog | null;
  dialogNonce: number;

  setLayoutMode(mode: CalendarLayoutMode): void;
  setViewMode(viewMode: CalendarViewMode): void;
  goToToday(): void;
  stepPeriod(direction: -1 | 1): void;
  selectDate(dateKey: string, openInspector?: boolean): void;
  drillToDay(dateKey: string): void;
  drillToMonth(dateKey: string): void;
  selectOccurrence(occurrence: CalendarOccurrenceItem | null, dateKey?: string): void;
  setSearchQuery(query: string): void;
  setSidebarOpen(open: boolean): void;
  toggleSidebar(): void;
  setInspectorOpen(open: boolean): void;
  toggleInspector(): void;
  closeOverlays(): void;
  openDialog(dialog: ActiveCalendarDialog): void;
  closeDialog(): void;
}

function readEnum<T extends string>(
  storage: PluginScopedStorage,
  key: string,
  allowed: ReadonlySet<string>,
  fallback: T,
): T {
  const raw = storage.get<string>(key);
  return raw && allowed.has(raw) ? (raw as T) : fallback;
}

function readBool(storage: PluginScopedStorage, key: string, fallback: boolean): boolean {
  const raw = storage.get<boolean>(key);
  return typeof raw === 'boolean' ? raw : fallback;
}

export function createCalendarStore(storage: PluginScopedStorage): StoreApi<CalendarState> {
  const initialToday = todayDateKey();

  return createStore<CalendarState>((set, get) => ({
    layoutMode: 'wide',
    viewMode: readEnum<CalendarViewMode>(storage, KEY_VIEW_MODE, VALID_VIEWS, 'month'),
    anchorDateKey: initialToday,
    selectedOccurrence: null,
    searchQuery: '',
    sidebarOpen: readBool(storage, KEY_SIDEBAR_OPEN, true),
    inspectorOpen: readBool(storage, KEY_INSPECTOR_OPEN, true),
    overlaySidebarOpen: false,
    overlayInspectorOpen: false,
    activeDialog: null,
    dialogNonce: 0,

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

    setViewMode(viewMode) {
      storage.set(KEY_VIEW_MODE, viewMode);
      set({ viewMode });
    },

    goToToday() {
      set({ anchorDateKey: todayDateKey(), selectedOccurrence: null });
    },

    stepPeriod(direction) {
      set((state) => ({
        anchorDateKey: stepAnchorDate(state.anchorDateKey, state.viewMode, direction),
        selectedOccurrence: null,
      }));
    },

    selectDate(anchorDateKey, openInspector = false) {
      set({ anchorDateKey, selectedOccurrence: null });
      if (openInspector) get().setInspectorOpen(true);
    },

    drillToDay(anchorDateKey) {
      storage.set(KEY_VIEW_MODE, 'day');
      set({ viewMode: 'day', anchorDateKey, selectedOccurrence: null, overlaySidebarOpen: false });
    },

    drillToMonth(anchorDateKey) {
      storage.set(KEY_VIEW_MODE, 'month');
      set({
        viewMode: 'month',
        anchorDateKey,
        selectedOccurrence: null,
        overlaySidebarOpen: false,
      });
    },

    selectOccurrence(selectedOccurrence, dateKey) {
      set({ selectedOccurrence, anchorDateKey: dateKey ?? get().anchorDateKey });
      if (selectedOccurrence) get().setInspectorOpen(true);
    },

    setSearchQuery(searchQuery) {
      set({ searchQuery });
    },

    setSidebarOpen(open) {
      set((state) => {
        if (state.layoutMode === 'wide') {
          storage.set(KEY_SIDEBAR_OPEN, open);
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
          storage.set(KEY_SIDEBAR_OPEN, next);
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
          storage.set(KEY_INSPECTOR_OPEN, open);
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
          storage.set(KEY_INSPECTOR_OPEN, next);
          return { inspectorOpen: next };
        }
        const next = !state.overlayInspectorOpen;
        return {
          overlayInspectorOpen: next,
          overlaySidebarOpen: next ? false : state.overlaySidebarOpen,
        };
      });
    },

    closeOverlays() {
      set({ overlaySidebarOpen: false, overlayInspectorOpen: false });
    },

    openDialog(activeDialog) {
      set((state) => ({ activeDialog, dialogNonce: state.dialogNonce + 1 }));
    },

    closeDialog() {
      set({ activeDialog: null });
    },
  }));
}

export const CalendarStoreContext = createContext<StoreApi<CalendarState> | null>(null);

export function useCalendarStore<T>(selector: (state: CalendarState) => T): T {
  const store = useContext(CalendarStoreContext);
  if (!store) {
    throw new Error('useCalendarStore must be used inside CalendarStoreContext.');
  }
  return useStore(store, selector);
}
