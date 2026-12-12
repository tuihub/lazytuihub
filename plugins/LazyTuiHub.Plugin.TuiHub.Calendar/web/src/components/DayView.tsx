import { Badge } from '@react-spectrum/s2';
import FlagIcon from '@react-spectrum/s2/icons/Flag';
import StarFilledIcon from '@react-spectrum/s2/icons/StarFilled';
import { useEffect, useMemo, useRef, useState } from 'react';
import {
  compareOccurrencesForCell,
  formatTimeShort,
  HOUR_HEIGHT_PX,
  HOURS_IN_DAY,
  occurrenceIntersectsDate,
  packTimedOccurrencesForDay,
  todayDateKey,
} from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarOccurrenceItem } from '../types';

interface DayViewProps {
  readonly dateKey: string;
  readonly occurrences: readonly CalendarOccurrenceItem[];
  readonly canWrite: boolean;
  readonly onCreateAtHour: (dateKey: string, hour: number) => void;
}

export function DayView({ dateKey, occurrences, canWrite, onCreateAtHour }: DayViewProps) {
  const { locale, t } = useCalendarI18n();
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);
  const scrollRef = useRef<HTMLDivElement | null>(null);
  const [nowMinutes, setNowMinutes] = useState<number>(() => {
    const now = new Date();
    return now.getHours() * 60 + now.getMinutes();
  });

  const isToday = dateKey === todayDateKey();

  useEffect(() => {
    if (!isToday) {
      return;
    }
    const timer = window.setInterval(() => {
      const now = new Date();
      setNowMinutes(now.getHours() * 60 + now.getMinutes());
    }, 60_000);
    return () => window.clearInterval(timer);
  }, [isToday]);

  useEffect(() => {
    const el = scrollRef.current;
    if (!el) {
      return;
    }
    el.scrollTop = 7.5 * HOUR_HEIGHT_PX;
  }, []);

  const dayOccurrences = useMemo(
    () => occurrences.filter((occ) => occurrenceIntersectsDate(occ, dateKey)),
    [occurrences, dateKey],
  );

  const allDayOrMilestone = useMemo(
    () =>
      dayOccurrences
        .filter((occ) => occ.allDay || occ.semanticKind === 'MILESTONE')
        .sort(compareOccurrencesForCell),
    [dayOccurrences],
  );

  const timedPacked = useMemo(
    () =>
      packTimedOccurrencesForDay(
        dayOccurrences.filter((occ) => !occ.allDay),
        dateKey,
      ),
    [dayOccurrences, dateKey],
  );

  const stats = useMemo(() => {
    let schedules = 0;
    let records = 0;
    let milestones = 0;
    let landmarks = 0;
    for (const occ of dayOccurrences) {
      if (occ.semanticKind === 'RECORD') {
        records += 1;
      } else if (occ.semanticKind === 'MILESTONE') {
        milestones += 1;
      } else {
        schedules += 1;
      }
      if (occ.importance === 'LANDMARK') {
        landmarks += 1;
      }
    }
    return { schedules, records, milestones, landmarks };
  }, [dayOccurrences]);

  return (
    <div className="lth-cal-day-view">
      <div className="lth-cal-day-summary-strip">
        <span className="lth-cal-tabular">
          {t('calendar.day.footprintStrip', {
            schedules: stats.schedules,
            records: stats.records,
            milestones: stats.milestones,
          })}
        </span>
        {stats.landmarks > 0 ? (
          <Badge size="S" variant="notice" fillStyle="subtle">
            {t('calendar.day.landmarkCount', { count: stats.landmarks })}
          </Badge>
        ) : null}
      </div>

      <div className="lth-cal-day-allday">
        <div className="lth-cal-allday-gutter">{t('calendar.day.allDayLabel')}</div>
        <div className="lth-cal-allday-items">
          {allDayOrMilestone.length > 0 ? (
            allDayOrMilestone.map((occ) => {
              const isSelected = selectedOccurrence?.occurrenceKey === occ.occurrenceKey;
              return (
                <button
                  key={occ.occurrenceKey}
                  type="button"
                  className={`lth-cal-chip-pill is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}${isSelected ? ' is-selected' : ''}`}
                  style={{ '--cal-accent': occ.calendarColor } as React.CSSProperties}
                  onClick={() => selectOccurrence(occ, true)}
                >
                  {occ.importance === 'LANDMARK' ? (
                    <span className="lth-cal-pill-icon">
                      <StarFilledIcon />
                    </span>
                  ) : occ.semanticKind === 'MILESTONE' ? (
                    <span className="lth-cal-pill-icon">
                      <FlagIcon />
                    </span>
                  ) : null}
                  {occ.badge ? <span className="lth-cal-pill-badge">{occ.badge}</span> : null}
                  <span className="lth-cal-pill-title">{occ.summary}</span>
                  {!occ.allDay ? (
                    <span className="lth-cal-pill-time lth-cal-tabular">
                      {formatTimeShort(occ.startTime, locale)}
                    </span>
                  ) : null}
                </button>
              );
            })
          ) : (
            <span className="lth-cal-allday-empty">{t('calendar.day.noAllDay')}</span>
          )}
        </div>
      </div>

      <div ref={scrollRef} className="lth-cal-timeline-scroll">
        <div
          className="lth-cal-timeline-grid lth-cal-timeline-day"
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

          <div className="lth-cal-day-column">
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
                    onCreateAtHour(dateKey, hour);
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
              {timedPacked.map((item) => {
                const occ = item.occurrence;
                const topPx = (item.startMinute / 60) * HOUR_HEIGHT_PX;
                const heightPx = Math.max(
                  26,
                  ((item.endMinute - item.startMinute) / 60) * HOUR_HEIGHT_PX - 2,
                );
                const widthPct = 100 / item.columnCount;
                const leftPct = item.column * widthPct;
                const isSelected = selectedOccurrence?.occurrenceKey === occ.occurrenceKey;
                return (
                  <button
                    key={occ.occurrenceKey}
                    type="button"
                    className={`lth-cal-timed-card is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}${isSelected ? ' is-selected' : ''}`}
                    style={
                      {
                        top: `${topPx}px`,
                        height: `${heightPx}px`,
                        left: `calc(${leftPct}% + 2px)`,
                        width: `calc(${widthPct}% - 4px)`,
                        '--cal-accent': occ.calendarColor,
                      } as React.CSSProperties
                    }
                    onClick={() => selectOccurrence(occ, true)}
                  >
                    <div className="lth-cal-timed-title-row">
                      {occ.importance === 'LANDMARK' ? (
                        <span className="lth-cal-pill-icon">
                          <StarFilledIcon />
                        </span>
                      ) : null}
                      <span className="lth-cal-timed-title">{occ.summary}</span>
                    </div>
                    <div className="lth-cal-timed-meta lth-cal-tabular">
                      <span>
                        {formatTimeShort(occ.startTime, locale)} –{' '}
                        {formatTimeShort(occ.endTime, locale)}
                      </span>
                      {occ.location ? <span> · {occ.location}</span> : null}
                    </div>
                  </button>
                );
              })}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
