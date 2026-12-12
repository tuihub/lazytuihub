import { ActionButton, Text } from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import {
  addMonthsToKey,
  formatDateLong,
  getMonthGridDateKeys,
  getWeekdayLabels,
  keyToCivil,
  keyToLocalDate,
  todayDateKey,
} from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarInfo, CalendarOccurrenceItem } from '../types';
import { DayAgenda, DayNumber, EventPill } from './CalendarDay';

interface GridProps {
  readonly anchorDateKey: string;
  readonly occurrencesByDate: ReadonlyMap<string, readonly CalendarOccurrenceItem[]>;
  readonly isMobile: boolean;
}

interface CalendarGridProps extends GridProps {
  readonly viewMode: 'month' | 'year';
  readonly calendarsByName: ReadonlyMap<string, CalendarInfo>;
  readonly canWrite: boolean;
  readonly onCreate: (dateKey: string) => void;
}

function MonthGrid({
  monthKey,
  anchorDateKey,
  occurrencesByDate,
  isMobile,
  compact,
}: GridProps & {
  readonly monthKey: string;
  readonly compact: boolean;
}) {
  const { locale, t } = useCalendarI18n();
  const selectDate = useCalendarStore((s) => s.selectDate);
  const drillToDay = useCalendarStore((s) => s.drillToDay);
  const { year, month } = keyToCivil(monthKey);
  const dates = useMemo(() => getMonthGridDateKeys(year, month - 1), [year, month]);
  const weeks = Math.ceil(
    (dates.indexOf(`${monthKey}-01`) + new Date(year, month, 0).getDate()) / 7,
  );
  const today = todayDateKey();
  const weekdays = getWeekdayLabels(locale, compact || isMobile ? 'narrow' : 'short');
  const firstStack = useRef<HTMLDivElement>(null);
  const [capacity, setCapacity] = useState(3);

  useLayoutEffect(() => {
    const el = firstStack.current;
    if (!el || compact || isMobile) {
      return;
    }
    const observer = new ResizeObserver(() => {
      setCapacity(Math.max(1, Math.floor((el.clientHeight + 2) / 22)));
    });
    observer.observe(el);
    return () => observer.disconnect();
  }, [compact, isMobile]);

  return (
    <>
      <span className="lth-cal-month-surface" data-cal-mark={monthKey} aria-hidden="true" />
      <div
        className={compact ? 'lth-cal-year-weekdays' : 'lth-cal-month-weekdays'}
        aria-hidden="true"
      >
        {weekdays.map((day) => (
          <span key={day.key}>{day.label}</span>
        ))}
      </div>
      <div
        className={compact ? 'lth-cal-year-days' : 'lth-cal-month-grid'}
        style={{ '--weeks': weeks } as React.CSSProperties}
      >
        {dates.slice(0, weeks * 7).map((dateKey) => {
          const inMonth = dateKey.startsWith(monthKey);
          if (compact && !inMonth) {
            return <span key={dateKey} />;
          }
          const items = occurrencesByDate.get(dateKey) ?? [];
          const selected = dateKey === anchorDateKey;
          const state = `${inMonth ? '' : ' is-outside'}${dateKey === today ? ' is-today' : ''}${selected ? ' is-selected' : ''}`;
          const label = t('calendar.month.dayCellAria', { date: dateKey, count: items.length });
          if (compact || isMobile) {
            return (
              <button
                key={dateKey}
                type="button"
                data-cal-day={dateKey}
                className={`${compact ? 'lth-cal-year-day' : 'lth-cal-month-cell is-mobile-cell'}${state}${items.length ? ' has-events' : ''}`}
                aria-label={label}
                aria-pressed={selected}
                title={compact ? label : undefined}
                onClick={() => (compact ? drillToDay(dateKey) : selectDate(dateKey))}
                onDoubleClick={() => drillToDay(dateKey)}
              >
                <DayNumber dateKey={dateKey} />
                <span className="lth-cal-mobile-dots" aria-hidden="true">
                  {items.slice(0, compact ? 1 : 4).map((occ) => (
                    <span
                      key={occ.occurrenceKey}
                      data-cal-mark={`${dateKey}/${occ.occurrenceKey}`}
                      className="lth-cal-mobile-dot"
                      style={{
                        backgroundColor:
                          compact && dateKey === today
                            ? 'var(--cal-on-accent,white)'
                            : occ.calendarColor,
                      }}
                    />
                  ))}
                </span>
              </button>
            );
          }
          const visible = items.length > capacity ? Math.max(0, capacity - 1) : items.length;
          return (
            <div key={dateKey} data-cal-day={dateKey} className={`lth-cal-month-cell${state}`}>
              <button
                type="button"
                className="lth-cal-month-cell-backdrop"
                aria-label={label}
                aria-pressed={selected}
                onClick={() => selectDate(dateKey)}
                onDoubleClick={() => drillToDay(dateKey)}
              />
              <button
                type="button"
                className="lth-cal-month-cell-head"
                aria-label={`${t('calendar.month.openDayView')} · ${dateKey}`}
                onClick={() => drillToDay(dateKey)}
              >
                <DayNumber dateKey={dateKey} />
              </button>
              <div className="lth-cal-month-pills" ref={dateKey === dates[0] ? firstStack : null}>
                {items.slice(0, visible).map((occ) => (
                  <EventPill key={occ.occurrenceKey} occurrence={occ} dateKey={dateKey} />
                ))}
                {visible < items.length && (
                  <button
                    type="button"
                    className="lth-cal-more-btn"
                    onClick={() => selectDate(dateKey, true)}
                  >
                    {t('calendar.month.moreEvents', { count: items.length - visible })}
                  </button>
                )}
              </div>
            </div>
          );
        })}
      </div>
    </>
  );
}

function showMonth(card: HTMLDivElement | null) {
  card?.scrollIntoView({ block: 'nearest', behavior: 'instant' });
}

export function CalendarGrid({
  viewMode,
  canWrite,
  calendarsByName,
  onCreate,
  ...grid
}: CalendarGridProps) {
  const { locale, t } = useCalendarI18n();
  const { anchorDateKey, isMobile, occurrencesByDate } = grid;
  const drillToDay = useCalendarStore((s) => s.drillToDay);
  const drillToMonth = useCalendarStore((s) => s.drillToMonth);
  const monthKey = anchorDateKey.slice(0, 7);
  const monthFormat = useMemo(() => new Intl.DateTimeFormat(locale, { month: 'long' }), [locale]);
  if (viewMode === 'year') {
    const current = keyToCivil(anchorDateKey);
    return (
      <div className="lth-cal-year-view">
        <div className="lth-cal-year-months-grid">
          {Array.from({ length: 12 }, (_, index) => {
            const date = addMonthsToKey(anchorDateKey, index + 1 - current.month);
            const key = date.slice(0, 7);
            const label = monthFormat.format(keyToLocalDate(date));
            return (
              <div
                key={key}
                className="lth-cal-year-month-card"
                data-cal-month={key}
                ref={key === monthKey ? showMonth : null}
              >
                <button
                  type="button"
                  className="lth-cal-year-month-title"
                  aria-label={t('calendar.year.openMonthAria', { month: label })}
                  onClick={() => drillToMonth(date)}
                >
                  {label}
                </button>
                <MonthGrid {...grid} monthKey={key} compact />
              </div>
            );
          })}
        </div>
      </div>
    );
  }

  return (
    <div className={`lth-cal-month-view${isMobile ? ' is-mobile' : ''}`} data-cal-month={monthKey}>
      <MonthGrid key={monthKey} {...grid} monthKey={monthKey} compact={false} />
      {isMobile && (
        <section className="lth-cal-mobile-agenda" aria-label={t('calendar.inspector.titleDay')}>
          <div className="lth-cal-mobile-agenda-head">
            <div className="lth-cal-mobile-agenda-title-wrap">
              <span className="lth-cal-mobile-agenda-kicker">
                {t('calendar.inspector.titleDay')}
              </span>
              <h2 className="lth-cal-mobile-agenda-date">
                {formatDateLong(anchorDateKey, locale)}
              </h2>
            </div>
            <div className="lth-cal-mobile-agenda-actions">
              <ActionButton isQuiet size="S" onPress={() => drillToDay(anchorDateKey)}>
                <Text>{t('calendar.month.openDayView')}</Text>
              </ActionButton>
              {canWrite && (
                <ActionButton
                  size="S"
                  aria-label={t('calendar.inspector.addForDay')}
                  onPress={() => onCreate(anchorDateKey)}
                >
                  <AddIcon />
                </ActionButton>
              )}
            </div>
          </div>
          <div className="lth-cal-mobile-agenda-body">
            <DayAgenda
              items={occurrencesByDate.get(anchorDateKey) ?? []}
              calendarsByName={calendarsByName}
            />
          </div>
        </section>
      )}
    </div>
  );
}
