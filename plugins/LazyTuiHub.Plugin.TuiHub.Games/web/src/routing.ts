import type { MainSection, ShelfScope, ShelfSort } from './types';

export interface GamesRouteSnapshot {
  readonly section: MainSection;
  readonly scope: ShelfScope;
  readonly connectionId: string | null;
  readonly selectedGameId: string | null;
  readonly query: string;
  readonly category: string | null;
  readonly provider: string | null;
  readonly sort: ShelfSort;
}

export type ParsedGamesRoute =
  | { readonly bareRoot: true }
  | ({
      readonly bareRoot: false;
      readonly needsReplace: boolean;
    } & GamesRouteSnapshot);

const VALID_SORTS: ReadonlySet<string> = new Set(['Title', 'Recently played', 'Most played']);

function decodeSegment(segment: string): string | null {
  try {
    return decodeURIComponent(segment);
  } catch {
    return null;
  }
}

export function normalizeSubHref(path: string, searchParams: URLSearchParams): string {
  const cleanPath = path.length > 1 && path.endsWith('/') ? path.slice(0, -1) : path;
  const search = searchParams.toString();
  return search ? `${cleanPath}?${search}` : cleanPath;
}

export function buildGamesPath(
  section: MainSection,
  scope: ShelfScope,
  connectionId: string | null,
): string {
  if (section === 'sources') {
    return '/sources';
  }
  if (connectionId) {
    return `/connections/${encodeURIComponent(connectionId)}`;
  }
  switch (scope) {
    case 'Installed':
      return '/installed';
    case 'Online':
      return '/online';
    case 'Needs match':
      return '/needs-match';
    default:
      return '/all';
  }
}

export function buildGamesHref(snapshot: GamesRouteSnapshot): string {
  const path = buildGamesPath(snapshot.section, snapshot.scope, snapshot.connectionId);
  if (snapshot.section === 'sources') {
    return path;
  }
  const params = new URLSearchParams();
  if (snapshot.selectedGameId) {
    params.set('game', snapshot.selectedGameId);
  }
  const trimmedQuery = snapshot.query.trim();
  if (trimmedQuery) {
    params.set('q', trimmedQuery);
  }
  if (snapshot.category) {
    params.set('category', snapshot.category);
  }
  if (snapshot.provider) {
    params.set('provider', snapshot.provider);
  }
  if (snapshot.sort !== 'Title') {
    params.set('sort', snapshot.sort);
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export function parseGamesLocation(
  path: string,
  searchParams: URLSearchParams,
  defaultSort: ShelfSort,
): ParsedGamesRoute {
  const segments = path
    .split('/')
    .map((part) => part.trim())
    .filter((part) => part.length > 0);

  const hasQuery = Array.from(searchParams.keys()).length > 0;
  if (segments.length === 0 && !hasQuery) {
    return { bareRoot: true };
  }

  const query = searchParams.get('q')?.trim() ?? '';
  const category = searchParams.get('category')?.trim() || null;
  const provider = searchParams.get('provider')?.trim() || null;
  const rawSort = searchParams.get('sort')?.trim() ?? '';
  const sort: ShelfSort = VALID_SORTS.has(rawSort) ? (rawSort as ShelfSort) : defaultSort;
  let selectedGameId = searchParams.get('game')?.trim() || null;

  let section: MainSection = 'library';
  let scope: ShelfScope = 'All';
  let connectionId: string | null = null;
  let needsReplace = false;

  if (segments.length === 0) {
    needsReplace = true;
  } else {
    const first = segments[0];
    if (first === 'sources') {
      section = 'sources';
      selectedGameId = null;
      if (segments.length > 1 || hasQuery) {
        needsReplace = true;
      }
    } else if (first === 'all') {
      scope = 'All';
      if (segments.length > 1) {
        needsReplace = true;
      }
    } else if (first === 'installed') {
      scope = 'Installed';
      if (segments.length > 1) {
        needsReplace = true;
      }
    } else if (first === 'online') {
      scope = 'Online';
      if (segments.length > 1) {
        needsReplace = true;
      }
    } else if (first === 'needs-match') {
      scope = 'Needs match';
      if (segments.length > 1) {
        needsReplace = true;
      }
    } else if (first === 'connections' && segments.length >= 2) {
      const decoded = decodeSegment(segments[1]);
      if (decoded) {
        connectionId = decoded;
        scope = 'All';
        if (segments.length > 2) {
          needsReplace = true;
        }
      } else {
        needsReplace = true;
      }
    } else if (first === 'game' && segments.length >= 2) {
      const decoded = decodeSegment(segments[1]);
      if (decoded) {
        selectedGameId = decoded;
      }
      needsReplace = true;
    } else {
      needsReplace = true;
    }
  }

  return {
    bareRoot: false,
    section,
    scope,
    connectionId,
    selectedGameId,
    query: section === 'sources' ? '' : query,
    category: section === 'sources' ? null : category,
    provider: section === 'sources' ? null : provider,
    sort,
    needsReplace,
  };
}
