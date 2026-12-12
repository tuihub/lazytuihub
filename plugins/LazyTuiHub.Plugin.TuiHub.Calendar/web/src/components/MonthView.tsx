import FlagIcon from '@react-spectrum/s2/icons/Flag';
import StarFilledIcon from '@react-spectrum/s2/icons/StarFilled';
import { useMemo } from 'react';
import {
  compareOccurrencesForCell,
  formatTimeShort,
  getMonthGridDateKeys,
  getWeekdayLabels,
  isMultiDayOccurrence,
  keyToCivil,
  occurrenceIntersectsDate,
  todayDateKey,
} from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarOccurrenceItem } from '../types';

interface MonthViewProps {
  readonly anchorDateKey: string;
  readonly occurrences: readonly CalendarOccurrenceItem[];
}

const MAX_PILLS_PER_CELL = 3;

export function MonthView({ anchorDateKey, occurrences }: MonthViewProps) {
  const { locale, t } = useCalendarI18n();
  const selectedDateKey = useCalendarStore((s) => s.selectedDateKey);
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const selectDate = useCalendarStore((s) => s.selectDate);
  const drillToDay = useCalendarStore((s) => s.drillToDay);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);

  const anchor = keyToCivil(anchorDateKey);
  const todayKey = todayDateKey();
  const weekdays = useMemo(() => getWeekdayLabels(locale, 'short'), [locale]);
  const gridKeys = useMemo(
    () => getMonthGridDateKeys(anchor.year, anchor.month - 1),
    [anchor.year, anchor.month],
  );

  const cells = useMemo(
    () =>
      gridKeys.map((dateKey) => {
        const items = occurrences
          .filter((occ) => occurrenceIntersectsDate(occ, dateKey))
          .sort(compareOccurrencesForCell);
        return { dateKey, items };
      }),
    [gridKeys, occurrences],
  );

  return (
    <div className="lth-cal-month-view">
      <div className="lth-cal-month-weekdays">
        {weekdays.map((day) => (
          <div key={day.key} className="lth-cal-month-weekday">
            {day.label}
          </div>
        ))}
      </div>

      <div className="lth-cal-month-grid">
        {cells.map(({ dateKey, items }) => {
          const civil = keyToCivil(dateKey);
          const inCurrentMonth = civil.month === anchor.month;
          const isToday = dateKey === todayKey;
          const isSelected = dateKey === selectedDateKey;
          const visible = items.slice(0, MAX_PILLS_PER_CELL);
          const overflow = items.length - visible.length;

          return (
            <div
              key={dateKey}
              className={`lth-cal-month-cell${inCurrentMonth ? '' : ' is-outside'}${isToday ? ' is-today' : ''}${isSelected ? ' is-selected' : ''}`}
            >
              <button
                type="button"
                className="lth-cal-month-cell-backdrop"
                aria-label={t('calendar.month.dayCellAria', {
                  date: dateKey,
                  count: items.length,
                })}
                onClick={() => selectDate(dateKey, true)}
                onDoubleClick={() => drillToDay(dateKey)}
              />

              <div className="lth-cal-month-cell-head">
                <span className="lth-cal-month-daynum lth-cal-tabular">{civil.day}</span>
              </div>

              <div className="lth-cal-month-pills">
                {visible.map((occ) => {
                  const isOccSelected = selectedOccurrence?.occurrenceKey === occ.occurrenceKey;
                  const isBar = occ.allDay || isMultiDayOccurrence(occ);
                  return (
                    <button
                      key={occ.occurrenceKey}
                      type="button"
                      className={`lth-cal-month-pill${isBar ? ' is-bar' : ''} is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}${isOccSelected ? ' is-selected' : ''}`}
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
                      ) : !isBar ? (
                        <span className="lth-cal-pill-dot" aria-hidden="true" />
                      ) : null}
                      {!isBar && occ.startTime ? (
                        <span className="lth-cal-pill-time lth-cal-tabular">
                          {formatTimeShort(occ.startTime, locale)}
                        </span>
                      ) : null}
                      <span className="lth-cal-pill-title">{occ.summary}</span>
                    </button>
                  );
                })}

                {overflow > 0 ? (
                  <button
                    type="button"
                    className="lth-cal-more-btn"
                    onClick={() => selectDate(dateKey, true)}
                  >
                    {t('calendar.month.moreEvents', { count: overflow })}
                  </button>
                ) : null}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
