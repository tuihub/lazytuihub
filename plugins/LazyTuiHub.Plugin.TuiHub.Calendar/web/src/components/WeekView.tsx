import StarFilledIcon from '@react-spectrum/s2/icons/StarFilled';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  compareOccurrencesForCell,
  formatTimeShort,
  getWeekDateKeys,
  HOUR_HEIGHT_PX,
  HOURS_IN_DAY,
  keyToCivil,
  keyToLocalDate,
  occurrenceIntersectsDate,
  packTimedOccurrencesForDay,
  todayDateKey,
} from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarOccurrenceItem } from '../types';

interface WeekViewProps {
  readonly anchorDateKey: string;
  readonly occurrences: readonly CalendarOccurrenceItem[];
  readonly canWrite: boolean;
  readonly onCreateAtHour: (dateKey: string, hour: number) => void;
}

export function WeekView({ anchorDateKey, occurrences, canWrite, onCreateAtHour }: WeekViewProps) {
  const { locale, t } = useCalendarI18n();
  const selectedDateKey = useCalendarStore((s) => s.selectedDateKey);
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);
  const drillToDay = useCalendarStore((s) => s.drillToDay);
  const scrollRef = useRef<HTMLDivElement | null>(null);

  const [nowMinutes, setNowMinutes] = useState<number>(() => {
    const now = new Date();
    return now.getHours() * 60 + now.getMinutes();
  });

  const weekKeys = useMemo(() => getWeekDateKeys(anchorDateKey), [anchorDateKey]);
  const todayKey = todayDateKey();

  useEffect(() => {
    const timer = window.setInterval(() => {
      const now = new Date();
      setNowMinutes(now.getHours() * 60 + now.getMinutes());
    }, 60_000);
    return () => window.clearInterval(timer);
  }, []);

  useEffect(() => {
    const el = scrollRef.current;
    if (el) {
      el.scrollTop = 7.5 * HOUR_HEIGHT_PX;
    }
  }, []);

  const weekdayFormatter = useMemo(
    () => new Intl.DateTimeFormat(locale, { weekday: 'short' }),
    [locale],
  );

  const dayColumns = useMemo(
    () =>
      weekKeys.map((dayKey) => {
        const dayOccs = occurrences.filter((occ) => occurrenceIntersectsDate(occ, dayKey));
        const allDay = dayOccs
          .filter((occ) => occ.allDay || occ.semanticKind === 'MILESTONE')
          .sort(compareOccurrencesForCell);
        const packed = packTimedOccurrencesForDay(
          dayOccs.filter((occ) => !occ.allDay),
          dayKey,
        );
        return { dayKey, allDay, packed };
      }),
    [weekKeys, occurrences],
  );

  return (
    <div className="lth-cal-week-view">
      <div className="lth-cal-week-header">
        <div className="lth-cal-week-gutter" />
        {weekKeys.map((dayKey) => {
          const civil = keyToCivil(dayKey);
          const isToday = dayKey === todayKey;
          const isSelected = dayKey === selectedDateKey;
          const weekdayLabel = weekdayFormatter.format(keyToLocalDate(dayKey));
          return (
            <button
              key={dayKey}
              type="button"
              className={`lth-cal-week-day-head${isToday ? ' is-today' : ''}${isSelected ? ' is-selected' : ''}`}
              onClick={() => drillToDay(dayKey)}
            >
              <span className="lth-cal-week-weekday">{weekdayLabel}</span>
              <span className="lth-cal-week-daynum lth-cal-tabular">{civil.day}</span>
            </button>
          );
        })}
      </div>

      <div className="lth-cal-week-allday-row">
        <div className="lth-cal-week-gutter lth-cal-week-allday-label">
          {t('calendar.week.allDayLabel')}
        </div>
        {dayColumns.map(({ dayKey, allDay }) => (
          <div key={dayKey} className="lth-cal-week-allday-cell">
            {allDay.slice(0, 3).map((occ) => {
              const isSelected = selectedOccurrence?.occurrenceKey === occ.occurrenceKey;
              return (
                <button
                  key={occ.occurrenceKey}
                  type="button"
                  className={`lth-cal-month-pill is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}${isSelected ? ' is-selected' : ''}`}
                  style={{ '--cal-accent': occ.calendarColor } as React.CSSProperties}
                  onClick={() => selectOccurrence(occ, true)}
                >
                  {occ.importance === 'LANDMARK' ? (
                    <span className="lth-cal-pill-icon">
                      <StarFilledIcon />
                    </span>
                  ) : null}
                  <span className="lth-cal-pill-title">{occ.summary}</span>
                </button>
              );
            })}
            {allDay.length > 3 ? (
              <button type="button" className="lth-cal-more-btn" onClick={() => drillToDay(dayKey)}>
                {t('calendar.month.moreEvents', { count: allDay.length - 3 })}
              </button>
            ) : null}
          </div>
        ))}
      </div>

      <div ref={scrollRef} className="lth-cal-timeline-scroll">
        <div
          className="lth-cal-timeline-grid lth-cal-timeline-week"
          style={{ height: `${24 * HOUR_HEIGHT_PX}px` }}
        >
          <div className="lth-cal-hour-labels" aria-hidden="true">
            {HOURS_IN_DAY.map((hour) => (
              <div
                key={hour}
                className="lth-cal-hour-label lth-cal-tabular"
                style={{ height: `${HOUR_HEIGHT_PX}px` }}
              >
                {hour > 0 ? `${String(hour).padStart(2, '0')}:00` : ''}
              </div>
            ))}
          </div>

          {dayColumns.map(({ dayKey, packed }) => {
            const isToday = dayKey === todayKey;
            return (
              <div key={dayKey} className={`lth-cal-day-column${isToday ? ' is-today-col' : ''}`}>
                {HOURS_IN_DAY.map((hour) => (
                  <button
                    key={hour}
                    type="button"
                    disabled={!canWrite}
                    className="lth-cal-hour-slot"
                    style={{ height: `${HOUR_HEIGHT_PX}px` }}
                    aria-label={t('calendar.day.slotCreateAria', {
                      hour: String(hour).padStart(2, '0'),
                    })}
                    onClick={() => {
                      if (canWrite) {
                        onCreateAtHour(dayKey, hour);
                      }
                    }}
                  />
                ))}

                {isToday ? (
                  <div
                    className="lth-cal-now-line"
                    style={{ top: `${(nowMinutes / 60) * HOUR_HEIGHT_PX}px` }}
                    aria-hidden="true"
                  >
                    <span className="lth-cal-now-dot" />
                  </div>
                ) : null}

                <div className="lth-cal-events-overlay">
                  {packed.map((item) => {
                    const occ = item.occurrence;
                    const topPx = (item.startMinute / 60) * HOUR_HEIGHT_PX;
                    const heightPx = Math.max(
                      24,
                      ((item.endMinute - item.startMinute) / 60) * HOUR_HEIGHT_PX - 2,
                    );
                    const widthPct = 100 / item.columnCount;
                    const leftPct = item.column * widthPct;
                    const isSelected = selectedOccurrence?.occurrenceKey === occ.occurrenceKey;
                    return (
                      <button
                        key={occ.occurrenceKey}
                        type="button"
                        className={`lth-cal-timed-card is-compact is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}${isSelected ? ' is-selected' : ''}`}
                        style={
                          {
                            top: `${topPx}px`,
                            height: `${heightPx}px`,
                            left: `calc(${leftPct}% + 1px)`,
                            width: `calc(${widthPct}% - 2px)`,
                            '--cal-accent': occ.calendarColor,
                          } as React.CSSProperties
                        }
                        onClick={() => selectOccurrence(occ, true)}
                      >
                        <div className="lth-cal-timed-title-row">
                          <span className="lth-cal-timed-title">{occ.summary}</span>
                        </div>
                        {heightPx >= 38 ? (
                          <div className="lth-cal-timed-meta lth-cal-tabular">
                            {formatTimeShort(occ.startTime, locale)}
                          </div>
                        ) : null}
                      </button>
                    );
                  })}
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}
