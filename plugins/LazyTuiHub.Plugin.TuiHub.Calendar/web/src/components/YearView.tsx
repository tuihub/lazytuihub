import { Badge, Link } from '@react-spectrum/s2';
import FlagIcon from '@react-spectrum/s2/icons/Flag';
import OpenInIcon from '@react-spectrum/s2/icons/OpenIn';
import PluginIcon from '@react-spectrum/s2/icons/Plugin';
import StarFilledIcon from '@react-spectrum/s2/icons/StarFilled';
import { useMemo } from 'react';
import {
  civilToKey,
  dateToKey,
  formatDateShort,
  getSafeInternalRoute,
  getWeekdayLabels,
  keyToCivil,
  todayDateKey,
} from '../dateUtils';
import { resolveCalendarDisplayName, useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type {
  CalendarInfo,
  CalendarOccurrenceItem,
  ChronicleDayBucketItem,
  ChronicleSummaryData,
} from '../types';

interface YearViewProps {
  readonly anchorDateKey: string;
  readonly summary: ChronicleSummaryData | undefined;
  readonly calendarsByName: ReadonlyMap<string, CalendarInfo>;
}

const MONTHS = Array.from({ length: 12 }, (_, idx) => idx);

function heatLevelClass(bucket: ChronicleDayBucketItem | undefined): string {
  if (!bucket || bucket.totalCount === 0) {
    return 'is-level-0';
  }
  if (bucket.highestImportance === 'LANDMARK') {
    return 'is-level-landmark';
  }
  if (bucket.highestImportance === 'HIGH' || bucket.milestoneCount > 0) {
    return 'is-level-high';
  }
  if (bucket.totalCount >= 3) {
    return 'is-level-3';
  }
  if (bucket.totalCount >= 2) {
    return 'is-level-2';
  }
  return 'is-level-1';
}

export function YearView({ anchorDateKey, summary, calendarsByName }: YearViewProps) {
  const { locale, t } = useCalendarI18n();
  const selectedOccurrence = useCalendarStore((s) => s.selectedOccurrence);
  const drillToMonth = useCalendarStore((s) => s.drillToMonth);
  const drillToDay = useCalendarStore((s) => s.drillToDay);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);

  const year = keyToCivil(anchorDateKey).year;
  const todayKey = todayDateKey();
  const weekdays = useMemo(() => getWeekdayLabels(locale, 'narrow'), [locale]);
  const monthFormatter = useMemo(
    () => new Intl.DateTimeFormat(locale, { month: 'long' }),
    [locale],
  );

  const bucketsByDate = useMemo(() => {
    const map = new Map<string, ChronicleDayBucketItem>();
    for (const bucket of summary?.dayBuckets ?? []) {
      map.set(bucket.dateKey, bucket);
    }
    return map;
  }, [summary]);

  const monthGroups = useMemo(() => {
    const groups = new Map<number, CalendarOccurrenceItem[]>();
    for (const item of summary?.highlights ?? []) {
      const month = item.startDate.month;
      const list = groups.get(month) ?? [];
      list.push(item);
      groups.set(month, list);
    }
    return [...groups.entries()].sort((a, b) => b[0] - a[0]);
  }, [summary]);

  const totals = summary?.totals;

  return (
    <div className="lth-cal-year-view">
      {/* 1. 12-Month Activity & Importance Heatmap */}
      <section className="lth-cal-year-section">
        <div className="lth-cal-year-section-head">
          <h2 className="lth-cal-year-heading">{t('calendar.year.heatmapTitle')}</h2>
          <div className="lth-cal-heatmap-legend" aria-hidden="true">
            <span>{t('calendar.year.legendLess')}</span>
            <span className="lth-cal-heat-swatch is-level-0" />
            <span className="lth-cal-heat-swatch is-level-1" />
            <span className="lth-cal-heat-swatch is-level-2" />
            <span className="lth-cal-heat-swatch is-level-3" />
            <span className="lth-cal-heat-swatch is-level-high" />
            <span>{t('calendar.year.legendMore')}</span>
            <span className="lth-cal-heat-swatch is-level-landmark" />
            <span>{t('calendar.year.legendLandmark')}</span>
          </div>
        </div>

        <div className="lth-cal-year-months-grid">
          {MONTHS.map((monthIndex) => {
            const firstDate = new Date(year, monthIndex, 1);
            const monthLabel = monthFormatter.format(firstDate);
            const daysInMonth = new Date(year, monthIndex + 1, 0).getDate();
            const leadingBlanks = (firstDate.getDay() + 6) % 7;
            const monthStartKey = dateToKey(firstDate);
            const blankSlots = Array.from(
              { length: leadingBlanks },
              (_, offset) => `${year}-${monthIndex + 1}-pad-${offset + 1}`,
            );

            return (
              <div key={monthIndex} className="lth-cal-year-month-card">
                <button
                  type="button"
                  className="lth-cal-year-month-title"
                  aria-label={t('calendar.year.openMonthAria', { month: monthLabel })}
                  onClick={() => drillToMonth(monthStartKey)}
                >
                  {monthLabel}
                </button>
                <div className="lth-cal-year-weekdays" aria-hidden="true">
                  {weekdays.map((wd) => (
                    <span key={wd.key}>{wd.label}</span>
                  ))}
                </div>
                <div className="lth-cal-year-days">
                  {blankSlots.map((slotKey) => (
                    <span key={slotKey} className="lth-cal-year-blank" aria-hidden="true" />
                  ))}
                  {Array.from({ length: daysInMonth }, (_, dayOffset) => {
                    const dayNum = dayOffset + 1;
                    const dayKey = dateToKey(new Date(year, monthIndex, dayNum));
                    const bucket = bucketsByDate.get(dayKey);
                    const isToday = dayKey === todayKey;
                    const tooltip = bucket
                      ? t('calendar.year.dayTooltip', {
                          date: dayKey,
                          total: bucket.totalCount,
                          milestones: bucket.milestoneCount,
                          records: bucket.recordCount,
                          schedules: bucket.scheduleCount,
                        })
                      : dayKey;
                    return (
                      <button
                        key={dayKey}
                        type="button"
                        title={tooltip}
                        className={`lth-cal-year-day lth-cal-tabular ${heatLevelClass(bucket)}${isToday ? ' is-today' : ''}`}
                        onClick={() => drillToDay(dayKey)}
                      >
                        {dayNum}
                      </button>
                    );
                  })}
                </div>
              </div>
            );
          })}
        </div>
      </section>

      {/* 2. Annual Achievement & Footprint Chronicle */}
      <section className="lth-cal-year-section">
        <div className="lth-cal-year-section-head">
          <h2 className="lth-cal-year-heading">{t('calendar.year.chronicleTitle')}</h2>
        </div>

        <div className="lth-cal-chronicle-stats">
          <div className="lth-cal-stat-card is-milestone">
            <span className="lth-cal-stat-value lth-cal-tabular">
              {totals?.milestoneCount ?? 0}
            </span>
            <span className="lth-cal-stat-label">{t('calendar.year.statMilestones')}</span>
          </div>
          <div className="lth-cal-stat-card is-record">
            <span className="lth-cal-stat-value lth-cal-tabular">{totals?.recordCount ?? 0}</span>
            <span className="lth-cal-stat-label">{t('calendar.year.statRecords')}</span>
          </div>
          <div className="lth-cal-stat-card is-schedule">
            <span className="lth-cal-stat-value lth-cal-tabular">{totals?.scheduleCount ?? 0}</span>
            <span className="lth-cal-stat-label">{t('calendar.year.statSchedules')}</span>
          </div>
          <div className="lth-cal-stat-card is-landmark">
            <span className="lth-cal-stat-value lth-cal-tabular">
              {totals?.landmarkImportanceCount ?? 0}
            </span>
            <span className="lth-cal-stat-label">{t('calendar.year.statLandmarks')}</span>
          </div>
        </div>

        {monthGroups.length === 0 ? (
          <div className="lth-cal-chronicle-empty">
            {t('calendar.year.emptyChronicle', { year })}
          </div>
        ) : (
          <div className="lth-cal-chronicle-timeline">
            {monthGroups.map(([monthNum, items]) => {
              const monthHeading = monthFormatter.format(new Date(year, monthNum - 1, 1));
              return (
                <div key={monthNum} className="lth-cal-chronicle-month-group">
                  <h3 className="lth-cal-chronicle-month-heading">{monthHeading}</h3>
                  <div className="lth-cal-chronicle-cards">
                    {items.map((occ) => {
                      const cal = calendarsByName.get(occ.calendar);
                      const calName = cal ? resolveCalendarDisplayName(cal, locale) : occ.calendar;
                      const safeRoute = getSafeInternalRoute(occ.targetReference?.routeUri);
                      const attrEntries = Object.entries(occ.attributes);
                      const isSelected = selectedOccurrence?.occurrenceKey === occ.occurrenceKey;
                      const dateStr = formatDateShort(civilToKey(occ.startDate), locale);
                      const importanceVariant =
                        occ.importance === 'LANDMARK'
                          ? 'notice'
                          : occ.importance === 'HIGH'
                            ? 'informative'
                            : 'neutral';

                      return (
                        <div
                          key={occ.occurrenceKey}
                          className={`lth-cal-chronicle-card is-${occ.semanticKind.toLowerCase()} is-imp-${occ.importance.toLowerCase()}${isSelected ? ' is-selected' : ''}`}
                          style={{ '--cal-accent': occ.calendarColor } as React.CSSProperties}
                        >
                          <button
                            type="button"
                            className="lth-cal-chronicle-card-main"
                            onClick={() => selectOccurrence(occ, true)}
                          >
                            <div className="lth-cal-chronicle-card-top">
                              <span className="lth-cal-chronicle-date lth-cal-tabular">
                                {dateStr}
                              </span>
                              <div className="lth-cal-chronicle-badges">
                                <Badge size="S" variant="neutral" fillStyle="subtle">
                                  {t(`calendar.semantic.${occ.semanticKind}`)}
                                </Badge>
                                {occ.importance !== 'EVENT_IMPORTANCE_UNSPECIFIED' ? (
                                  <Badge size="S" variant={importanceVariant} fillStyle="subtle">
                                    {t(`calendar.importance.${occ.importance}`)}
                                  </Badge>
                                ) : null}
                                {occ.badge ? (
                                  <span className="lth-cal-badge-token">{occ.badge}</span>
                                ) : null}
                              </div>
                            </div>

                            <div className="lth-cal-chronicle-title-row">
                              {occ.importance === 'LANDMARK' ? (
                                <span className="lth-cal-chronicle-star">
                                  <StarFilledIcon />
                                </span>
                              ) : occ.semanticKind === 'MILESTONE' ? (
                                <span className="lth-cal-chronicle-flag">
                                  <FlagIcon />
                                </span>
                              ) : null}
                              <span className="lth-cal-chronicle-title">{occ.summary}</span>
                            </div>

                            {occ.description ? (
                              <p className="lth-cal-chronicle-desc">{occ.description}</p>
                            ) : null}

                            <div className="lth-cal-chronicle-provenance">
                              <span
                                className="lth-cal-cal-dot-sm"
                                style={{ backgroundColor: occ.calendarColor }}
                                aria-hidden="true"
                              />
                              <span>{calName}</span>
                              {occ.ownerPluginId ? (
                                <span className="lth-cal-plugin-pill">
                                  <PluginIcon />
                                  <span>{occ.ownerPluginId}</span>
                                </span>
                              ) : null}
                            </div>

                            {attrEntries.length > 0 ? (
                              <div className="lth-cal-attr-chips">
                                {attrEntries.map(([k, v]) => (
                                  <span key={k} className="lth-cal-attr-chip">
                                    <span className="lth-cal-attr-key">{k}:</span>{' '}
                                    <span className="lth-cal-attr-val">{v}</span>
                                  </span>
                                ))}
                              </div>
                            ) : null}
                          </button>

                          {safeRoute ? (
                            <div className="lth-cal-chronicle-card-footer">
                              <Link href={safeRoute}>
                                <span className="lth-cal-inline-link">
                                  <OpenInIcon />
                                  <span>{t('calendar.year.openTarget')}</span>
                                </span>
                              </Link>
                            </div>
                          ) : null}
                        </div>
                      );
                    })}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </section>
    </div>
  );
}
