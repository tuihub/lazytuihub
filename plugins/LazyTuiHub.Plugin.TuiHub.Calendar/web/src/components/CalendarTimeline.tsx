import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import {
  formatTimeShort,
  getWeekDateKeys,
  HOUR_HEIGHT_PX,
  HOURS_IN_DAY,
  keyToLocalDate,
  packTimedOccurrencesForDay,
  todayDateKey,
} from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarOccurrenceItem } from '../types';
import { DayNumber, EventPill } from './CalendarDay';

interface CalendarTimelineProps {
  readonly anchorDateKey: string;
  readonly viewMode: 'day' | 'week';
  readonly occurrencesByDate: ReadonlyMap<string, readonly CalendarOccurrenceItem[]>;
  readonly isMobile: boolean;
  readonly canWrite: boolean;
  readonly scrollPosition: React.RefObject<number>;
  readonly onCreate: (dateKey: string, hour: number) => void;
}

export function CalendarTimeline({
  anchorDateKey,
  viewMode,
  occurrencesByDate,
  isMobile,
  canWrite,
  scrollPosition,
  onCreate,
}: CalendarTimelineProps) {
  const { locale, t } = useCalendarI18n();
  const selectedOccurrenceKey = useCalendarStore(
    (s) => s.selectedOccurrence?.occurrenceKey ?? null,
  );
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);
  const drillToDay = useCalendarStore((s) => s.drillToDay);
  const scrollRef = useRef<HTMLDivElement | null>(null);

  const [now, setNow] = useState(() => new Date());
  const nowMinutes = now.getHours() * 60 + now.getMinutes();
  const single = viewMode === 'day';
  const weekKeys = useMemo(() => getWeekDateKeys(anchorDateKey), [anchorDateKey]);
  const todayKey = todayDateKey();
  const collapsed = (key: string) => single && key !== anchorDateKey;
  const tracks = weekKeys
    .map((key) => (collapsed(key) ? 'minmax(0, 0fr)' : 'minmax(0, 1fr)'))
    .join(' ');

  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 60_000);
    return () => window.clearInterval(timer);
  }, []);

  useLayoutEffect(() => {
    const el = scrollRef.current;
    if (!el) {
      return;
    }
    el.scrollTop = scrollPosition.current;
  }, [scrollPosition]);

  useLayoutEffect(() => {
    const el = scrollRef.current;
    if (!el || !selectedOccurrenceKey) {
      return;
    }
    el.querySelector('.lth-cal-day-column:not([inert]) .is-selected')?.scrollIntoView({
      block: 'nearest',
      behavior: 'instant',
    });
  }, [selectedOccurrenceKey]);

  const weekdayFormatter = useMemo(
    () => new Intl.DateTimeFormat(locale, { weekday: isMobile ? 'narrow' : 'short' }),
    [locale, isMobile],
  );

  const dayColumns = useMemo(
    () =>
      weekKeys.map((dayKey) => {
        const dayOccs = occurrencesByDate.get(dayKey) ?? [];
        const allDay = dayOccs.filter((occ) => occ.allDay);
        const packed = packTimedOccurrencesForDay(
          dayOccs.filter((occ) => !occ.allDay),
          dayKey,
        );
        return { dayKey, allDay, packed };
      }),
    [weekKeys, occurrencesByDate],
  );

  return (
    <div
      className={`lth-cal-timeline${isMobile ? ' is-mobile' : ''}`}
      style={{ '--day-tracks': tracks } as React.CSSProperties}
    >
      <div className="lth-cal-week-header">
        <div className="lth-cal-week-gutter" />
        {weekKeys.map((dayKey) => (
          <button
            key={dayKey}
            type="button"
            data-cal-day={dayKey}
            inert={collapsed(dayKey)}
            disabled={single}
            aria-label={`${t('calendar.month.openDayView')} · ${dayKey}`}
            className={`lth-cal-week-day-head${dayKey === todayKey ? ' is-today' : ''}${dayKey === anchorDateKey ? ' is-selected' : ''}`}
            onClick={() => drillToDay(dayKey)}
          >
            <span className="lth-cal-week-weekday">
              {weekdayFormatter.format(keyToLocalDate(dayKey))}
            </span>
            <DayNumber dateKey={dayKey} />
          </button>
        ))}
      </div>

      <div className="lth-cal-week-allday-row">
        <div className="lth-cal-week-gutter lth-cal-week-allday-label">
          {t('calendar.day.allDayLabel')}
        </div>
        {dayColumns.map(({ dayKey, allDay }) => (
          <div key={dayKey} className="lth-cal-week-allday-cell" inert={collapsed(dayKey)}>
            {allDay.map((occ) => (
              <EventPill key={occ.occurrenceKey} dateKey={dayKey} occurrence={occ} />
            ))}
          </div>
        ))}
      </div>

      <div
        ref={scrollRef}
        className="lth-cal-timeline-scroll"
        onScroll={(event) => {
          scrollPosition.current = event.currentTarget.scrollTop;
        }}
      >
        <div className="lth-cal-timeline-grid" style={{ height: `${24 * HOUR_HEIGHT_PX}px` }}>
          <div className="lth-cal-hour-labels" aria-hidden="true">
            {HOURS_IN_DAY.map((hour) => (
              <div
                key={hour}
                className="lth-cal-hour-label lth-cal-tabular"
                style={{ height: `${HOUR_HEIGHT_PX}px` }}
              >
                {hour > 0
                  ? isMobile
                    ? String(hour).padStart(2, '0')
                    : `${String(hour).padStart(2, '0')}:00`
                  : ''}
              </div>
            ))}
          </div>

          {dayColumns.map(({ dayKey, packed }) => {
            const isToday = dayKey === todayKey;
            return (
              <div
                key={dayKey}
                inert={collapsed(dayKey)}
                className={`lth-cal-day-column${isToday && !single ? ' is-today-col' : ''}`}
              >
                {HOURS_IN_DAY.map((hour) => (
                  <button
                    key={hour}
                    type="button"
                    disabled={!canWrite}
                    className="lth-cal-hour-slot"
                    style={{ height: `${HOUR_HEIGHT_PX}px` }}
                    aria-label={t('calendar.day.slotCreateAria', {
                      date: dayKey,
                      hour: String(hour).padStart(2, '0'),
                    })}
                    onClick={() => {
                      if (canWrite) {
                        onCreate(dayKey, hour);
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
                    const span = ((item.endMinute - item.startMinute) / 60) * HOUR_HEIGHT_PX;
                    const heightPx = Math.max(isMobile ? 28 : 24, span - 2);
                    const widthPct = 100 / item.columnCount;
                    const leftPct = item.column * widthPct;
                    const isSelected = selectedOccurrenceKey === occ.occurrenceKey;
                    const showMetaRow = (single || !isMobile) && heightPx >= 38;
                    const startClock = formatTimeShort(occ.startTime, locale);
                    const endClock = formatTimeShort(occ.endTime, locale);

                    return (
                      <button
                        key={occ.occurrenceKey}
                        type="button"
                        data-cal-mark={`${dayKey}/${occ.occurrenceKey}`}
                        data-starts-here={item.startsHere ? 'true' : 'false'}
                        data-ends-here={item.endsHere ? 'true' : 'false'}
                        aria-description={
                          occ.approximate ? t('calendar.common.approximate') : undefined
                        }
                        className={`lth-cal-timed-card${occ.approximate ? ' is-approximate' : ''}${single ? '' : ' is-compact'}${occ.confirmation === 'CANCELLED' ? ' is-cancelled' : ''}${occ.confirmation === 'TENTATIVE' ? ' is-tentative' : ''}${isSelected ? ' is-selected' : ''}`}
                        style={
                          {
                            top: topPx,
                            height: heightPx,
                            '--col-left': `${leftPct}%`,
                            '--col-width': `${widthPct}%`,
                            '--cal-accent': occ.calendarColor,
                            ...(occ.approximate && { '--span': `${span}px` }),
                          } as React.CSSProperties
                        }
                        onClick={() => selectOccurrence(occ, dayKey)}
                      >
                        <div className="lth-cal-timed-title-row">
                          <span className="lth-cal-timed-title">{occ.summary}</span>
                          {occ.approximate && !showMetaRow && single ? (
                            <span className="lth-cal-timed-approx-inline lth-cal-tabular">
                              ~{startClock}
                            </span>
                          ) : null}
                          {single && occ.priority > 0 && occ.priority <= 3 ? (
                            <span className="lth-cal-priority-tag">P{occ.priority}</span>
                          ) : null}
                        </div>
                        {showMetaRow ? (
                          <div className="lth-cal-timed-meta lth-cal-tabular">
                            {occ.approximate ? `~${startClock}` : startClock}
                            {single
                              ? ` – ${endClock}${occ.location ? ` · ${occ.location}` : ''}`
                              : ''}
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
