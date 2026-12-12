import { addDaysToKey, civilToKey, formatTimeShort, isMultiDayOccurrence } from '../dateUtils';
import { resolveCalendarDisplayName, useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarInfo, CalendarOccurrenceItem } from '../types';

export function DayNumber({ dateKey }: { readonly dateKey: string }) {
  return (
    <span data-cal-mark={dateKey} className="lth-cal-day-number lth-cal-tabular">
      {Number(dateKey.slice(-2))}
    </span>
  );
}

export function EventPill({
  dateKey,
  occurrence: occ,
}: {
  readonly dateKey: string;
  readonly occurrence: CalendarOccurrenceItem;
}) {
  const { locale, t } = useCalendarI18n();
  const selected = useCalendarStore(
    (s) => s.selectedOccurrence?.occurrenceKey === occ.occurrenceKey,
  );
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);
  const isBar = occ.allDay || isMultiDayOccurrence(occ);
  const isApprox = occ.approximate && !occ.allDay;
  const startClock = formatTimeShort(occ.startTime, locale);
  const startKey = civilToKey(occ.startDate);
  const endKey = civilToKey(occ.endDate);
  const startsHere = dateKey === startKey;
  const endsHere = addDaysToKey(dateKey, 1) >= endKey;

  return (
    <button
      type="button"
      data-cal-mark={`${dateKey}/${occ.occurrenceKey}`}
      data-starts-here={isBar ? (startsHere ? 'true' : 'false') : undefined}
      data-ends-here={isBar ? (endsHere ? 'true' : 'false') : undefined}
      aria-description={isApprox ? t('calendar.common.approximate') : undefined}
      className={`lth-cal-month-pill${isBar ? ' is-bar' : ''}${isApprox ? ' is-approximate' : ''}${occ.confirmation === 'CANCELLED' ? ' is-cancelled' : ''}${occ.confirmation === 'TENTATIVE' ? ' is-tentative' : ''}${selected ? ' is-selected' : ''}`}
      style={{ '--cal-accent': occ.calendarColor } as React.CSSProperties}
      onClick={() => selectOccurrence(occ, dateKey)}
    >
      {!isBar ? (
        <>
          <span className="lth-cal-pill-dot" aria-hidden="true" />
          <span className="lth-cal-pill-time lth-cal-tabular">
            {isApprox ? `~${startClock}` : startClock}
          </span>
        </>
      ) : isApprox ? (
        <span className="lth-cal-pill-approx-mark" aria-hidden="true">
          ~
        </span>
      ) : null}
      <span className="lth-cal-pill-title">{occ.summary}</span>
    </button>
  );
}

export function DayAgenda({
  items,
  calendarsByName,
}: {
  readonly items: readonly CalendarOccurrenceItem[];
  readonly calendarsByName: ReadonlyMap<string, CalendarInfo>;
}) {
  const { locale, t } = useCalendarI18n();
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);

  if (!items.length) {
    return <p className="lth-cal-inspector-empty">{t('calendar.inspector.dayEmpty')}</p>;
  }

  return (
    <div className="lth-cal-agenda-list">
      {items.map((occ) => {
        const cal = calendarsByName.get(occ.calendar);
        const isApprox = occ.approximate && !occ.allDay;
        const range = occ.allDay
          ? t('calendar.common.allDay')
          : `${formatTimeShort(occ.startTime, locale)} – ${formatTimeShort(occ.endTime, locale)}`;

        return (
          <button
            key={occ.occurrenceKey}
            type="button"
            aria-description={
              isApprox ? t('calendar.common.approximateRange', { range }) : undefined
            }
            className={`lth-cal-agenda-item${isApprox ? ' is-approximate' : ''}${occ.confirmation === 'TENTATIVE' ? ' is-tentative' : ''}${occ.confirmation === 'CANCELLED' ? ' is-cancelled' : ''}`}
            style={{ '--cal-accent': occ.calendarColor } as React.CSSProperties}
            onClick={() => selectOccurrence(occ)}
          >
            <div className="lth-cal-agenda-item-head">
              <span className="lth-cal-agenda-time lth-cal-tabular">
                {isApprox ? `~${range}` : range}
              </span>
              <span className="lth-cal-agenda-badges">
                {occ.confirmation === 'TENTATIVE' ? (
                  <span className="lth-cal-tentative-tag">
                    {t('calendar.confirmation.TENTATIVE')}
                  </span>
                ) : null}
                {isApprox ? (
                  <span className="lth-cal-approx-tag">{t('calendar.common.approximate')}</span>
                ) : null}
                {occ.priority > 0 ? (
                  <span className="lth-cal-priority-tag">
                    {t('calendar.inspector.priorityBadge', { priority: occ.priority })}
                  </span>
                ) : null}
              </span>
            </div>
            <div className="lth-cal-agenda-title">{occ.summary}</div>
            {cal || occ.location ? (
              <div className="lth-cal-agenda-sub">
                <span
                  className="lth-cal-cal-dot-sm"
                  style={{ backgroundColor: occ.calendarColor }}
                  aria-hidden="true"
                />
                {cal ? <span>{resolveCalendarDisplayName(cal, locale)}</span> : null}
                {cal && occ.location ? <span>·</span> : null}
                {occ.location ? <span>{occ.location}</span> : null}
              </div>
            ) : null}
          </button>
        );
      })}
    </div>
  );
}
