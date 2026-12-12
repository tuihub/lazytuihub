import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import { Content, Heading, InlineAlert, ProgressCircle, Text } from '@react-spectrum/s2';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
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
  triggerFileDownload,
} from './dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from './i18n';
import { useCalendarStore } from './store';
import type { CalDavConnectionInfo, CalendarInfo, CalendarLayoutMode } from './types';

interface CalendarWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

const WIDE_BREAKPOINT_PX = 1040;
const MEDIUM_BREAKPOINT_PX = 680;

function layoutModeForWidth(width: number): CalendarLayoutMode {
  if (width >= WIDE_BREAKPOINT_PX) {
    return 'wide';
  }
  if (width >= MEDIUM_BREAKPOINT_PX) {
    return 'medium';
  }
  return 'mobile';
}

export function CalendarWorkspace({ context, colorScheme }: CalendarWorkspaceProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const api = useMemo(() => createCalendarApi(context.api), [context.api]);
  const viewerTimeZone = useMemo(() => getLocalTimeZone(), []);
  const rootRef = useRef<HTMLDivElement | null>(null);

  const layoutMode = useCalendarStore((s) => s.layoutMode);
  const viewMode = useCalendarStore((s) => s.viewMode);
  const anchorDateKey = useCalendarStore((s) => s.anchorDateKey);
  const searchQuery = useCalendarStore((s) => s.searchQuery);
  const sidebarOpen = useCalendarStore((s) => s.sidebarOpen);
  const inspectorOpen = useCalendarStore((s) => s.inspectorOpen);
  const overlaySidebarOpen = useCalendarStore((s) => s.overlaySidebarOpen);
  const overlayInspectorOpen = useCalendarStore((s) => s.overlayInspectorOpen);
  const activeDialog = useCalendarStore((s) => s.activeDialog);

  const setLayoutMode = useCalendarStore((s) => s.setLayoutMode);
  const setViewMode = useCalendarStore((s) => s.setViewMode);
  const goToToday = useCalendarStore((s) => s.goToToday);
  const stepPeriod = useCalendarStore((s) => s.stepPeriod);
  const closeOverlays = useCalendarStore((s) => s.closeOverlays);
  const openDialog = useCalendarStore((s) => s.openDialog);

  const [busyCalendarName, setBusyCalendarName] = useState<string | null>(null);
  const [busyConnectionName, setBusyConnectionName] = useState<string | null>(null);

  // Measure container width with ResizeObserver for responsive breakpoints.
  useEffect(() => {
    const el = rootRef.current;
    if (!el) {
      return;
    }
    const updateWidth = (width: number) => {
      if (width > 0) {
        setLayoutMode(layoutModeForWidth(width));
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
  const showSidebar = isWide ? sidebarOpen : overlaySidebarOpen;
  const showInspector = isWide ? inspectorOpen : overlayInspectorOpen;
  const hasOverlayOpen = !isWide && (overlaySidebarOpen || overlayInspectorOpen);

  return (
    <div
      ref={rootRef}
      className="lth-calendar-root"
      data-layout={layoutMode}
      data-color-scheme={colorScheme}
      data-reduced-motion={context.reducedMotion ? 'true' : 'false'}
    >
      <CalendarToolbar canWrite={canWrite} onNewEvent={() => openCreateEvent()} />

      <div className="lth-cal-body">
        {hasOverlayOpen ? (
          <button
            type="button"
            className="lth-cal-overlay-backdrop"
            aria-label={t('calendar.common.close')}
            onClick={closeOverlays}
          />
        ) : null}

        {showSidebar ? (
          <CalendarSidebar
            calendars={calendars}
            connections={connections}
            canWrite={canWrite}
            activeDateDots={activeDateDots}
            busyCalendarName={busyCalendarName}
            busyConnectionName={busyConnectionName}
            isOverlay={!isWide}
            onCloseOverlay={closeOverlays}
            onToggleVisibility={(cal) => toggleVisibilityMutation.mutate(cal)}
            onRefreshCalendar={(cal) => void handleRefreshCalendar(cal)}
            onExportIcs={(cal) => void handleExportIcs(cal)}
            onSyncConnection={(conn) => void handleSyncConnection(conn)}
          />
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

        {showInspector ? (
          <CalendarInspector
            api={api}
            context={context}
            calendarsByName={calendarsByName}
            occurrencesByDate={occurrencesByDate}
            layoutMode={layoutMode}
            canWrite={canWrite}
            onCreateForDay={(dayKey) => openCreateEvent(dayKey)}
          />
        ) : null}
      </div>

      <CalendarDialogs api={api} context={context} calendars={calendars} />
    </div>
  );
}
