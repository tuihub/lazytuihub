import { normalizeColorGrid } from './palette';
import type { GalleryAspectBucket, GalleryScope, GallerySortKey } from './types';

const VALID_SCOPES: ReadonlySet<GalleryScope> = new Set([
  'all',
  'local',
  'online',
  'sets',
  'needs-match',
  'favorites',
  'origins',
]);

const VALID_ASPECTS: ReadonlySet<GalleryAspectBucket> = new Set([
  'landscape',
  'ultrawide',
  'portrait',
  'square',
]);

const VALID_SORTS: ReadonlySet<GallerySortKey> = new Set([
  'recent',
  'captured',
  'title',
  'rating',
  'size',
]);

export interface GalleryRouteFilters {
  readonly query?: string;
  readonly category?: string | null;
  readonly aspect?: GalleryAspectBucket | null;
  readonly creator?: string | null;
  readonly tag?: string | null;
  readonly gameId?: string | null;
  readonly originId?: string | null;
  readonly sort?: GallerySortKey | null;
  readonly colorGrid?: string;
}

export interface ParsedGalleryRoute {
  readonly scope: GalleryScope;
  readonly itemId: string | null;
  readonly query: string;
  readonly category: string | null;
  readonly aspect: GalleryAspectBucket | null;
  readonly creator: string | null;
  readonly tag: string | null;
  readonly gameId: string | null;
  readonly originId: string | null;
  readonly sort: GallerySortKey | null;
  readonly colorGrid: string;
}

function readOptional(searchParams: URLSearchParams, key: string): string | null {
  const value = searchParams.get(key);
  if (!value) {
    return null;
  }
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : null;
}

export function parseGalleryRoute(path: string, searchParams: URLSearchParams): ParsedGalleryRoute {
  const segment = path.replace(/^\/+|\/+$/g, '').split('/')[0] ?? '';
  const scope: GalleryScope = VALID_SCOPES.has(segment as GalleryScope)
    ? (segment as GalleryScope)
    : 'all';

  const rawAspect = readOptional(searchParams, 'aspect');
  const aspect: GalleryAspectBucket | null =
    rawAspect && VALID_ASPECTS.has(rawAspect as GalleryAspectBucket)
      ? (rawAspect as GalleryAspectBucket)
      : null;

  const rawSort = readOptional(searchParams, 'sort');
  const sort: GallerySortKey | null =
    rawSort && VALID_SORTS.has(rawSort as GallerySortKey) ? (rawSort as GallerySortKey) : null;

  return {
    scope,
    itemId: readOptional(searchParams, 'item'),
    query: searchParams.get('q') ?? '',
    category: readOptional(searchParams, 'category'),
    aspect,
    creator: readOptional(searchParams, 'creator'),
    tag: readOptional(searchParams, 'tag'),
    gameId: readOptional(searchParams, 'game'),
    originId: readOptional(searchParams, 'origin'),
    sort,
    colorGrid: normalizeColorGrid(searchParams.get('grid')),
  };
}

export function buildGalleryHref(
  scope: GalleryScope,
  itemId: string | null,
  filters?: GalleryRouteFilters,
): string {
  const params = new URLSearchParams();
  if (scope !== 'origins') {
    if (itemId) {
      params.set('item', itemId);
    }
    const query = filters?.query?.trim();
    if (query) {
      params.set('q', query);
    }
    if (filters?.category) {
      params.set('category', filters.category);
    }
    if (filters?.aspect) {
      params.set('aspect', filters.aspect);
    }
    if (filters?.creator) {
      params.set('creator', filters.creator);
    }
    if (filters?.tag) {
      params.set('tag', filters.tag);
    }
    if (filters?.gameId) {
      params.set('game', filters.gameId);
    }
    if (filters?.originId) {
      params.set('origin', filters.originId);
    }
    if (filters?.sort) {
      params.set('sort', filters.sort);
    }
    const grid = normalizeColorGrid(filters?.colorGrid);
    if (grid) {
      params.set('grid', grid);
    }
  }
  const search = params.toString();
  return search ? `${scope}?${search}` : scope;
}
