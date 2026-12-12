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
import ChevronLeftIcon from '@react-spectrum/s2/icons/ChevronLeft';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import DeleteIcon from '@react-spectrum/s2/icons/Delete';
import EditIcon from '@react-spectrum/s2/icons/Edit';
import FlagIcon from '@react-spectrum/s2/icons/Flag';
import LockIcon from '@react-spectrum/s2/icons/Lock';
import OpenInIcon from '@react-spectrum/s2/icons/OpenIn';
import PluginIcon from '@react-spectrum/s2/icons/Plugin';
import StarFilledIcon from '@react-spectrum/s2/icons/StarFilled';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import type { CalendarApi } from '../api';
import {
  addDaysToKey,
  civilToKey,
  compareOccurrencesForCell,
  formatDateLong,
  formatDateShort,
  formatTimeShort,
  getSafeExternalUrl,
  getSafeInternalRoute,
  occurrenceIntersectsDate,
} from '../dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarInfo, CalendarOccurrenceItem, CalendarSourceKind } from '../types';

interface CalendarInspectorProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly calendarsByName: ReadonlyMap<string, CalendarInfo>;
  readonly occurrences: readonly CalendarOccurrenceItem[];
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
  occurrences,
  canWrite,
  onCreateForDay,
}: CalendarInspectorProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const selectedDateKey = useCalendarStore((s) => s.selectedDateKey);
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);
  const setInspectorOpen = useCalendarStore((s) => s.setInspectorOpen);
  const openDialog = useCalendarStore((s) => s.openDialog);

  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);

  const eventQuery = useQuery({
    queryKey: ['calendar-event', selectedOccurrence?.calendarEvent ?? ''],
    queryFn: ({ signal }) => api.getEvent(selectedOccurrence?.calendarEvent ?? '', signal),
    enabled: Boolean(selectedOccurrence?.calendarEvent),
    staleTime: 15_000,
  });

  const deleteMutation = useMutation({
    mutationFn: (eventName: string) => api.deleteEvent(eventName),
    onSuccess: async () => {
      setConfirmDeleteOpen(false);
      selectOccurrence(null, false);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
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

  const dayItems = useMemo(
    () =>
      occurrences
        .filter((occ) => occurrenceIntersectsDate(occ, selectedDateKey))
        .sort(compareOccurrencesForCell),
    [occurrences, selectedDateKey],
  );

  if (!selectedOccurrence) {
    return (
      <aside className="lth-cal-inspector" aria-label={t('calendar.inspector.titleDay')}>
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

          {dayItems.length === 0 ? (
            <p className="lth-cal-inspector-empty">{t('calendar.inspector.dayEmpty')}</p>
          ) : (
            <div className="lth-cal-agenda-list">
              {dayItems.map((occ) => {
                const cal = calendarsByName.get(occ.calendar);
                const calName = cal ? resolveCalendarDisplayName(cal, locale) : '';
                return (
                  <button
                    key={occ.occurrenceKey}
                    type="button"
                    className={`lth-cal-agenda-item is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}`}
                    style={{ '--cal-accent': occ.calendarColor } as React.CSSProperties}
                    onClick={() => selectOccurrence(occ, true)}
                  >
                    <div className="lth-cal-agenda-item-head">
                      <span className="lth-cal-agenda-time lth-cal-tabular">
                        {occ.allDay
                          ? t('calendar.common.allDay')
                          : `${formatTimeShort(occ.startTime, locale)} – ${formatTimeShort(occ.endTime, locale)}`}
                      </span>
                      <Badge size="S" variant="neutral" fillStyle="subtle">
                        {t(`calendar.semantic.${occ.semanticKind}`)}
                      </Badge>
                    </div>
                    <div className="lth-cal-agenda-title-row">
                      {occ.importance === 'LANDMARK' ? (
                        <span className="lth-cal-chronicle-star">
                          <StarFilledIcon />
                        </span>
                      ) : occ.semanticKind === 'MILESTONE' ? (
                        <span className="lth-cal-chronicle-flag">
                          <FlagIcon />
                        </span>
                      ) : null}
                      <span className="lth-cal-agenda-title">{occ.summary}</span>
                    </div>
                    {calName ? (
                      <div className="lth-cal-agenda-sub">
                        <span
                          className="lth-cal-cal-dot-sm"
                          style={{ backgroundColor: occ.calendarColor }}
                          aria-hidden="true"
                        />
                        <span>{calName}</span>
                      </div>
                    ) : null}
                  </button>
                );
              })}
            </div>
          )}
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
  const attributes = detail?.attributes ?? selectedOccurrence.attributes;
  const targetRef = detail?.targetReference ?? selectedOccurrence.targetReference;
  const readOnly = detail?.readOnly ?? selectedOccurrence.readOnly;
  const priority = detail?.priority ?? selectedOccurrence.priority;
  const importance = detail?.importance ?? selectedOccurrence.importance;
  const semanticKind = detail?.semanticKind ?? selectedOccurrence.semanticKind;
  const confirmation = detail?.confirmation ?? selectedOccurrence.confirmation;
  const badge = detail?.badge ?? selectedOccurrence.badge;
  const ownerPluginId = detail?.ownerPluginId ?? selectedOccurrence.ownerPluginId;
  const recurrenceRule = detail?.recurrenceRule ?? '';

  const safeExternalUrl = getSafeExternalUrl(uri);
  const safeInternalRoute = getSafeInternalRoute(targetRef?.routeUri);
  const attrEntries = Object.entries(attributes);

  const effectiveAllDay = detail?.allDay ?? selectedOccurrence.allDay;
  const effectiveStartDate = detail?.startDate ?? selectedOccurrence.startDate;
  const effectiveEndDate = detail?.endDate ?? selectedOccurrence.endDate;
  const effectiveStartTime = detail?.startTime ?? selectedOccurrence.startTime;
  const effectiveEndTime = detail?.endTime ?? selectedOccurrence.endTime;

  const startKey = effectiveAllDay
    ? civilToKey(effectiveStartDate)
    : civilToKey(selectedOccurrence.startDate);
  const endKey = effectiveAllDay
    ? civilToKey(effectiveEndDate)
    : civilToKey(selectedOccurrence.endDate);
  const inclusiveEndKey = endKey > startKey ? addDaysToKey(endKey, -1) : startKey;
  const whenSummary = effectiveAllDay
    ? inclusiveEndKey > startKey
      ? `${formatDateShort(startKey, locale)} – ${formatDateShort(inclusiveEndKey, locale)} (${t('calendar.common.allDay')})`
      : `${formatDateLong(startKey, locale)} (${t('calendar.common.allDay')})`
    : `${formatDateShort(startKey, locale)} · ${formatTimeShort(effectiveStartTime, locale)} – ${formatTimeShort(effectiveEndTime, locale)}`;

  const importanceVariant =
    importance === 'LANDMARK' ? 'notice' : importance === 'HIGH' ? 'informative' : 'neutral';

  return (
    <aside className="lth-cal-inspector" aria-label={t('calendar.inspector.titleEvent')}>
      <div className="lth-cal-inspector-top">
        <ActionButton isQuiet size="XS" onPress={() => selectOccurrence(null, false)}>
          <ChevronLeftIcon />
          <Text>{t('calendar.inspector.backToDay')}</Text>
        </ActionButton>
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
          <div className="lth-cal-inspector-pills">
            <Badge size="S" variant="neutral" fillStyle="subtle">
              {t(`calendar.semantic.${semanticKind}`)}
            </Badge>
            {importance !== 'EVENT_IMPORTANCE_UNSPECIFIED' ? (
              <Badge size="S" variant={importanceVariant} fillStyle="subtle">
                {t(`calendar.importance.${importance}`)}
              </Badge>
            ) : null}
            {priority > 0 ? (
              <Badge size="S" variant="neutral" fillStyle="subtle">
                {t('calendar.inspector.priorityBadge', { priority })}
              </Badge>
            ) : null}
            {confirmation !== 'CONFIRMED' ? (
              <Badge size="S" variant="notice" fillStyle="subtle">
                {t(`calendar.confirmation.${confirmation}`)}
              </Badge>
            ) : null}
            {selectedOccurrence.recurring || recurrenceRule ? (
              <Badge size="S" variant="informative" fillStyle="subtle">
                {t('calendar.common.recurring')}
              </Badge>
            ) : null}
            {badge ? <span className="lth-cal-badge-token">{badge}</span> : null}
          </div>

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

          {safeExternalUrl ? (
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
            {ownerPluginId ? (
              <span className="lth-cal-plugin-pill">
                <PluginIcon />
                <span>{t('calendar.inspector.ownerPlugin', { pluginId: ownerPluginId })}</span>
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

          {targetRef ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">{t('calendar.inspector.sectionTarget')}</span>
              <span className="lth-cal-detail-sub lth-cal-mono-code">
                {targetRef.dataType}
                {targetRef.key ? ` · ${targetRef.key}` : ''}
              </span>
              {safeInternalRoute ? (
                <Link href={safeInternalRoute}>
                  <span className="lth-cal-inline-link">
                    <OpenInIcon />
                    <span>{t('calendar.year.openTarget')}</span>
                  </span>
                </Link>
              ) : null}
            </div>
          ) : null}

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

          {attrEntries.length > 0 ? (
            <div className="lth-cal-detail-block">
              <span className="lth-cal-detail-label">
                {t('calendar.inspector.sectionAttributes')}
              </span>
              <div className="lth-cal-attr-chips">
                {attrEntries.map(([k, v]) => (
                  <span key={k} className="lth-cal-attr-chip">
                    <span className="lth-cal-attr-key">{k}:</span>{' '}
                    <span className="lth-cal-attr-val">{v}</span>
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

      {!readOnly ? (
        <div className="lth-cal-inspector-footer">
          <Button
            variant="secondary"
            size="S"
            onPress={() =>
              openDialog({
                type: 'edit-event',
                eventName: selectedOccurrence.calendarEvent,
              })
            }
          >
            <EditIcon />
            <Text>{t('calendar.inspector.editEvent')}</Text>
          </Button>
          <Button
            variant="negative"
            size="S"
            isDisabled={deleteMutation.isPending}
            onPress={() => setConfirmDeleteOpen(true)}
          >
            <DeleteIcon />
            <Text>{t('calendar.inspector.deleteEvent')}</Text>
          </Button>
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
