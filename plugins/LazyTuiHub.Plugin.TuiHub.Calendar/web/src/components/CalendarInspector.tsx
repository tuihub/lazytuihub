import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  AlertDialog,
  Badge,
  Button,
  DialogContainer,
  Divider,
  Link,
  ProgressCircle,
  Text,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import CheckmarkIcon from '@react-spectrum/s2/icons/Checkmark';
import ChevronLeftIcon from '@react-spectrum/s2/icons/ChevronLeft';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import DeleteIcon from '@react-spectrum/s2/icons/Delete';
import EditIcon from '@react-spectrum/s2/icons/Edit';
import LockIcon from '@react-spectrum/s2/icons/Lock';
import OpenInIcon from '@react-spectrum/s2/icons/OpenIn';
import PluginIcon from '@react-spectrum/s2/icons/Plugin';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import type { CalendarApi } from '../api';
import {
  addDaysToKey,
  civilToKey,
  dateToKey,
  formatDateLong,
  formatDateShort,
  formatTimeShort,
  getSafeExternalUrl,
} from '../dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type {
  CalendarInfo,
  CalendarLayoutMode,
  CalendarOccurrenceItem,
  CalendarSourceKind,
} from '../types';

import { DayAgenda } from './CalendarDay';

interface CalendarInspectorProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly calendarsByName: ReadonlyMap<string, CalendarInfo>;
  readonly occurrencesByDate: ReadonlyMap<string, readonly CalendarOccurrenceItem[]>;
  readonly layoutMode: CalendarLayoutMode;
  readonly isClosing?: boolean;
  readonly canWrite: boolean;
  readonly onCreateForDay: (dateKey: string) => void;
}

function sourceLabelKey(kind: CalendarSourceKind) {
  switch (kind) {
    case 'CALDAV':
      return 'calendar.source.CALDAV' as const;
    case 'SUBSCRIPTION':
      return 'calendar.source.SUBSCRIPTION' as const;
    case 'PLUGIN':
      return 'calendar.source.PLUGIN' as const;
    default:
      return 'calendar.source.LOCAL' as const;
  }
}

export function CalendarInspector({
  api,
  context,
  calendarsByName,
  occurrencesByDate,
  layoutMode,
  isClosing = false,
  canWrite,
  onCreateForDay,
}: CalendarInspectorProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const selectedDateKey = useCalendarStore((s) => s.anchorDateKey);
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);
  const setInspectorOpen = useCalendarStore((s) => s.setInspectorOpen);
  const openDialog = useCalendarStore((s) => s.openDialog);

  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);

  const isSheet = layoutMode === 'mobile';
  const isDrawer = layoutMode === 'medium';
  const containerClass = `lth-cal-inspector${isSheet ? ' is-bottom-sheet' : isDrawer ? ' is-drawer' : ''}${isClosing ? ' is-closing' : ''}`;

  const eventQuery = useQuery({
    queryKey: ['calendar-event', selectedOccurrence?.calendarEvent ?? ''],
    queryFn: ({ signal }) => api.getEvent(selectedOccurrence?.calendarEvent ?? '', signal),
    enabled: Boolean(selectedOccurrence?.calendarEvent),
    staleTime: 15_000,
  });

  const confirmMutation = useMutation({
    mutationFn: (eventName: string) => api.confirmEvent(eventName),
    onSuccess: async (updated) => {
      queryClient.setQueryData(['calendar-event', updated.name], updated);
      if (selectedOccurrence && selectedOccurrence.calendarEvent === updated.name) {
        selectOccurrence({ ...selectedOccurrence, confirmation: updated.confirmation });
      }
      await queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] });
      context.notify({
        tone: 'positive',
        title: t('calendar.toast.eventConfirmed'),
      });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: formatCalendarError(error, t),
      });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (eventName: string) => api.deleteEvent(eventName),
    onSuccess: async () => {
      setConfirmDeleteOpen(false);
      selectOccurrence(null);
      if (layoutMode !== 'wide') {
        setInspectorOpen(false);
      }
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
      ]);
      context.notify({
        tone: 'positive',
        title: t('calendar.toast.eventDeleted'),
      });
    },
    onError: (error) => {
      setConfirmDeleteOpen(false);
      context.notify({
        tone: 'negative',
        title: formatCalendarError(error, t),
      });
    },
  });

  const dayItems = occurrencesByDate.get(selectedDateKey) ?? [];

  if (!selectedOccurrence) {
    return (
      <aside
        className={containerClass}
        inert={isClosing || undefined}
        aria-label={t('calendar.inspector.titleDay')}
      >
        {isSheet ? <div className="lth-cal-sheet-handle" aria-hidden="true" /> : null}
        <div className="lth-cal-inspector-top">
          <span className="lth-cal-inspector-kicker">{t('calendar.inspector.titleDay')}</span>
          <ActionButton
            isQuiet
            size="XS"
            aria-label={t('calendar.inspector.closeAria')}
            onPress={() => setInspectorOpen(false)}
          >
            <CloseIcon />
          </ActionButton>
        </div>

        <div className="lth-cal-inspector-scroll">
          <div className="lth-cal-inspector-day-head">
            <h2 className="lth-cal-inspector-title">{formatDateLong(selectedDateKey, locale)}</h2>
            {canWrite ? (
              <ActionButton size="S" onPress={() => onCreateForDay(selectedDateKey)}>
                <AddIcon />
                <Text>{t('calendar.inspector.addForDay')}</Text>
              </ActionButton>
            ) : null}
          </div>

          <DayAgenda items={dayItems} calendarsByName={calendarsByName} />
        </div>
      </aside>
    );
  }

  const detail = eventQuery.data;
  const calendar = calendarsByName.get(selectedOccurrence.calendar);
  const calendarName = calendar
    ? resolveCalendarDisplayName(calendar, locale)
    : selectedOccurrence.calendar;
  const summary = detail?.summary ?? selectedOccurrence.summary;
  const description = detail?.description ?? selectedOccurrence.description;
  const location = detail?.location ?? selectedOccurrence.location;
  const uri = detail?.uri ?? selectedOccurrence.uri;
  const categories = detail?.categories ?? selectedOccurrence.categories;
  const readOnly = detail?.readOnly ?? selectedOccurrence.readOnly;
  const priority = detail?.priority ?? selectedOccurrence.priority;
  const confirmation = detail?.confirmation ?? selectedOccurrence.confirmation;
  const recurrenceRule = detail?.recurrenceRule ?? '';

  const trimmedUri = uri?.trim() ?? '';
  const isInternalResourceUri = trimmedUri.startsWith('lazytuihub://');
  const safeExternalUrl = isInternalResourceUri ? null : getSafeExternalUrl(trimmedUri);

  const isRecurringInstance = selectedOccurrence.recurring || Boolean(recurrenceRule);
  const effectiveAllDay = isRecurringInstance
    ? selectedOccurrence.allDay
    : (detail?.allDay ?? selectedOccurrence.allDay);
  const approximate = !effectiveAllDay && (detail?.approximate ?? selectedOccurrence.approximate);

  const effectiveStartDate = isRecurringInstance
    ? selectedOccurrence.startDate
    : (detail?.startDate ?? selectedOccurrence.startDate);
  const effectiveEndDate = isRecurringInstance
    ? selectedOccurrence.endDate
    : (detail?.endDate ?? selectedOccurrence.endDate);
  const effectiveStartTime = isRecurringInstance
    ? selectedOccurrence.startTime
    : (detail?.startTime ?? selectedOccurrence.startTime);
  const effectiveEndTime = isRecurringInstance
    ? selectedOccurrence.endTime
    : (detail?.endTime ?? selectedOccurrence.endTime);

  const startKey = civilToKey(effectiveStartDate);
  const endKey = civilToKey(effectiveEndDate);
  const inclusiveEndKey = endKey > startKey ? addDaysToKey(endKey, -1) : startKey;

  let whenSummary: string;
  if (effectiveAllDay) {
    whenSummary =
      inclusiveEndKey > startKey
        ? `${formatDateShort(startKey, locale)} – ${formatDateShort(inclusiveEndKey, locale)} (${t('calendar.common.allDay')})`
        : `${formatDateLong(startKey, locale)} (${t('calendar.common.allDay')})`;
  } else {
    const startDateObj = new Date(effectiveStartTime);
    const endDateObj = new Date(effectiveEndTime);
    const localStartKey = Number.isNaN(startDateObj.getTime()) ? startKey : dateToKey(startDateObj);
    const localEndKey = Number.isNaN(endDateObj.getTime())
      ? inclusiveEndKey
      : dateToKey(endDateObj);
    const startClock = formatTimeShort(effectiveStartTime, locale);
    const endClock = formatTimeShort(effectiveEndTime, locale);
    const prefix = approximate ? '~' : '';
    whenSummary =
      localEndKey > localStartKey
        ? `${prefix}${formatDateShort(localStartKey, locale)} ${startClock} – ${formatDateShort(localEndKey, locale)} ${endClock}`
        : `${formatDateShort(localStartKey, locale)} · ${prefix}${startClock} – ${endClock}`;
  }

  const hasPills =
    approximate ||
    priority > 0 ||
    confirmation !== 'CONFIRMED' ||
    selectedOccurrence.recurring ||
    Boolean(recurrenceRule);

  return (
    <aside
      className={containerClass}
      inert={isClosing || undefined}
      aria-label={t('calendar.inspector.titleEvent')}
    >
      {isSheet ? <div className="lth-cal-sheet-handle" aria-hidden="true" /> : null}
      <div className="lth-cal-inspector-top">
        {!isSheet ? (
          <ActionButton isQuiet size="XS" onPress={() => selectOccurrence(null)}>
            <ChevronLeftIcon />
            <Text>{t('calendar.inspector.backToDay')}</Text>
          </ActionButton>
        ) : (
          <span className="lth-cal-inspector-kicker">{t('calendar.inspector.titleEvent')}</span>
        )}
        <ActionButton
          isQuiet
          size="XS"
          aria-label={t('calendar.inspector.closeAria')}
          onPress={() => setInspectorOpen(false)}
        >
          <CloseIcon />
        </ActionButton>
      </div>

      <div className="lth-cal-inspector-scroll">
        <div className="lth-cal-inspector-event-head">
          {hasPills ? (
            <div className="lth-cal-inspector-pills">
              {approximate ? (
                <Badge size="S" variant="neutral" fillStyle="subtle">
                  {t('calendar.common.approximate')}
                </Badge>
              ) : null}
              {priority > 0 ? (
                <Badge
                  size="S"
                  variant={priority <= 3 ? 'informative' : 'neutral'}
                  fillStyle="subtle"
                >
                  {t('calendar.inspector.priorityBadge', { priority })}
                </Badge>
              ) : null}
              {confirmation !== 'CONFIRMED' ? (
                <Badge
                  size="S"
                  variant={confirmation === 'CANCELLED' ? 'neutral' : 'notice'}
                  fillStyle="subtle"
                >
                  {t(`calendar.confirmation.${confirmation}`)}
                </Badge>
              ) : null}
              {selectedOccurrence.recurring || recurrenceRule ? (
                <Badge size="S" variant="informative" fillStyle="subtle">
                  {t('calendar.common.recurring')}
                </Badge>
              ) : null}
            </div>
          ) : null}

          <h2 className="lth-cal-inspector-title">{summary || t('calendar.common.untitled')}</h2>
        </div>

        {eventQuery.isLoading ? (
          <div className="lth-cal-inspector-loading">
            <ProgressCircle
              size="S"
              isIndeterminate
              aria-label={t('calendar.inspector.loadingEvent')}
            />
            <span>{t('calendar.inspector.loadingEvent')}</span>
          </div>
        ) : null}

        <div className="lth-cal-inspector-sections">
          <div className="lth-cal-detail-block">
            <span className="lth-cal-detail-label">{t('calendar.inspector.sectionWhen')}</span>
            <span className="lth-cal-detail-value lth-cal-tabular">{whenSummary}</span>
            {detail?.timeZone ? (
              <span className="lth-cal-detail-sub">{detail.timeZone}</span>
            ) : null}
          </div>

          {recurrenceRule ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">
                {t('calendar.inspector.sectionRecurrence')}
              </span>
              <code className="lth-cal-mono-code">{recurrenceRule}</code>
            </div>
          ) : null}

          {location ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">
                {t('calendar.inspector.sectionLocation')}
              </span>
              <span className="lth-cal-detail-value">{location}</span>
            </div>
          ) : null}

          {isInternalResourceUri ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">{t('calendar.inspector.sectionLink')}</span>
              <ActionButton
                isQuiet
                size="S"
                onPress={() => {
                  context.openResource(trimmedUri);
                }}
              >
                <OpenInIcon />
                <Text>{t('calendar.inspector.openResource')}</Text>
              </ActionButton>
            </div>
          ) : safeExternalUrl ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">{t('calendar.inspector.sectionLink')}</span>
              <Link href={safeExternalUrl} target="_blank" rel="noopener noreferrer">
                <span className="lth-cal-inline-link">
                  <OpenInIcon />
                  <span>{t('calendar.inspector.openExternal')}</span>
                </span>
              </Link>
            </div>
          ) : null}

          <Divider size="S" />

          <div className="lth-cal-detail-block">
            <span className="lth-cal-detail-label">
              {t('calendar.inspector.sectionProvenance')}
            </span>
            <div className="lth-cal-provenance-row">
              <span
                className="lth-cal-cal-dot-sm"
                style={{ backgroundColor: selectedOccurrence.calendarColor }}
                aria-hidden="true"
              />
              <span className="lth-cal-detail-value">{calendarName}</span>
            </div>
            {calendar ? (
              <span className="lth-cal-detail-sub">{t(sourceLabelKey(calendar.sourceKind))}</span>
            ) : null}
            {calendar?.sourceKind === 'PLUGIN' && calendar.ownerPluginId ? (
              <span className="lth-cal-plugin-pill">
                <PluginIcon />
                <span>
                  {t('calendar.inspector.ownerPlugin', { pluginId: calendar.ownerPluginId })}
                </span>
              </span>
            ) : null}
            {readOnly ? (
              <div className="lth-cal-readonly-banner">
                <LockIcon />
                <span>
                  {t('calendar.inspector.readOnlyHint', {
                    source: calendar
                      ? t(sourceLabelKey(calendar.sourceKind))
                      : t('calendar.common.readOnly'),
                  })}
                </span>
              </div>
            ) : null}
          </div>

          {categories.length > 0 ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">
                {t('calendar.inspector.sectionCategories')}
              </span>
              <div className="lth-cal-tag-chips">
                {categories.map((cat) => (
                  <span key={cat} className="lth-cal-tag-chip">
                    {cat}
                  </span>
                ))}
              </div>
            </div>
          ) : null}

          {description ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">{t('calendar.inspector.sectionNotes')}</span>
              <p className="lth-cal-detail-notes">{description}</p>
            </div>
          ) : null}
        </div>
      </div>

      {canWrite && !readOnly ? (
        <div className="lth-cal-inspector-footer">
          {confirmation === 'TENTATIVE' ? (
            <div className="lth-cal-inspector-footer-primary">
              <Button
                variant="accent"
                size={isSheet ? 'M' : 'S'}
                isPending={confirmMutation.isPending}
                isDisabled={deleteMutation.isPending}
                onPress={() => confirmMutation.mutate(selectedOccurrence.calendarEvent)}
              >
                <CheckmarkIcon />
                <Text>{t('calendar.inspector.confirmEvent')}</Text>
              </Button>
            </div>
          ) : null}
          <div className="lth-cal-inspector-footer-actions">
            <Button
              variant="secondary"
              size={isSheet ? 'M' : 'S'}
              isDisabled={confirmMutation.isPending || deleteMutation.isPending}
              onPress={() => {
                if (isSheet) {
                  setInspectorOpen(false);
                }
                openDialog({
                  type: 'edit-event',
                  eventName: selectedOccurrence.calendarEvent,
                });
              }}
            >
              <EditIcon />
              <Text>
                {confirmation === 'TENTATIVE'
                  ? t('calendar.common.edit')
                  : t('calendar.inspector.editEvent')}
              </Text>
            </Button>
            <Button
              variant="negative"
              size={isSheet ? 'M' : 'S'}
              isDisabled={confirmMutation.isPending || deleteMutation.isPending}
              onPress={() => setConfirmDeleteOpen(true)}
            >
              <DeleteIcon />
              <Text>
                {confirmation === 'TENTATIVE'
                  ? t('calendar.common.delete')
                  : t('calendar.inspector.deleteEvent')}
              </Text>
            </Button>
          </div>
        </div>
      ) : null}

      <DialogContainer onDismiss={() => setConfirmDeleteOpen(false)}>
        {confirmDeleteOpen ? (
          <AlertDialog
            variant="destructive"
            title={t('calendar.inspector.confirmDeleteTitle')}
            cancelLabel={t('calendar.common.cancel')}
            primaryActionLabel={t('calendar.common.delete')}
            autoFocusButton="cancel"
            isPrimaryActionDisabled={deleteMutation.isPending}
            onCancel={() => setConfirmDeleteOpen(false)}
            onPrimaryAction={() => deleteMutation.mutate(selectedOccurrence.calendarEvent)}
          >
            {t('calendar.inspector.confirmDeleteBody', {
              summary: summary || t('calendar.common.untitled'),
            })}
          </AlertDialog>
        ) : null}
      </DialogContainer>
    </aside>
  );
}
