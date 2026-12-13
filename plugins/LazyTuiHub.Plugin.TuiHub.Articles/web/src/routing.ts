import type { ReaderScope } from './types';

export type ParsedReaderRoute =
  | { readonly bareRoot: true }
  | {
      readonly bareRoot: false;
      readonly scope: ReaderScope;
      readonly selectedArticleName: string | null;
      readonly query: string;
      readonly needsReplace: boolean;
    };

function decodeSegment(segment: string): string | null {
  try {
    return decodeURIComponent(segment);
  } catch {
    return null;
  }
}

function normalizeArticleName(raw: string): string {
  const trimmed = raw.trim();
  if (!trimmed) {
    return '';
  }
  return trimmed.startsWith('articles/') ? trimmed : `articles/${trimmed}`;
}

function stripArticlePrefix(articleName: string): string {
  return articleName.startsWith('articles/') ? articleName.slice('articles/'.length) : articleName;
}

export function normalizeSubHref(path: string, searchParams: URLSearchParams): string {
  const cleanPath = path.length > 1 && path.endsWith('/') ? path.slice(0, -1) : path;
  const search = searchParams.toString();
  return search ? `${cleanPath}?${search}` : cleanPath;
}

export function buildReaderHref(
  scope: ReaderScope,
  selectedArticleName: string | null,
  appliedSearch: string,
): string {
  let base: string;
  switch (scope.kind) {
    case 'unread':
      base = '/unread';
      break;
    case 'today':
      base = '/today';
      break;
    case 'all':
      base = '/all';
      break;
    case 'source':
      if (scope.source.startsWith('feeds/') && !scope.source.slice('feeds/'.length).includes('/')) {
        base = `/feeds/${encodeURIComponent(scope.source.slice('feeds/'.length))}`;
      } else {
        base = `/sources/${encodeURIComponent(scope.source)}`;
      }
      break;
  }

  const path = selectedArticleName
    ? `${base}/articles/${encodeURIComponent(stripArticlePrefix(selectedArticleName))}`
    : base;
  const trimmedSearch = appliedSearch.trim();
  return trimmedSearch ? `${path}?q=${encodeURIComponent(trimmedSearch)}` : path;
}

export function parseReaderLocation(
  path: string,
  searchParams: URLSearchParams,
): ParsedReaderRoute {
  const query = searchParams.get('q')?.trim() ?? '';
  const legacyArticle = searchParams.get('article')?.trim() ?? '';
  const legacySource = searchParams.get('source')?.trim() ?? '';

  if (legacyArticle) {
    return {
      bareRoot: false,
      scope: { kind: 'all' },
      selectedArticleName: normalizeArticleName(legacyArticle),
      query: '',
      needsReplace: true,
    };
  }
  if (legacySource) {
    return {
      bareRoot: false,
      scope: { kind: 'source', source: legacySource },
      selectedArticleName: null,
      query: '',
      needsReplace: true,
    };
  }

  const segments = path
    .split('/')
    .map((part) => part.trim())
    .filter((part) => part.length > 0);

  if (segments.length === 0) {
    if (query) {
      return {
        bareRoot: false,
        scope: { kind: 'unread' },
        selectedArticleName: null,
        query,
        needsReplace: true,
      };
    }
    return { bareRoot: true };
  }

  const first = segments[0];
  if (first === 'articles' && segments.length >= 2) {
    const decoded = decodeSegment(segments[1]);
    if (decoded) {
      return {
        bareRoot: false,
        scope: { kind: 'all' },
        selectedArticleName: normalizeArticleName(decoded),
        query,
        needsReplace: true,
      };
    }
  }

  let scope: ReaderScope | null = null;
  let articleOffset = 1;

  if (first === 'unread' || first === 'today' || first === 'all') {
    scope = { kind: first };
    articleOffset = 1;
  } else if (first === 'feeds' && segments.length >= 2) {
    const feedId = decodeSegment(segments[1]);
    if (feedId) {
      scope = { kind: 'source', source: `feeds/${feedId}` };
      articleOffset = 2;
    }
  } else if (first === 'sources' && segments.length >= 2) {
    const source = decodeSegment(segments[1]);
    if (source) {
      scope = { kind: 'source', source };
      articleOffset = 2;
    }
  }

  if (!scope) {
    return {
      bareRoot: false,
      scope: { kind: 'unread' },
      selectedArticleName: null,
      query,
      needsReplace: true,
    };
  }

  let selectedArticleName: string | null = null;
  let needsReplace = false;
  if (segments.length > articleOffset) {
    if (segments[articleOffset] === 'articles' && segments.length >= articleOffset + 2) {
      const articleId = decodeSegment(segments[articleOffset + 1]);
      if (articleId) {
        selectedArticleName = normalizeArticleName(articleId);
        if (segments.length > articleOffset + 2) {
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
    scope,
    selectedArticleName,
    query,
    needsReplace,
  };
}
