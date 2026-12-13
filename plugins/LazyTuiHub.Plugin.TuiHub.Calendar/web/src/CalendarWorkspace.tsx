import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import { Content, Heading, InlineAlert, ProgressCircle, Text } from '@react-spectrum/s2';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import { createCalendarApi } from './api';
import { CalendarInspector } from './components/CalendarInspector';
import { CalendarSidebar } from './components/CalendarSidebar';
import { CalendarStageViewport } from './components/CalendarStageViewport';
import { CalendarToolbar } from './components/CalendarToolbar';
import { CalendarDialogs } from './components/dialogs/CalendarDialogs';
import {
  computeYearWindowRange,
  getLocalTimeZone,
  indexOccurrencesByDate,
  keyToCivil,
  todayDateKey,
  triggerFileDownload,
} from './dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from './i18n';
import { buildCalendarHref, normalizeSubHref, parseCalendarLocation } from './routing';
import {
  CalendarStoreContext,
  INSPECTOR_MIN_WIDTH,
  resolveWidePanelWidths,
  SIDEBAR_MIN_WIDTH,
  useCalendarStore,
} from './store';
import type { CalDavConnectionInfo, CalendarInfo, CalendarLayoutMode } from './types';

interface CalendarWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

const WIDE_BREAKPOINT_PX = 1040;
const MEDIUM_BREAKPOINT_PX = 680;
const OVERLAY_EXIT_MS = 200;

function layoutModeForWidth(width: number): CalendarLayoutMode {
  if (width >= WIDE_BREAKPOINT_PX) {
    return 'wide';
  }
  if (width >= MEDIUM_BREAKPOINT_PX) {
    return 'medium';
  }
  return 'mobile';
}

function useOverlayPresence(open: boolean, instant: boolean, durationMs = OVERLAY_EXIT_MS) {
  const [keptMounted, setKeptMounted] = useState(open);

  useEffect(() => {
    if (open) {
      setKeptMounted(true);
      return;
    }
    if (instant) {
      setKeptMounted(false);
      return;
    }
    const timer = window.setTimeout(() => setKeptMounted(false), durationMs);
    return () => window.clearTimeout(timer);
  }, [open, instant, durationMs]);

  const present = open || (!instant && keptMounted);
  return { present, closing: !open && present };
}

interface PanelResizerProps {
  readonly side: 'left' | 'right';
  readonly label: string;
  readonly value: number;
  readonly min: number;
  readonly max: number;
  readonly dragging: boolean;
  readonly onDraggingChange: (dragging: boolean) => void;
  readonly onChange: (next: number) => void;
  readonly onReset: () => void;
}

function PanelResizer({
  side,
  label,
  value,
  min,
  max,
  dragging,
  onDraggingChange,
  onChange,
  onReset,
}: PanelResizerProps) {
  const cleanupDragRef = useRef<(() => void) | null>(null);

  useEffect(() => {
    return () => {
      cleanupDragRef.current?.();
    };
  }, []);

  const handlePointerDown = (event: React.PointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) {
      return;
    }
    event.preventDefault();
    cleanupDragRef.current?.();

    const startX = event.clientX;
    const startWidth = value;
    const maxAtStart = max;
    const sign = (side === 'left' ? 1 : -1) * (document.dir === 'rtl' ? -1 : 1);
    onDraggingChange(true);

    const finish = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', finish);
      window.removeEventListener('pointercancel', finish);
      cleanupDragRef.current = null;
      onDraggingChange(false);
    };

    const onMove = (moveEvent: PointerEvent) => {
      const next = Math.min(
        maxAtStart,
        Math.max(min, Math.round(startWidth + (moveEvent.clientX - startX) * sign)),
      );
      onChange(next);
    };

    cleanupDragRef.current = finish;
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', finish);
    window.addEventListener('pointercancel', finish);
  };

  const handleKeyDown = (event: React.KeyboardEvent<HTMLDivElement>) => {
    const sign = (side === 'left' ? 1 : -1) * (document.dir === 'rtl' ? -1 : 1);
    const step = event.shiftKey ? 24 : 12;
    if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
      event.preventDefault();
      event.stopPropagation();
      const delta = (event.key === 'ArrowRight' ? 1 : -1) * sign * step;
      onChange(Math.min(max, Math.max(min, value + delta)));
    } else if (event.key === 'Home') {
      event.preventDefault();
      event.stopPropagation();
      onChange(min);
    } else if (event.key === 'End') {
      event.preventDefault();
      event.stopPropagation();
      onChange(max);
    } else if (event.key === 'Enter' || event.key === 'Backspace' || event.key === 'Delete') {
      event.preventDefault();
      event.stopPropagation();
      onReset();
    }
  };

  return (
    <div
      role="slider"
      tabIndex={0}
      aria-orientation="vertical"
      aria-label={label}
      aria-valuemin={min}
      aria-valuemax={max}
      aria-valuenow={value}
      className={`lth-cal-resizer is-${side}`}
      data-dragging={dragging ? 'true' : undefined}
      onPointerDown={handlePointerDown}
      onDoubleClick={onReset}
      onKeyDown={handleKeyDown}
    />
  );
}

export function CalendarWorkspace({ context, colorScheme }: CalendarWorkspaceProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const storeApi = useContext(CalendarStoreContext);
  const api = useMemo(() => createCalendarApi(context.api), [context.api]);
  const viewerTimeZone = useMemo(() => getLocalTimeZone(), []);
  const rootRef = useRef<HTMLDivElement | null>(null);

  const layoutMode = useCalendarStore((s) => s.layoutMode);
  const viewMode = useCalendarStore((s) => s.viewMode);
  const anchorDateKey = useCalendarStore((s) => s.anchorDateKey);
  const selectedEventName = useCalendarStore((s) => s.selectedEventName);
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const searchQuery = useCalendarStore((s) => s.searchQuery);
  const appliedSearchQuery = useCalendarStore((s) => s.appliedSearchQuery);
  const sidebarOpen = useCalendarStore((s) => s.sidebarOpen);
  const inspectorOpen = useCalendarStore((s) => s.inspectorOpen);
  const preferredSidebarWidth = useCalendarStore((s) => s.preferredSidebarWidth);
  const preferredInspectorWidth = useCalendarStore((s) => s.preferredInspectorWidth);
  const overlaySidebarOpen = useCalendarStore((s) => s.overlaySidebarOpen);
  const overlayInspectorOpen = useCalendarStore((s) => s.overlayInspectorOpen);
  const activeDialog = useCalendarStore((s) => s.activeDialog);

  const setLayoutMode = useCalendarStore((s) => s.setLayoutMode);
  const setViewMode = useCalendarStore((s) => s.setViewMode);
  const setAppliedSearchQuery = useCalendarStore((s) => s.setAppliedSearchQuery);
  const goToToday = useCalendarStore((s) => s.goToToday);
  const stepPeriod = useCalendarStore((s) => s.stepPeriod);
  const setPreferredSidebarWidth = useCalendarStore((s) => s.setPreferredSidebarWidth);
  const setPreferredInspectorWidth = useCalendarStore((s) => s.setPreferredInspectorWidth);
  const closeOverlays = useCalendarStore((s) => s.closeOverlays);
  const openDialog = useCalendarStore((s) => s.openDialog);

  const [containerWidth, setContainerWidth] = useState(1280);
  const [activeResizeSide, setActiveResizeSide] = useState<'left' | 'right' | null>(null);
  const [busyCalendarName, setBusyCalendarName] = useState<string | null>(null);
  const [busyConnectionName, setBusyConnectionName] = useState<string | null>(null);
  const [pendingCalendarVisibility, setPendingCalendarVisibility] = useState<string | null>(null);
  const lastSyncedHrefRef = useRef<string | null>(null);
  const mountedOnceRef = useRef(false);

  useEffect(() => {
    const trimmed = searchQuery.trim();
    if (trimmed === appliedSearchQuery) {
      return;
    }
    const timer = window.setTimeout(
      () => setAppliedSearchQuery(trimmed),
      trimmed.length === 0 ? 0 : 200,
    );
    return () => window.clearTimeout(timer);
  }, [appliedSearchQuery, searchQuery, setAppliedSearchQuery]);

  // Measure container width with ResizeObserver for responsive breakpoints and panel budgets.
  useEffect(() => {
    const el = rootRef.current;
    if (!el) {
      return;
    }
    const updateWidth = (width: number) => {
      if (width > 0) {
        const rounded = Math.round(width);
        setContainerWidth(rounded);
        setLayoutMode(layoutModeForWidth(rounded));
      }
    };
    updateWidth(el.getBoundingClientRect().width);
    if (typeof ResizeObserver === 'undefined') {
      return;
    }
    const observer = new ResizeObserver((entries) => {
      for (const entry of entries) {
        updateWidth(entry.contentRect.width);
      }
    });
    observer.observe(el);
    return () => observer.disconnect();
  }, [setLayoutMode]);

  useEffect(() => {
    if (layoutMode !== 'wide') {
      setActiveResizeSide(null);
    }
  }, [layoutMode]);

  const invalidateCalendarQueries = useCallback(() => {
    void queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar-connections'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar-event'] });
  }, [queryClient]);

  // Live SSE invalidation from backend mutations & cross-plugin ledger pushes.
  useEffect(() => {
    return context.events.subscribe('calendar.changed', () => {
      invalidateCalendarQueries();
    });
  }, [context.events, invalidateCalendarQueries]);

  const accessQuery = useQuery({
    queryKey: ['calendar-access'],
    queryFn: ({ signal }) => api.checkAccess(signal),
    staleTime: 60_000,
  });

  const calendarsQuery = useQuery({
    queryKey: ['calendar-calendars'],
    queryFn: ({ signal }) => api.listCalendars(signal),
  });

  const connectionsQuery = useQuery({
    queryKey: ['calendar-connections'],
    queryFn: ({ signal }) => api.listCalDavConnections(signal),
  });

  const canWrite = accessQuery.data?.canWrite ?? true;
  const calendars = calendarsQuery.data ?? [];
  const connections = connectionsQuery.data ?? [];

  const calendarsByName = useMemo(() => {
    const map = new Map<string, CalendarInfo>();
    for (const cal of calendars) {
      map.set(cal.name, cal);
    }
    return map;
  }, [calendars]);

  // Query one padded year window (`[Jan 1 - 7d, Dec 31 + 14d]`) with `keepPreviousData`
  // so Day <-> Week <-> Month <-> Year switching needs 0 network round-trips and 0 spinner flashes.
  const anchorYear = keyToCivil(anchorDateKey).year;
  const yearRange = useMemo(() => computeYearWindowRange(anchorYear), [anchorYear]);

  const occurrencesQuery = useQuery({
    queryKey: ['calendar-occurrences', anchorYear, viewerTimeZone, searchQuery.trim()],
    queryFn: ({ signal }) =>
      api.queryOccurrences(
        {
          rangeStartTime: yearRange.startIso,
          rangeEndTime: yearRange.endIso,
          viewerTimeZone,
          query: searchQuery,
        },
        signal,
      ),
    placeholderData: keepPreviousData,
    staleTime: 30_000,
  });

  const occurrences = occurrencesQuery.data?.occurrences ?? [];
  const truncated = Boolean(occurrencesQuery.data?.truncated);

  const occurrencesByDate = useMemo(
    () => indexOccurrencesByDate(occurrences, yearRange),
    [occurrences, yearRange],
  );
  const activeDateDots = useMemo(() => new Set(occurrencesByDate.keys()), [occurrencesByDate]);

  // Direction 1: Sync external URL (initial mount, popstate Back/Forward, Global Search, 2A sidebar reset) -> Store.
  useEffect(() => {
    if (!storeApi) {
      return;
    }
    const syncFromUrl = () => {
      const actualHref = normalizeSubHref(context.navigation.path, context.navigation.searchParams);
      if (actualHref === lastSyncedHrefRef.current) {
        return;
      }

      const defaultView = storeApi.getState().viewMode;
      const todayKey = todayDateKey();
      const parsed = parseCalendarLocation(
        context.navigation.path,
        context.navigation.searchParams,
        defaultView,
        todayKey,
      );
      mountedOnceRef.current = true;

      if (parsed.bareRoot) {
        const snapshot = {
          viewMode: defaultView,
          anchorDateKey: todayKey,
          selectedEventName: null,
          searchQuery: '',
        };
        storeApi.getState().applyRouteState(snapshot);
        const canonical = buildCalendarHref(snapshot);
        lastSyncedHrefRef.current = canonical;
        context.navigation.navigate(canonical, { replace: true });
        return;
      }

      let targetCalendar: string | null = parsed.calendarParam;
      if (!targetCalendar && parsed.selectedEventName) {
        const marker = parsed.selectedEventName.indexOf('/events/');
        if (marker > 0) {
          targetCalendar = parsed.selectedEventName.slice(0, marker);
        }
      }
      if (targetCalendar) {
        setPendingCalendarVisibility(targetCalendar);
      }

      storeApi.getState().applyRouteState(parsed);
      const canonical = buildCalendarHref(parsed);
      lastSyncedHrefRef.current = canonical;
      if (parsed.needsReplace || canonical !== actualHref) {
        context.navigation.navigate(canonical, { replace: true });
      }
    };
    syncFromUrl();
    return context.navigation.subscribe(syncFromUrl);
  }, [context.navigation, storeApi]);

  // Direction 2: Sync user-initiated Store navigation -> URL (1B: view/date push, ?event=/?q= replace).
  useEffect(() => {
    if (!mountedOnceRef.current || !storeApi) {
      return;
    }
    const nextHref = buildCalendarHref({
      viewMode,
      anchorDateKey,
      selectedEventName,
      searchQuery: appliedSearchQuery,
    });
    if (nextHref === lastSyncedHrefRef.current) {
      return;
    }
    const replace = storeApi.getState().lastNavKind === 'replace';
    lastSyncedHrefRef.current = nextHref;
    context.navigation.navigate(nextHref, { replace });
  }, [
    anchorDateKey,
    appliedSearchQuery,
    context.navigation,
    selectedEventName,
    storeApi,
    viewMode,
  ]);

  // Ensure a deep-linked calendar layer is visible when navigating from global search or a direct event link.
  useEffect(() => {
    if (!pendingCalendarVisibility) {
      return;
    }
    const target = calendarsByName.get(pendingCalendarVisibility);
    if (!target) {
      return;
    }
    if (!target.visible) {
      void api
        .updateCalendar(target.name, { visible: true })
        .then(() => {
          invalidateCalendarQueries();
        })
        .catch(() => {
          // Ignore visibility toggle failures on read-only calendars.
        });
    }
    setPendingCalendarVisibility(null);
  }, [api, calendarsByName, invalidateCalendarQueries, pendingCalendarVisibility]);

  // Hydrate the selected occurrence whenever a URL specifies ?event=... (on mount, reload, Back/Forward, or search).
  useEffect(() => {
    if (!storeApi || !selectedEventName || occurrencesQuery.isFetching) {
      return;
    }
    if (selectedOccurrence?.calendarEvent === selectedEventName) {
      return;
    }
    const matches = occurrences.filter((item) => item.calendarEvent === selectedEventName);
    if (matches.length === 0) {
      if (occurrencesQuery.isFetched && !pendingCalendarVisibility) {
        storeApi.getState().clearSelectedEvent();
      }
      return;
    }
    const byDate =
      occurrencesByDate
        .get(anchorDateKey)
        ?.find((item) => item.calendarEvent === selectedEventName) ?? null;
    const chosen = byDate ?? matches[0];
    const resolvedDateKey =
      byDate !== null
        ? anchorDateKey
        : `${String(chosen.startDate.year).padStart(4, '0')}-${String(chosen.startDate.month).padStart(2, '0')}-${String(chosen.startDate.day).padStart(2, '0')}`;
    storeApi.getState().selectOccurrence(chosen, resolvedDateKey);
  }, [
    anchorDateKey,
    occurrences,
    occurrencesByDate,
    occurrencesQuery.isFetched,
    occurrencesQuery.isFetching,
    pendingCalendarVisibility,
    selectedEventName,
    selectedOccurrence,
    storeApi,
  ]);

  const openCreateEvent = useCallback(
    (dateKey?: string, hour?: number) => {
      if (!canWrite) {
        return;
      }
      openDialog({
        type: 'create-event',
        initialDateKey: dateKey ?? anchorDateKey,
        initialHour: hour,
      });
    },
    [canWrite, openDialog, anchorDateKey],
  );

  // Dismiss overlay sidebar/inspector drawers on Escape when no modal dialog is active.
  useEffect(() => {
    if (layoutMode === 'wide' || (!overlaySidebarOpen && !overlayInspectorOpen) || activeDialog) {
      return;
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        closeOverlays();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [layoutMode, overlaySidebarOpen, overlayInspectorOpen, activeDialog, closeOverlays]);

  // Register foreground keyboard shortcuts.
  useEffect(() => {
    const unsubs = [
      context.shortcuts.register('T', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        goToToday();
      }),
      context.shortcuts.register('D', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        setViewMode('day');
      }),
      context.shortcuts.register('W', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        setViewMode('week');
      }),
      context.shortcuts.register('M', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        setViewMode('month');
      }),
      context.shortcuts.register('Y', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        setViewMode('year');
      }),
      context.shortcuts.register('ArrowLeft', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        stepPeriod(-1);
      }),
      context.shortcuts.register('ArrowRight', (event) => {
        if (activeDialog) return;
        event.preventDefault();
        stepPeriod(1);
      }),
      context.shortcuts.register('N', (event) => {
        if (activeDialog || !canWrite) return;
        event.preventDefault();
        openCreateEvent();
      }),
    ];
    return () => {
      for (const unsub of unsubs) {
        unsub();
      }
    };
  }, [
    context.shortcuts,
    activeDialog,
    canWrite,
    goToToday,
    setViewMode,
    stepPeriod,
    openCreateEvent,
  ]);

  const toggleVisibilityMutation = useMutation({
    mutationFn: (calendar: CalendarInfo) =>
      api.updateCalendar(calendar.name, { visible: !calendar.visible }),
    onSuccess: () => {
      invalidateCalendarQueries();
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: formatCalendarError(error, t),
      });
    },
  });

  const handleRefreshCalendar = useCallback(
    async (calendar: CalendarInfo) => {
      setBusyCalendarName(calendar.name);
      try {
        const result = await api.refreshCalendar(calendar.name);
        invalidateCalendarQueries();
        context.notify({
          tone: 'positive',
          title: t('calendar.toast.calendarRefreshed', {
            name: resolveCalendarDisplayName(result.calendar, locale),
          }),
          description: t('calendar.toast.calendarRefreshedDesc', {
            upserted: result.upsertedEventCount,
            removed: result.removedEventCount,
          }),
        });
      } catch (error) {
        invalidateCalendarQueries();
        context.notify({
          tone: 'negative',
          title: formatCalendarError(error, t),
        });
      } finally {
        setBusyCalendarName(null);
      }
    },
    [api, context, invalidateCalendarQueries, locale, t],
  );

  const handleExportIcs = useCallback(
    async (calendar: CalendarInfo) => {
      setBusyCalendarName(calendar.name);
      try {
        const result = await api.exportIcs(calendar.name);
        triggerFileDownload(result.icsContent, result.suggestedFilename);
        context.notify({
          tone: 'positive',
          title: t('calendar.toast.calendarExported', {
            filename: result.suggestedFilename,
          }),
        });
      } catch (error) {
        context.notify({
          tone: 'negative',
          title: formatCalendarError(error, t),
        });
      } finally {
        setBusyCalendarName(null);
      }
    },
    [api, context, t],
  );

  const handleSyncConnection = useCallback(
    async (connection: CalDavConnectionInfo) => {
      setBusyConnectionName(connection.name);
      try {
        const result = await api.syncCalDavConnection(connection.name, false);
        invalidateCalendarQueries();
        context.notify({
          tone: 'positive',
          title: t('calendar.toast.calDavSynced', {
            name: result.connection.displayName || result.connection.serverUri,
          }),
          description: t('calendar.toast.calDavSyncedDesc', {
            calendars: result.syncedCalendarCount,
            events: result.processedEventCount,
          }),
        });
      } catch (error) {
        invalidateCalendarQueries();
        context.notify({
          tone: 'negative',
          title: formatCalendarError(error, t),
        });
      } finally {
        setBusyConnectionName(null);
      }
    },
    [api, context, invalidateCalendarQueries, t],
  );

  const activeQueryError = calendarsQuery.error ?? occurrencesQuery.error;
  const isInitialLoading =
    calendarsQuery.isLoading || (occurrencesQuery.isLoading && !occurrencesQuery.data);

  const isWide = layoutMode === 'wide';
  const prefersReducedMotion =
    context.reducedMotion ||
    (typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches);

  const { sidebarWidth, inspectorWidth, sidebarMaxDrag, inspectorMaxDrag } = resolveWidePanelWidths(
    containerWidth,
    preferredSidebarWidth,
    preferredInspectorWidth,
    sidebarOpen,
    inspectorOpen,
  );

  const instantOverlay = prefersReducedMotion || isWide;
  const sidebarOverlay = useOverlayPresence(!isWide && overlaySidebarOpen, instantOverlay);
  const inspectorOverlay = useOverlayPresence(!isWide && overlayInspectorOpen, instantOverlay);
  const hasOverlayPresent = sidebarOverlay.present || inspectorOverlay.present;
  const isBackdropClosing = !(!isWide && (overlaySidebarOpen || overlayInspectorOpen));

  const sidebarElement = (isOverlay: boolean, isClosing = false) => (
    <CalendarSidebar
      calendars={calendars}
      connections={connections}
      canWrite={canWrite}
      activeDateDots={activeDateDots}
      busyCalendarName={busyCalendarName}
      busyConnectionName={busyConnectionName}
      isOverlay={isOverlay}
      isClosing={isClosing}
      onCloseOverlay={closeOverlays}
      onToggleVisibility={(cal) => toggleVisibilityMutation.mutate(cal)}
      onRefreshCalendar={(cal) => void handleRefreshCalendar(cal)}
      onExportIcs={(cal) => void handleExportIcs(cal)}
      onSyncConnection={(conn) => void handleSyncConnection(conn)}
    />
  );

  const inspectorElement = (isClosing = false) => (
    <CalendarInspector
      api={api}
      context={context}
      calendarsByName={calendarsByName}
      occurrencesByDate={occurrencesByDate}
      layoutMode={layoutMode}
      isClosing={isClosing}
      canWrite={canWrite}
      onCreateForDay={(dayKey) => openCreateEvent(dayKey)}
    />
  );

  return (
    <div
      ref={rootRef}
      className="lth-calendar-root"
      data-layout={layoutMode}
      data-color-scheme={colorScheme}
      data-reduced-motion={context.reducedMotion ? 'true' : 'false'}
      data-resizing={activeResizeSide ? 'true' : undefined}
    >
      <CalendarToolbar canWrite={canWrite} onNewEvent={() => openCreateEvent()} />

      <div className="lth-cal-body">
        {hasOverlayPresent ? (
          <button
            type="button"
            className={`lth-cal-overlay-backdrop${isBackdropClosing ? ' is-closing' : ''}`}
            aria-label={t('calendar.common.close')}
            disabled={isBackdropClosing}
            onClick={closeOverlays}
          />
        ) : null}

        {isWide ? (
          <div
            className="lth-cal-panel-slot is-left"
            data-open={sidebarOpen ? 'true' : 'false'}
            inert={!sidebarOpen}
            style={
              {
                '--panel-slot-width': sidebarOpen ? `${sidebarWidth}px` : '0px',
                '--panel-inner-width': `${sidebarWidth}px`,
              } as React.CSSProperties
            }
          >
            <div className="lth-cal-panel-clip">{sidebarElement(false)}</div>
            {sidebarOpen ? (
              <PanelResizer
                side="left"
                label={t('calendar.workspace.resizeSidebarAria')}
                value={sidebarWidth}
                min={SIDEBAR_MIN_WIDTH}
                max={sidebarMaxDrag}
                dragging={activeResizeSide === 'left'}
                onDraggingChange={(dragging) => setActiveResizeSide(dragging ? 'left' : null)}
                onChange={setPreferredSidebarWidth}
                onReset={() => setPreferredSidebarWidth(null)}
              />
            ) : null}
          </div>
        ) : sidebarOverlay.present ? (
          sidebarElement(true, sidebarOverlay.closing)
        ) : null}

        <main className="lth-cal-stage">
          {truncated ? (
            <div className="lth-cal-banner">
              <InlineAlert variant="notice" fillStyle="subtleFill">
                <Content>{t('calendar.common.truncatedNotice')}</Content>
              </InlineAlert>
            </div>
          ) : null}

          {activeQueryError ? (
            <div className="lth-cal-banner">
              <InlineAlert variant="negative" fillStyle="subtleFill">
                <Heading>{t('calendar.common.requestFailed')}</Heading>
                <Content>{formatCalendarError(activeQueryError, t)}</Content>
              </InlineAlert>
            </div>
          ) : null}

          {isInitialLoading ? (
            <div className="lth-cal-loading-center">
              <ProgressCircle isIndeterminate aria-label={t('calendar.common.loading')} />
              <Text>{t('calendar.common.loading')}</Text>
            </div>
          ) : (
            <CalendarStageViewport
              viewMode={viewMode}
              anchorDateKey={anchorDateKey}
              reducedMotion={context.reducedMotion}
              onSwipePeriod={stepPeriod}
              layoutMode={layoutMode}
              canWrite={canWrite}
              occurrencesByDate={occurrencesByDate}
              calendarsByName={calendarsByName}
              onCreate={openCreateEvent}
            />
          )}
        </main>

        {isWide ? (
          <div
            className="lth-cal-panel-slot is-right"
            data-open={inspectorOpen ? 'true' : 'false'}
            inert={!inspectorOpen}
            style={
              {
                '--panel-slot-width': inspectorOpen ? `${inspectorWidth}px` : '0px',
                '--panel-inner-width': `${inspectorWidth}px`,
              } as React.CSSProperties
            }
          >
            {inspectorOpen ? (
              <PanelResizer
                side="right"
                label={t('calendar.workspace.resizeInspectorAria')}
                value={inspectorWidth}
                min={INSPECTOR_MIN_WIDTH}
                max={inspectorMaxDrag}
                dragging={activeResizeSide === 'right'}
                onDraggingChange={(dragging) => setActiveResizeSide(dragging ? 'right' : null)}
                onChange={setPreferredInspectorWidth}
                onReset={() => setPreferredInspectorWidth(null)}
              />
            ) : null}
            <div className="lth-cal-panel-clip">{inspectorElement()}</div>
          </div>
        ) : inspectorOverlay.present ? (
          inspectorElement(inspectorOverlay.closing)
        ) : null}
      </div>

      <CalendarDialogs api={api} context={context} calendars={calendars} />
    </div>
  );
}
