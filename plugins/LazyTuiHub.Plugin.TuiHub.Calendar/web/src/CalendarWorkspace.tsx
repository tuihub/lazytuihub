import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import { Content, Heading, InlineAlert, ProgressCircle, Text } from '@react-spectrum/s2';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { createCalendarApi } from './api';
import { CalendarInspector } from './components/CalendarInspector';
import { CalendarSidebar } from './components/CalendarSidebar';
import { CalendarToolbar } from './components/CalendarToolbar';
import { DayView } from './components/DayView';
import { CalendarDialogs } from './components/dialogs/CalendarDialogs';
import { MonthView } from './components/MonthView';
import { WeekView } from './components/WeekView';
import { YearView } from './components/YearView';
import {
  addDaysToKey,
  civilToKey,
  computeQueryRange,
  getLocalTimeZone,
  minImportanceForFilter,
  semanticKindsForFilter,
  triggerFileDownload,
} from './dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from './i18n';
import { useCalendarStore } from './store';
import type { CalDavConnectionInfo, CalendarInfo } from './types';

interface CalendarWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

export function CalendarWorkspace({ context, colorScheme }: CalendarWorkspaceProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const api = useMemo(() => createCalendarApi(context.api), [context.api]);
  const viewerTimeZone = useMemo(() => getLocalTimeZone(), []);

  const viewMode = useCalendarStore((s) => s.viewMode);
  const anchorDateKey = useCalendarStore((s) => s.anchorDateKey);
  const selectedDateKey = useCalendarStore((s) => s.selectedDateKey);
  const semanticFilter = useCalendarStore((s) => s.semanticFilter);
  const importanceFilter = useCalendarStore((s) => s.importanceFilter);
  const searchQuery = useCalendarStore((s) => s.searchQuery);
  const sidebarOpen = useCalendarStore((s) => s.sidebarOpen);
  const inspectorOpen = useCalendarStore((s) => s.inspectorOpen);
  const activeDialog = useCalendarStore((s) => s.activeDialog);

  const setViewMode = useCalendarStore((s) => s.setViewMode);
  const goToToday = useCalendarStore((s) => s.goToToday);
  const stepPeriod = useCalendarStore((s) => s.stepPeriod);
  const openDialog = useCalendarStore((s) => s.openDialog);

  const [busyCalendarName, setBusyCalendarName] = useState<string | null>(null);
  const [busyConnectionName, setBusyConnectionName] = useState<string | null>(null);

  const invalidateCalendarQueries = useCallback(() => {
    void queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar-connections'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] });
    void queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] });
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

  const range = useMemo(
    () => computeQueryRange(anchorDateKey, viewMode),
    [anchorDateKey, viewMode],
  );
  const semanticKinds = useMemo(() => semanticKindsForFilter(semanticFilter), [semanticFilter]);
  const minImportance = useMemo(() => minImportanceForFilter(importanceFilter), [importanceFilter]);

  const occurrencesQuery = useQuery({
    queryKey: [
      'calendar-occurrences',
      range.startIso,
      range.endIso,
      viewerTimeZone,
      semanticFilter,
      importanceFilter,
      searchQuery.trim(),
    ],
    queryFn: ({ signal }) =>
      api.queryOccurrences(
        {
          rangeStartTime: range.startIso,
          rangeEndTime: range.endIso,
          viewerTimeZone,
          semanticKinds,
          minImportance,
          query: searchQuery,
        },
        signal,
      ),
    enabled: viewMode !== 'year',
  });

  const chronicleQuery = useQuery({
    queryKey: [
      'calendar-chronicle',
      range.startIso,
      range.endIso,
      viewerTimeZone,
      semanticFilter,
      importanceFilter,
      searchQuery.trim(),
    ],
    queryFn: ({ signal }) =>
      api.summarizeChronicle(
        {
          rangeStartTime: range.startIso,
          rangeEndTime: range.endIso,
          viewerTimeZone,
          semanticKinds,
          minImportance,
          query: searchQuery,
          highlightLimit: 300,
        },
        signal,
      ),
    enabled: viewMode === 'year',
  });

  const occurrences = occurrencesQuery.data?.occurrences ?? [];
  const truncated =
    viewMode === 'year'
      ? Boolean(chronicleQuery.data?.truncated)
      : Boolean(occurrencesQuery.data?.truncated);

  // Activity dots for the sidebar mini-month derived from active data.
  const activeDateDots = useMemo(() => {
    const dots = new Set<string>();
    if (viewMode === 'year') {
      for (const bucket of chronicleQuery.data?.dayBuckets ?? []) {
        if (bucket.totalCount > 0) {
          dots.add(bucket.dateKey);
        }
      }
    } else {
      for (const occ of occurrences) {
        let cursor = civilToKey(occ.startDate);
        const endKey = civilToKey(occ.endDate);
        dots.add(cursor);
        let guard = 0;
        while (endKey > cursor && guard < 42) {
          dots.add(cursor);
          cursor = addDaysToKey(cursor, 1);
          guard += 1;
        }
      }
    }
    return dots;
  }, [viewMode, occurrences, chronicleQuery.data]);

  const openCreateEvent = useCallback(
    (dateKey?: string, hour?: number) => {
      if (!canWrite) {
        return;
      }
      openDialog({
        type: 'create-event',
        initialDateKey: dateKey ?? selectedDateKey,
        initialHour: hour,
      });
    },
    [canWrite, openDialog, selectedDateKey],
  );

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

  const activeQueryError =
    calendarsQuery.error ?? (viewMode === 'year' ? chronicleQuery.error : occurrencesQuery.error);
  const isInitialLoading =
    calendarsQuery.isLoading ||
    (viewMode === 'year' ? chronicleQuery.isLoading : occurrencesQuery.isLoading);

  return (
    <div
      className="lth-calendar-root"
      data-color-scheme={colorScheme}
      data-reduced-motion={context.reducedMotion ? 'true' : 'false'}
    >
      <CalendarToolbar canWrite={canWrite} onNewEvent={() => openCreateEvent()} />

      <div className="lth-cal-body">
        {sidebarOpen ? (
          <CalendarSidebar
            calendars={calendars}
            connections={connections}
            canWrite={canWrite}
            activeDateDots={activeDateDots}
            busyCalendarName={busyCalendarName}
            busyConnectionName={busyConnectionName}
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
          ) : viewMode === 'day' ? (
            <DayView
              dateKey={anchorDateKey}
              occurrences={occurrences}
              canWrite={canWrite}
              onCreateAtHour={(dayKey, hour) => openCreateEvent(dayKey, hour)}
            />
          ) : viewMode === 'week' ? (
            <WeekView
              anchorDateKey={anchorDateKey}
              occurrences={occurrences}
              canWrite={canWrite}
              onCreateAtHour={(dayKey, hour) => openCreateEvent(dayKey, hour)}
            />
          ) : viewMode === 'month' ? (
            <MonthView anchorDateKey={anchorDateKey} occurrences={occurrences} />
          ) : (
            <YearView
              anchorDateKey={anchorDateKey}
              summary={chronicleQuery.data}
              calendarsByName={calendarsByName}
            />
          )}
        </main>

        {inspectorOpen ? (
          <CalendarInspector
            api={api}
            context={context}
            calendarsByName={calendarsByName}
            occurrences={
              viewMode === 'year' ? (chronicleQuery.data?.highlights ?? []) : occurrences
            }
            canWrite={canWrite}
            onCreateForDay={(dayKey) => openCreateEvent(dayKey)}
          />
        ) : null}
      </div>

      <CalendarDialogs api={api} context={context} calendars={calendars} />
    </div>
  );
}
