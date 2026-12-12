import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { useStore } from 'zustand';
import { createStore, type StoreApi } from 'zustand/vanilla';
import { stepAnchorDate, todayDateKey } from './dateUtils';
import type {
  ActiveCalendarDialog,
  CalendarOccurrenceItem,
  CalendarViewMode,
  ImportanceFilterMode,
  SemanticFilterMode,
} from './types';

const KEY_VIEW_MODE = 'viewMode';
const KEY_SEMANTIC_FILTER = 'semanticFilter';
const KEY_IMPORTANCE_FILTER = 'importanceFilter';
const KEY_SIDEBAR_OPEN = 'sidebarOpen';
const KEY_INSPECTOR_OPEN = 'inspectorOpen';

const VALID_VIEWS: ReadonlySet<string> = new Set(['day', 'week', 'month', 'year']);
const VALID_SEMANTICS: ReadonlySet<string> = new Set(['all', 'schedules', 'chronicle']);
const VALID_IMPORTANCES: ReadonlySet<string> = new Set(['all', 'NORMAL', 'HIGH', 'LANDMARK']);

interface CalendarState {
  viewMode: CalendarViewMode;
  anchorDateKey: string;
  selectedDateKey: string;
  selectedOccurrence: CalendarOccurrenceItem | null;
  semanticFilter: SemanticFilterMode;
  importanceFilter: ImportanceFilterMode;
  searchQuery: string;
  sidebarOpen: boolean;
  inspectorOpen: boolean;
  activeDialog: ActiveCalendarDialog | null;
  dialogNonce: number;

  setViewMode(viewMode: CalendarViewMode): void;
  setAnchorDateKey(dateKey: string): void;
  goToToday(): void;
  stepPeriod(direction: -1 | 1): void;
  selectDate(dateKey: string, openInspector?: boolean): void;
  drillToDay(dateKey: string): void;
  drillToMonth(dateKey: string): void;
  selectOccurrence(occurrence: CalendarOccurrenceItem | null, openInspector?: boolean): void;
  setSemanticFilter(filter: SemanticFilterMode): void;
  setImportanceFilter(filter: ImportanceFilterMode): void;
  setSearchQuery(query: string): void;
  setSidebarOpen(open: boolean): void;
  toggleSidebar(): void;
  setInspectorOpen(open: boolean): void;
  toggleInspector(): void;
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

  return createStore<CalendarState>((set) => ({
    viewMode: readEnum<CalendarViewMode>(storage, KEY_VIEW_MODE, VALID_VIEWS, 'month'),
    anchorDateKey: initialToday,
    selectedDateKey: initialToday,
    selectedOccurrence: null,
    semanticFilter: readEnum<SemanticFilterMode>(
      storage,
      KEY_SEMANTIC_FILTER,
      VALID_SEMANTICS,
      'all',
    ),
    importanceFilter: readEnum<ImportanceFilterMode>(
      storage,
      KEY_IMPORTANCE_FILTER,
      VALID_IMPORTANCES,
      'all',
    ),
    searchQuery: '',
    sidebarOpen: readBool(storage, KEY_SIDEBAR_OPEN, true),
    inspectorOpen: readBool(storage, KEY_INSPECTOR_OPEN, true),
    activeDialog: null,
    dialogNonce: 0,

    setViewMode(viewMode) {
      storage.set(KEY_VIEW_MODE, viewMode);
      set({ viewMode });
    },

    setAnchorDateKey(anchorDateKey) {
      set({ anchorDateKey, selectedDateKey: anchorDateKey });
    },

    goToToday() {
      const today = todayDateKey();
      set({ anchorDateKey: today, selectedDateKey: today });
    },

    stepPeriod(direction) {
      set((state) => {
        const next = stepAnchorDate(state.anchorDateKey, state.viewMode, direction);
        return { anchorDateKey: next, selectedDateKey: next };
      });
    },

    selectDate(dateKey, openInspector = false) {
      set((state) => {
        const nextInspector = openInspector ? true : state.inspectorOpen;
        if (nextInspector !== state.inspectorOpen) {
          storage.set(KEY_INSPECTOR_OPEN, nextInspector);
        }
        return {
          selectedDateKey: dateKey,
          anchorDateKey: dateKey,
          selectedOccurrence: null,
          inspectorOpen: nextInspector,
        };
      });
    },

    drillToDay(dateKey) {
      storage.set(KEY_VIEW_MODE, 'day');
      set({
        viewMode: 'day',
        anchorDateKey: dateKey,
        selectedDateKey: dateKey,
        selectedOccurrence: null,
      });
    },

    drillToMonth(dateKey) {
      storage.set(KEY_VIEW_MODE, 'month');
      set({
        viewMode: 'month',
        anchorDateKey: dateKey,
        selectedDateKey: dateKey,
        selectedOccurrence: null,
      });
    },

    selectOccurrence(occurrence, openInspector = true) {
      set((state) => {
        if (!occurrence) {
          return { selectedOccurrence: null };
        }
        const nextInspector = openInspector ? true : state.inspectorOpen;
        if (nextInspector !== state.inspectorOpen) {
          storage.set(KEY_INSPECTOR_OPEN, nextInspector);
        }
        return {
          selectedOccurrence: occurrence,
          inspectorOpen: nextInspector,
        };
      });
    },

    setSemanticFilter(semanticFilter) {
      storage.set(KEY_SEMANTIC_FILTER, semanticFilter);
      set({ semanticFilter });
    },

    setImportanceFilter(importanceFilter) {
      storage.set(KEY_IMPORTANCE_FILTER, importanceFilter);
      set({ importanceFilter });
    },

    setSearchQuery(searchQuery) {
      set({ searchQuery });
    },

    setSidebarOpen(sidebarOpen) {
      storage.set(KEY_SIDEBAR_OPEN, sidebarOpen);
      set({ sidebarOpen });
    },

    toggleSidebar() {
      set((state) => {
        const next = !state.sidebarOpen;
        storage.set(KEY_SIDEBAR_OPEN, next);
        return { sidebarOpen: next };
      });
    },

    setInspectorOpen(inspectorOpen) {
      storage.set(KEY_INSPECTOR_OPEN, inspectorOpen);
      set({ inspectorOpen });
    },

    toggleInspector() {
      set((state) => {
        const next = !state.inspectorOpen;
        storage.set(KEY_INSPECTOR_OPEN, next);
        return { inspectorOpen: next };
      });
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
