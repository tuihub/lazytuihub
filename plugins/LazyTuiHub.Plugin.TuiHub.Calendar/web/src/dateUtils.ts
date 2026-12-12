import type {
  CalendarOccurrenceItem,
  CalendarViewMode,
  CivilDate,
  EventImportance,
  EventSemanticKind,
  ImportanceFilterMode,
  SemanticFilterMode,
} from './types';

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
  const now = new Date();
  return dateToKey(now);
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

export function computeQueryRange(
  anchorDateKey: string,
  viewMode: CalendarViewMode,
): { startIso: string; endIso: string } {
  const { year, month } = keyToCivil(anchorDateKey);
  let start: Date;
  let end: Date;

  if (viewMode === 'day') {
    start = keyToLocalDate(anchorDateKey);
    end = new Date(start.getFullYear(), start.getMonth(), start.getDate() + 1);
  } else if (viewMode === 'week') {
    const monday = keyToLocalDate(startOfWeekKey(anchorDateKey));
    start = monday;
    end = new Date(monday.getFullYear(), monday.getMonth(), monday.getDate() + 7);
  } else if (viewMode === 'month') {
    const gridKeys = getMonthGridDateKeys(year, month - 1);
    start = keyToLocalDate(gridKeys[0]);
    const last = keyToLocalDate(gridKeys[gridKeys.length - 1]);
    end = new Date(last.getFullYear(), last.getMonth(), last.getDate() + 1);
  } else {
    start = new Date(year, 0, 1, 0, 0, 0, 0);
    end = new Date(year + 1, 0, 1, 0, 0, 0, 0);
  }

  return {
    startIso: start.toISOString(),
    endIso: end.toISOString(),
  };
}

export function formatRangeHeading(
  anchorDateKey: string,
  viewMode: CalendarViewMode,
  locale: string,
): string {
  const anchor = keyToLocalDate(anchorDateKey);
  if (viewMode === 'day') {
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
    const sameMonth =
      first.getFullYear() === last.getFullYear() && first.getMonth() === last.getMonth();
    const startFmt = new Intl.DateTimeFormat(locale, {
      month: 'short',
      day: 'numeric',
      year: first.getFullYear() !== last.getFullYear() ? 'numeric' : undefined,
    }).format(first);
    const endFmt = new Intl.DateTimeFormat(locale, {
      month: sameMonth ? undefined : 'short',
      day: 'numeric',
      year: 'numeric',
    }).format(last);
    return `${startFmt} – ${endFmt}`;
  }
  if (viewMode === 'month') {
    return new Intl.DateTimeFormat(locale, {
      year: 'numeric',
      month: 'long',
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

export function semanticKindsForFilter(mode: SemanticFilterMode): EventSemanticKind[] | undefined {
  if (mode === 'schedules') {
    return ['SCHEDULE'];
  }
  if (mode === 'chronicle') {
    return ['RECORD', 'MILESTONE'];
  }
  return undefined;
}

export function minImportanceForFilter(mode: ImportanceFilterMode): EventImportance | undefined {
  if (mode === 'all') {
    return undefined;
  }
  return mode;
}

export function importanceRank(importance: EventImportance): number {
  switch (importance) {
    case 'LANDMARK':
      return 4;
    case 'HIGH':
      return 3;
    case 'NORMAL':
      return 2;
    case 'LOW':
      return 1;
    default:
      return 0;
  }
}

export function occurrenceIntersectsDate(occ: CalendarOccurrenceItem, dateKey: string): boolean {
  const startKey = civilToKey(occ.startDate);
  const endKey = civilToKey(occ.endDate);
  if (endKey > startKey) {
    return dateKey >= startKey && dateKey < endKey;
  }
  return dateKey === startKey;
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
  const impDiff = importanceRank(right.importance) - importanceRank(left.importance);
  if (impDiff !== 0) {
    return impDiff;
  }
  const leftMilestone = left.semanticKind === 'MILESTONE' ? 1 : 0;
  const rightMilestone = right.semanticKind === 'MILESTONE' ? 1 : 0;
  if (leftMilestone !== rightMilestone) {
    return rightMilestone - leftMilestone;
  }
  if (left.startTime !== right.startTime) {
    return left.startTime.localeCompare(right.startTime);
  }
  return left.summary.localeCompare(right.summary);
}

export interface PackedTimelineItem {
  readonly occurrence: CalendarOccurrenceItem;
  readonly startMinute: number;
  readonly endMinute: number;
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
  const dayEnd = dayStart + 24 * 60 * 60 * 1000;

  interface Segment {
    occ: CalendarOccurrenceItem;
    startMin: number;
    endMin: number;
  }

  const segments: Segment[] = [];
  for (const occ of occurrences) {
    if (occ.allDay || !occ.startTime) {
      continue;
    }
    const rawStart = new Date(occ.startTime).getTime();
    const rawEnd = occ.endTime ? new Date(occ.endTime).getTime() : rawStart;
    if (Number.isNaN(rawStart) || Number.isNaN(rawEnd)) {
      continue;
    }
    const clippedStart = Math.max(rawStart, dayStart);
    const clippedEnd = Math.min(Math.max(rawEnd, rawStart), dayEnd);
    if (clippedStart >= dayEnd || (clippedEnd <= dayStart && rawStart < dayStart)) {
      continue;
    }
    if (rawEnd < dayStart || rawStart >= dayEnd) {
      continue;
    }
    const startMin = Math.max(0, Math.floor((clippedStart - dayStart) / 60_000));
    const endMin = Math.min(
      24 * 60,
      Math.max(startMin + 28, Math.ceil((clippedEnd - dayStart) / 60_000)),
    );
    segments.push({ occ, startMin, endMin });
  }

  segments.sort((a, b) => {
    if (a.startMin !== b.startMin) {
      return a.startMin - b.startMin;
    }
    if (b.endMin !== a.endMin) {
      return b.endMin - a.endMin;
    }
    return a.occ.summary.localeCompare(b.occ.summary);
  });

  // Partition into overlap clusters so columnCount is tight per cluster.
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
        if (colEnds[col] <= seg.startMin) {
          placed = col;
          colEnds[col] = seg.endMin;
          break;
        }
      }
      if (placed === -1) {
        placed = colEnds.length;
        colEnds.push(seg.endMin);
      }
      assigned.push({ seg, col: placed });
    }
    const totalCols = Math.max(1, colEnds.length);
    for (const item of assigned) {
      packed.push({
        occurrence: item.seg.occ,
        startMinute: item.seg.startMin,
        endMinute: item.seg.endMin,
        column: item.col,
        columnCount: totalCols,
      });
    }
    cluster = [];
    clusterEnd = -1;
  };

  for (const seg of segments) {
    if (cluster.length > 0 && seg.startMin >= clusterEnd) {
      flushCluster();
    }
    cluster.push(seg);
    clusterEnd = Math.max(clusterEnd, seg.endMin);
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

export function getSafeInternalRoute(raw: string | null | undefined): string | null {
  const trimmed = raw?.trim();
  if (!trimmed) {
    return null;
  }
  if (trimmed.startsWith('/') && !trimmed.startsWith('//') && !trimmed.includes('://')) {
    return trimmed;
  }
  return null;
}

export function toLocalDateInputValue(iso: string | null, fallbackDateKey: string): string {
  if (!iso) {
    return fallbackDateKey;
  }
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return fallbackDateKey;
  }
  return dateToKey(parsed);
}

export function toLocalTimeInputValue(iso: string | null, fallbackTime = '09:00'): string {
  if (!iso) {
    return fallbackTime;
  }
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return fallbackTime;
  }
  const hh = String(parsed.getHours()).padStart(2, '0');
  const mm = String(parsed.getMinutes()).padStart(2, '0');
  return `${hh}:${mm}`;
}

export function combineLocalDateAndTimeToIso(dateStr: string, timeStr: string): string {
  const [y, m, d] = dateStr.split('-').map(Number);
  const [hh, mm] = timeStr.split(':').map(Number);
  const dt = new Date(y || 2026, (m || 1) - 1, d || 1, hh || 0, mm || 0, 0, 0);
  return dt.toISOString();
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
