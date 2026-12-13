import type { CalendarViewMode } from './types';

export interface CalendarRouteSnapshot {
  readonly viewMode: CalendarViewMode;
  readonly anchorDateKey: string;
  readonly selectedEventName: string | null;
  readonly searchQuery: string;
}

export type ParsedCalendarRoute =
  | { readonly bareRoot: true }
  | ({
      readonly bareRoot: false;
      readonly calendarParam: string | null;
      readonly needsReplace: boolean;
    } & CalendarRouteSnapshot);

const VALID_VIEWS: ReadonlySet<string> = new Set(['day', 'week', 'month', 'year']);
const ISO_DATE_RE = /^\d{4}-\d{2}-\d{2}$/;

function isValidIsoDateKey(value: string): boolean {
  if (!ISO_DATE_RE.test(value)) {
    return false;
  }
  const [y, m, d] = value.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d));
  return dt.getUTCFullYear() === y && dt.getUTCMonth() === m - 1 && dt.getUTCDate() === d;
}

export function normalizeSubHref(path: string, searchParams: URLSearchParams): string {
  const cleanPath = path.length > 1 && path.endsWith('/') ? path.slice(0, -1) : path;
  const search = searchParams.toString();
  return search ? `${cleanPath}?${search}` : cleanPath;
}

export function buildCalendarHref(snapshot: CalendarRouteSnapshot): string {
  const path = `/${snapshot.viewMode}/${snapshot.anchorDateKey}`;
  const params = new URLSearchParams();
  if (snapshot.selectedEventName) {
    params.set('event', snapshot.selectedEventName);
  }
  const trimmedSearch = snapshot.searchQuery.trim();
  if (trimmedSearch) {
    params.set('q', trimmedSearch);
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export function parseCalendarLocation(
  path: string,
  searchParams: URLSearchParams,
  defaultViewMode: CalendarViewMode,
  todayKey: string,
): ParsedCalendarRoute {
  const segments = path
    .split('/')
    .map((part) => part.trim())
    .filter((part) => part.length > 0);

  const hasQuery = Array.from(searchParams.keys()).length > 0;
  if (segments.length === 0 && !hasQuery) {
    return { bareRoot: true };
  }

  const eventParam = searchParams.get('event')?.trim() || null;
  const calendarParam = searchParams.get('calendar')?.trim() || null;
  const legacyDateParam = searchParams.get('date')?.trim() ?? '';
  const query = searchParams.get('q')?.trim() ?? '';

  let viewMode: CalendarViewMode = defaultViewMode;
  let anchorDateKey = todayKey;
  let needsReplace = Boolean(calendarParam || legacyDateParam);

  if (segments.length === 0) {
    needsReplace = true;
    if (isValidIsoDateKey(legacyDateParam)) {
      anchorDateKey = legacyDateParam;
      if (eventParam) {
        viewMode = 'day';
      }
    }
  } else {
    const first = segments[0];
    if (VALID_VIEWS.has(first)) {
      viewMode = first as CalendarViewMode;
      if (segments.length >= 2 && isValidIsoDateKey(segments[1])) {
        anchorDateKey = segments[1];
        if (segments.length > 2) {
          needsReplace = true;
        }
      } else {
        needsReplace = true;
      }
    } else {
      needsReplace = true;
    }
  }

  return {
    bareRoot: false,
    viewMode,
    anchorDateKey,
    selectedEventName: eventParam,
    searchQuery: query,
    calendarParam,
    needsReplace,
  };
}
