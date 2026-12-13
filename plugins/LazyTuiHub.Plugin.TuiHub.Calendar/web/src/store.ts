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
const KEY_SIDEBAR_WIDTH = 'sidebarWidth';
const KEY_INSPECTOR_WIDTH = 'inspectorWidth';

export const SIDEBAR_MIN_WIDTH = 204;
export const SIDEBAR_MAX_WIDTH = 340;
export const INSPECTOR_MIN_WIDTH = 276;
export const INSPECTOR_MAX_WIDTH = 440;
export const STAGE_MIN_WIDTH = 520;

const VALID_VIEWS: ReadonlySet<string> = new Set(['day', 'week', 'month', 'year']);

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
  const defaultSidebar = clampWidth(Math.round(containerWidth * 0.175), 220, 264);
  const defaultInspector = clampWidth(Math.round(containerWidth * 0.225), 296, 356);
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

interface CalendarState {
  layoutMode: CalendarLayoutMode;
  viewMode: CalendarViewMode;
  anchorDateKey: string;
  selectedOccurrence: CalendarOccurrenceItem | null;
  selectedEventName: string | null;
  searchQuery: string;
  appliedSearchQuery: string;
  lastNavKind: 'push' | 'replace';
  sidebarOpen: boolean;
  inspectorOpen: boolean;
  preferredSidebarWidth: number | null;
  preferredInspectorWidth: number | null;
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
  clearSelectedEvent(): void;
  applyRouteState(input: {
    viewMode: CalendarViewMode;
    anchorDateKey: string;
    selectedEventName: string | null;
    searchQuery: string;
  }): void;
  setSearchQuery(query: string): void;
  setAppliedSearchQuery(query: string): void;
  setSidebarOpen(open: boolean): void;
  toggleSidebar(): void;
  setInspectorOpen(open: boolean): void;
  toggleInspector(): void;
  setPreferredSidebarWidth(width: number | null): void;
  setPreferredInspectorWidth(width: number | null): void;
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

function readOptionalWidth(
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

export function createCalendarStore(storage: PluginScopedStorage): StoreApi<CalendarState> {
  const initialToday = todayDateKey();

  return createStore<CalendarState>((set, get) => ({
    layoutMode: 'wide',
    viewMode: readEnum<CalendarViewMode>(storage, KEY_VIEW_MODE, VALID_VIEWS, 'month'),
    anchorDateKey: initialToday,
    selectedOccurrence: null,
    selectedEventName: null,
    searchQuery: '',
    appliedSearchQuery: '',
    lastNavKind: 'replace',
    sidebarOpen: readBool(storage, KEY_SIDEBAR_OPEN, true),
    inspectorOpen: readBool(storage, KEY_INSPECTOR_OPEN, true),
    preferredSidebarWidth: readOptionalWidth(
      storage,
      KEY_SIDEBAR_WIDTH,
      SIDEBAR_MIN_WIDTH,
      SIDEBAR_MAX_WIDTH,
    ),
    preferredInspectorWidth: readOptionalWidth(
      storage,
      KEY_INSPECTOR_WIDTH,
      INSPECTOR_MIN_WIDTH,
      INSPECTOR_MAX_WIDTH,
    ),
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
      set({ viewMode, lastNavKind: 'push' });
    },

    goToToday() {
      set({
        anchorDateKey: todayDateKey(),
        selectedOccurrence: null,
        selectedEventName: null,
        lastNavKind: 'push',
      });
    },

    stepPeriod(direction) {
      set((state) => ({
        anchorDateKey: stepAnchorDate(state.anchorDateKey, state.viewMode, direction),
        selectedOccurrence: null,
        selectedEventName: null,
        lastNavKind: 'push',
      }));
    },

    selectDate(anchorDateKey, openInspector = false) {
      set({
        anchorDateKey,
        selectedOccurrence: null,
        selectedEventName: null,
        lastNavKind: 'push',
      });
      if (openInspector) get().setInspectorOpen(true);
    },

    drillToDay(anchorDateKey) {
      storage.set(KEY_VIEW_MODE, 'day');
      set({
        viewMode: 'day',
        anchorDateKey,
        selectedOccurrence: null,
        selectedEventName: null,
        overlaySidebarOpen: false,
        lastNavKind: 'push',
      });
    },

    drillToMonth(anchorDateKey) {
      storage.set(KEY_VIEW_MODE, 'month');
      set({
        viewMode: 'month',
        anchorDateKey,
        selectedOccurrence: null,
        selectedEventName: null,
        overlaySidebarOpen: false,
        lastNavKind: 'push',
      });
    },

    selectOccurrence(selectedOccurrence, dateKey) {
      set({
        selectedOccurrence,
        selectedEventName: selectedOccurrence ? selectedOccurrence.calendarEvent : null,
        anchorDateKey: dateKey ?? get().anchorDateKey,
        lastNavKind: 'replace',
      });
      if (selectedOccurrence) get().setInspectorOpen(true);
    },

    clearSelectedEvent() {
      set({ selectedOccurrence: null, selectedEventName: null, lastNavKind: 'replace' });
    },

    applyRouteState({ viewMode, anchorDateKey, selectedEventName, searchQuery }) {
      storage.set(KEY_VIEW_MODE, viewMode);
      set((state) => {
        const keepOcc =
          selectedEventName && state.selectedOccurrence?.calendarEvent === selectedEventName
            ? state.selectedOccurrence
            : null;
        return {
          viewMode,
          anchorDateKey,
          selectedEventName,
          selectedOccurrence: keepOcc,
          searchQuery,
          appliedSearchQuery: searchQuery,
          overlaySidebarOpen: false,
          lastNavKind: 'replace',
        };
      });
      if (selectedEventName) {
        get().setInspectorOpen(true);
      }
    },

    setSearchQuery(searchQuery) {
      set({ searchQuery, lastNavKind: 'replace' });
    },

    setAppliedSearchQuery(appliedSearchQuery) {
      set({ appliedSearchQuery, lastNavKind: 'replace' });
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

    setPreferredSidebarWidth(width) {
      if (width === null) {
        storage.remove(KEY_SIDEBAR_WIDTH);
        set({ preferredSidebarWidth: null });
        return;
      }
      const next = clampWidth(Math.round(width), SIDEBAR_MIN_WIDTH, SIDEBAR_MAX_WIDTH);
      storage.set(KEY_SIDEBAR_WIDTH, next);
      set({ preferredSidebarWidth: next });
    },

    setPreferredInspectorWidth(width) {
      if (width === null) {
        storage.remove(KEY_INSPECTOR_WIDTH);
        set({ preferredInspectorWidth: null });
        return;
      }
      const next = clampWidth(Math.round(width), INSPECTOR_MIN_WIDTH, INSPECTOR_MAX_WIDTH);
      storage.set(KEY_INSPECTOR_WIDTH, next);
      set({ preferredInspectorWidth: next });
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
