import type { CalendarOccurrenceItem, CalendarViewMode, CivilDate } from './types';

export const CALENDAR_COLORS = [
  '#2563eb',
  '#0f766e',
  '#7c3aed',
  '#d97706',
  '#dc2626',
  '#db2777',
  '#0284c7',
  '#16a34a',
] as const;

export const COMMON_TIME_ZONES = [
  'UTC',
  'Asia/Shanghai',
  'Asia/Tokyo',
  'Asia/Seoul',
  'Asia/Singapore',
  'Europe/London',
  'Europe/Berlin',
  'America/New_York',
  'America/Chicago',
  'America/Los_Angeles',
  'Australia/Sydney',
] as const;

export const HOUR_HEIGHT_PX = 56;
export const DEFAULT_TIMELINE_SCROLL_TOP = 7.5 * HOUR_HEIGHT_PX;
export const HOURS_IN_DAY = Array.from({ length: 24 }, (_, index) => index);

export function getLocalTimeZone(): string {
  try {
    const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
    return tz && tz.trim().length > 0 ? tz : 'UTC';
  } catch {
    return 'UTC';
  }
}

export function todayDateKey(): string {
  return dateToKey(new Date());
}

export function dateToKey(date: Date): string {
  const y = String(date.getFullYear()).padStart(4, '0');
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function civilToKey(date: CivilDate): string {
  const y = String(date.year).padStart(4, '0');
  const m = String(date.month).padStart(2, '0');
  const d = String(date.day).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function keyToCivil(dateKey: string): CivilDate {
  const [yStr, mStr, dStr] = dateKey.split('-');
  const year = Number(yStr) || new Date().getFullYear();
  const month = Number(mStr) || 1;
  const day = Number(dStr) || 1;
  return { year, month, day };
}

export function keyToLocalDate(dateKey: string): Date {
  const { year, month, day } = keyToCivil(dateKey);
  return new Date(year, month - 1, day, 0, 0, 0, 0);
}

export function addDaysToKey(dateKey: string, delta: number): string {
  const date = keyToLocalDate(dateKey);
  date.setDate(date.getDate() + delta);
  return dateToKey(date);
}

export function addMonthsToKey(dateKey: string, delta: number): string {
  const { year, month, day } = keyToCivil(dateKey);
  const firstOfTarget = new Date(year, month - 1 + delta, 1);
  const lastDay = new Date(firstOfTarget.getFullYear(), firstOfTarget.getMonth() + 1, 0).getDate();
  const clampedDay = Math.min(day, lastDay);
  return dateToKey(new Date(firstOfTarget.getFullYear(), firstOfTarget.getMonth(), clampedDay));
}

export function addYearsToKey(dateKey: string, delta: number): string {
  return addMonthsToKey(dateKey, delta * 12);
}

export function stepAnchorDate(
  dateKey: string,
  viewMode: CalendarViewMode,
  direction: -1 | 1,
): string {
  switch (viewMode) {
    case 'day':
      return addDaysToKey(dateKey, direction);
    case 'week':
      return addDaysToKey(dateKey, direction * 7);
    case 'month':
      return addMonthsToKey(dateKey, direction);
    case 'year':
      return addYearsToKey(dateKey, direction);
  }
}

/**
 * Returns the Monday-first start of the week containing `dateKey`.
 */
export function startOfWeekKey(dateKey: string): string {
  const date = keyToLocalDate(dateKey);
  const dayOfWeek = date.getDay(); // 0 = Sun, 1 = Mon, ...
  const offsetFromMonday = (dayOfWeek + 6) % 7;
  date.setDate(date.getDate() - offsetFromMonday);
  return dateToKey(date);
}

export function getWeekDateKeys(anchorDateKey: string): string[] {
  const monday = startOfWeekKey(anchorDateKey);
  return Array.from({ length: 7 }, (_, idx) => addDaysToKey(monday, idx));
}

export function getMonthGridDateKeys(year: number, monthIndex: number): string[] {
  const firstOfMonth = new Date(year, monthIndex, 1);
  const offset = (firstOfMonth.getDay() + 6) % 7; // Monday-first
  const gridStart = new Date(year, monthIndex, 1 - offset);
  return Array.from({ length: 42 }, (_, idx) => {
    const cell = new Date(gridStart.getFullYear(), gridStart.getMonth(), gridStart.getDate() + idx);
    return dateToKey(cell);
  });
}

export function periodKeyFor(viewMode: CalendarViewMode, anchorDateKey: string): string {
  switch (viewMode) {
    case 'day':
      return anchorDateKey;
    case 'week':
      return startOfWeekKey(anchorDateKey);
    case 'month':
      return anchorDateKey.slice(0, 7);
    case 'year':
      return anchorDateKey.slice(0, 4);
  }
}

/**
 * Padded year window `[Jan 1 - 7d, Dec 31 + 14d]` so switching Day/Week/Month/Year
 * and stepping periods inside the same year hits one warm query cache synchronously.
 */
export function computeYearWindowRange(year: number) {
  const start = new Date(year, 0, 1 - 7, 0, 0, 0, 0);
  const end = new Date(year, 11, 31 + 15, 0, 0, 0, 0);
  return {
    startKey: dateToKey(start),
    endKey: dateToKey(end),
    startIso: start.toISOString(),
    endIso: end.toISOString(),
  };
}

const WEEKDAY_KEYS = ['mon', 'tue', 'wed', 'thu', 'fri', 'sat', 'sun'] as const;

export interface WeekdayLabel {
  readonly key: string;
  readonly label: string;
}

export function getWeekdayLabels(
  locale: string,
  style: 'short' | 'narrow' = 'short',
): WeekdayLabel[] {
  const formatter = new Intl.DateTimeFormat(locale, { weekday: style });
  // 2026-01-05 is a Monday.
  return WEEKDAY_KEYS.map((key, index) => ({
    key,
    label: formatter.format(new Date(2026, 0, 5 + index)),
  }));
}

export function formatRangeHeading(
  anchorDateKey: string,
  viewMode: CalendarViewMode,
  locale: string,
  compact = false,
): string {
  const anchor = keyToLocalDate(anchorDateKey);
  if (viewMode === 'day') {
    if (compact) {
      return new Intl.DateTimeFormat(locale, {
        month: 'short',
        day: 'numeric',
        weekday: 'short',
      }).format(anchor);
    }
    return new Intl.DateTimeFormat(locale, {
      weekday: 'long',
      year: 'numeric',
      month: 'long',
      day: 'numeric',
    }).format(anchor);
  }
  if (viewMode === 'week') {
    const weekKeys = getWeekDateKeys(anchorDateKey);
    const first = keyToLocalDate(weekKeys[0]);
    const last = keyToLocalDate(weekKeys[6]);
    return new Intl.DateTimeFormat(locale, {
      month: 'short',
      day: 'numeric',
      year: compact && first.getFullYear() === last.getFullYear() ? undefined : 'numeric',
    }).formatRange(first, last);
  }
  if (viewMode === 'month') {
    return new Intl.DateTimeFormat(locale, {
      year: 'numeric',
      month: compact ? 'short' : 'long',
    }).format(anchor);
  }
  return new Intl.DateTimeFormat(locale, { year: 'numeric' }).format(anchor);
}

export function formatTimeShort(iso: string, locale: string): string {
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return '';
  }
  return new Intl.DateTimeFormat(locale, {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(parsed);
}

export function formatDateShort(dateKey: string, locale: string): string {
  return new Intl.DateTimeFormat(locale, {
    month: 'short',
    day: 'numeric',
    weekday: 'short',
  }).format(keyToLocalDate(dateKey));
}

export function formatDateLong(dateKey: string, locale: string): string {
  return new Intl.DateTimeFormat(locale, {
    year: 'numeric',
    month: 'long',
    day: 'numeric',
    weekday: 'long',
  }).format(keyToLocalDate(dateKey));
}

export function formatTimestampRelative(iso: string | null, locale: string): string {
  if (!iso) {
    return '';
  }
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return '';
  }
  return new Intl.DateTimeFormat(locale, {
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(parsed);
}

export function isMultiDayOccurrence(occ: CalendarOccurrenceItem): boolean {
  const startKey = civilToKey(occ.startDate);
  const endKey = civilToKey(occ.endDate);
  return endKey > addDaysToKey(startKey, 1);
}

export function compareOccurrencesForCell(
  left: CalendarOccurrenceItem,
  right: CalendarOccurrenceItem,
): number {
  const leftAllDay = left.allDay || isMultiDayOccurrence(left) ? 1 : 0;
  const rightAllDay = right.allDay || isMultiDayOccurrence(right) ? 1 : 0;
  if (leftAllDay !== rightAllDay) {
    return rightAllDay - leftAllDay;
  }
  if (left.startTime !== right.startTime) {
    return left.startTime.localeCompare(right.startTime);
  }
  const leftPri = left.priority > 0 ? left.priority : 10;
  const rightPri = right.priority > 0 ? right.priority : 10;
  if (leftPri !== rightPri) {
    return leftPri - rightPri;
  }
  return left.summary.localeCompare(right.summary);
}

/**
 * Indexes occurrences by viewer-local `YYYY-MM-DD` date key for O(1) day/week/month/year lookups.
 */
export function indexOccurrencesByDate(
  occurrences: readonly CalendarOccurrenceItem[],
  range: ReturnType<typeof computeYearWindowRange>,
): ReadonlyMap<string, readonly CalendarOccurrenceItem[]> {
  const map = new Map<string, CalendarOccurrenceItem[]>();
  for (const occ of occurrences) {
    let cursor = civilToKey(occ.startDate);
    const endKey = civilToKey(occ.endDate);
    if (cursor < range.startKey) cursor = range.startKey;
    while (cursor < endKey && cursor < range.endKey) {
      const bucket = map.get(cursor);
      if (bucket) {
        bucket.push(occ);
      } else {
        map.set(cursor, [occ]);
      }
      cursor = addDaysToKey(cursor, 1);
    }
  }
  for (const list of map.values()) {
    list.sort(compareOccurrencesForCell);
  }
  return map;
}

export interface PackedTimelineItem {
  readonly occurrence: CalendarOccurrenceItem;
  readonly startMinute: number;
  readonly endMinute: number;
  readonly startsHere: boolean;
  readonly endsHere: boolean;
  readonly column: number;
  readonly columnCount: number;
}

/**
 * Packs overlapping timed occurrences for a single local day into side-by-side columns.
 */
export function packTimedOccurrencesForDay(
  occurrences: readonly CalendarOccurrenceItem[],
  dateKey: string,
): PackedTimelineItem[] {
  const dayStart = keyToLocalDate(dateKey).getTime();
  const dayEnd = keyToLocalDate(addDaysToKey(dateKey, 1)).getTime();
  const clockMinute = (instant: number) => {
    const time = new Date(instant);
    return time.getHours() * 60 + time.getMinutes() + time.getSeconds() / 60;
  };

  type Segment = Omit<PackedTimelineItem, 'column' | 'columnCount'>;
  // Reserve room for short labels without shifting the recorded time boundaries.
  const packingEnd = (seg: Segment) => Math.max(seg.startMinute + 28, seg.endMinute);
  const segments: Segment[] = [];
  for (const occ of occurrences) {
    if (occ.allDay || !occ.startTime) continue;
    const start = Date.parse(occ.startTime);
    const end = occ.endTime ? Date.parse(occ.endTime) : start;
    if (Number.isNaN(start) || Number.isNaN(end)) continue;
    if (start >= dayEnd || (end <= dayStart && start < dayStart)) continue;
    const startMinute = start < dayStart ? 0 : clockMinute(start);
    segments.push({
      occurrence: occ,
      startMinute,
      endMinute: end >= dayEnd ? 1440 : Math.max(startMinute, clockMinute(end)),
      startsHere: start >= dayStart,
      endsHere: end <= dayEnd,
    });
  }

  segments.sort((a, b) => {
    if (a.startMinute !== b.startMinute) {
      return a.startMinute - b.startMinute;
    }
    if (b.endMinute !== a.endMinute) {
      return b.endMinute - a.endMinute;
    }
    return a.occurrence.summary.localeCompare(b.occurrence.summary);
  });

  const packed: PackedTimelineItem[] = [];
  let cluster: Segment[] = [];
  let clusterEnd = -1;

  const flushCluster = () => {
    if (cluster.length === 0) {
      return;
    }
    const colEnds: number[] = [];
    const assigned: Array<{ seg: Segment; col: number }> = [];
    for (const seg of cluster) {
      let placed = -1;
      for (let col = 0; col < colEnds.length; col += 1) {
        if (colEnds[col] <= seg.startMinute) {
          placed = col;
          colEnds[col] = packingEnd(seg);
          break;
        }
      }
      if (placed === -1) {
        placed = colEnds.length;
        colEnds.push(packingEnd(seg));
      }
      assigned.push({ seg, col: placed });
    }
    const totalCols = Math.max(1, colEnds.length);
    for (const item of assigned) {
      packed.push({
        ...item.seg,
        column: item.col,
        columnCount: totalCols,
      });
    }
    cluster = [];
    clusterEnd = -1;
  };

  for (const seg of segments) {
    if (cluster.length > 0 && seg.startMinute >= clusterEnd) {
      flushCluster();
    }
    cluster.push(seg);
    clusterEnd = Math.max(clusterEnd, packingEnd(seg));
  }
  flushCluster();

  return packed;
}

export function getSafeExternalUrl(raw: string | null | undefined): string | null {
  const trimmed = raw?.trim();
  if (!trimmed) {
    return null;
  }
  try {
    const parsed = new URL(trimmed);
    if (parsed.protocol === 'http:' || parsed.protocol === 'https:') {
      return parsed.href;
    }
    return null;
  } catch {
    return null;
  }
}

export type RecurrencePreset = 'none' | 'daily' | 'weekly' | 'monthly' | 'yearly' | 'custom';

export function detectRecurrencePreset(rrule: string): RecurrencePreset {
  const normalized = rrule
    .trim()
    .toUpperCase()
    .replace(/^RRULE:/, '');
  if (!normalized) {
    return 'none';
  }
  if (normalized === 'FREQ=DAILY') {
    return 'daily';
  }
  if (normalized === 'FREQ=WEEKLY') {
    return 'weekly';
  }
  if (normalized === 'FREQ=MONTHLY') {
    return 'monthly';
  }
  if (normalized === 'FREQ=YEARLY') {
    return 'yearly';
  }
  return 'custom';
}

export function rruleForPreset(preset: RecurrencePreset, customRule: string): string {
  switch (preset) {
    case 'none':
      return '';
    case 'daily':
      return 'FREQ=DAILY';
    case 'weekly':
      return 'FREQ=WEEKLY';
    case 'monthly':
      return 'FREQ=MONTHLY';
    case 'yearly':
      return 'FREQ=YEARLY';
    case 'custom':
      return customRule.trim().replace(/^RRULE:/i, '');
  }
}

export function triggerFileDownload(content: string, filename: string): void {
  const blob = new Blob([content], { type: 'text/calendar;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = filename.endsWith('.ics') ? filename : `${filename}.ics`;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
