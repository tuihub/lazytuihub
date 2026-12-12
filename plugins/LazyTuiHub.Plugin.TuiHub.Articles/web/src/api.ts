import type { PluginApiClient } from '@lazytuihub/plugin-contract';
import type {
  Article,
  ArticleSourceCount,
  CheckFeedAccessResponse,
  Feed,
  ListArticlesResponse,
  ReaderScope,
  RefreshFeedResponse,
  SummarizeArticlesResponse,
} from './types';

export const RSS_PLUGIN_ID = 'lazytuihub.plugin.tuihub.rss';
const RSS_API_BASE = `/api/plugins/${RSS_PLUGIN_ID}`;
export const ARTICLES_PAGE_SIZE = 30;

function normalizeArticle(raw: Partial<Article>): Article {
  return {
    name: raw.name ?? '',
    title: raw.title ?? '',
    uri: raw.uri ?? '',
    content: raw.content ?? '',
    publishTime: raw.publishTime || undefined,
    read: Boolean(raw.read),
    source: raw.source ?? '',
    canChangeReadState: Boolean(raw.canChangeReadState),
  };
}

function normalizeFeed(raw: Partial<Feed>): Feed {
  return {
    name: raw.name ?? '',
    uri: raw.uri ?? '',
    displayName: raw.displayName ?? '',
    canManage: Boolean(raw.canManage),
  };
}

function encodeArticlePath(name: string): string {
  const id = name.startsWith('articles/') ? name.slice('articles/'.length) : name;
  return `v1/articles/${encodeURIComponent(id)}`;
}

function encodeFeedPath(name: string): string {
  const id = name.startsWith('feeds/') ? name.slice('feeds/'.length) : name;
  return `${RSS_API_BASE}/v1/feeds/${encodeURIComponent(id)}`;
}

export function createUuidV4(): string {
  if (typeof globalThis.crypto.randomUUID === 'function') {
    return globalThis.crypto.randomUUID();
  }
  const bytes = new Uint8Array(16);
  globalThis.crypto.getRandomValues(bytes);
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

export function startOfLocalTodayIso(): string {
  const now = new Date();
  const midnight = new Date(now.getFullYear(), now.getMonth(), now.getDate(), 0, 0, 0, 0);
  return midnight.toISOString();
}

/**
 * Builds an AIP-160 filter string strictly matching `ArticleFilter.cs`:
 * - `read = false`
 * - `source = "<json-escaped>"`
 * - `publish_time >= "<RFC 3339>"`
 * - `"<json-escaped search text>"`
 * Predicates are joined with ` AND ` and each kind appears at most once.
 */
export function buildArticleFilter(
  scope: ReaderScope,
  searchQuery: string,
  todaySinceIso: string,
): string {
  const predicates: string[] = [];
  switch (scope.kind) {
    case 'unread':
      predicates.push('read = false');
      break;
    case 'today':
      predicates.push(`publish_time >= ${JSON.stringify(todaySinceIso)}`);
      break;
    case 'source':
      predicates.push(`source = ${JSON.stringify(scope.source)}`);
      break;
    case 'all':
      break;
  }
  const trimmed = searchQuery.trim();
  if (trimmed.length > 0) {
    predicates.push(JSON.stringify(trimmed));
  }
  return predicates.join(' AND ');
}

export function formatApiError(error: unknown, fallback = 'Request failed.'): string {
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message.trim();
  }
  if (typeof error === 'string' && error.trim().length > 0) {
    return error.trim();
  }
  return fallback;
}

export async function summarizeArticles(api: PluginApiClient): Promise<SummarizeArticlesResponse> {
  const raw = await api.fetchJson<{ sourceCounts?: Partial<ArticleSourceCount>[] }>(
    'v1/articles:summarize',
  );
  const sourceCounts: ArticleSourceCount[] = (raw?.sourceCounts ?? []).map((entry) => ({
    source: entry.source ?? '',
    articleCount: Number(entry.articleCount ?? 0),
    unreadCount: Number(entry.unreadCount ?? 0),
  }));
  return { sourceCounts };
}

export async function listArticles(
  api: PluginApiClient,
  options: { pageSize?: number; pageToken?: string; filter?: string },
): Promise<ListArticlesResponse> {
  const params = new URLSearchParams();
  if (options.pageSize && options.pageSize > 0) {
    params.set('pageSize', String(options.pageSize));
  }
  if (options.pageToken) {
    params.set('pageToken', options.pageToken);
  }
  if (options.filter) {
    params.set('filter', options.filter);
  }
  const query = params.toString();
  const url = query.length > 0 ? `v1/articles?${query}` : 'v1/articles';
  const raw = await api.fetchJson<{
    articles?: Partial<Article>[];
    totalSize?: number;
    nextPageToken?: string;
  }>(url);
  return {
    articles: (raw?.articles ?? []).map(normalizeArticle),
    totalSize: Number(raw?.totalSize ?? 0),
    nextPageToken: raw?.nextPageToken ?? '',
  };
}

export async function getArticle(api: PluginApiClient, name: string): Promise<Article> {
  const raw = await api.fetchJson<Partial<Article>>(encodeArticlePath(name));
  return normalizeArticle(raw ?? {});
}

export async function setArticleReadState(
  api: PluginApiClient,
  name: string,
  read: boolean,
): Promise<Article> {
  const action = read ? ':markRead' : ':markUnread';
  const raw = await api.fetchJson<Partial<Article>>(`${encodeArticlePath(name)}${action}`, {
    method: 'POST',
    headers: { Accept: 'application/json' },
    body: '{}',
  });
  return normalizeArticle(raw ?? {});
}

export async function checkFeedAccess(
  api: PluginApiClient,
): Promise<CheckFeedAccessResponse & { available: boolean }> {
  try {
    const raw = await api.fetchJson<Partial<CheckFeedAccessResponse>>(
      `${RSS_API_BASE}/v1/feeds:checkFeedAccess`,
      {
        headers: { Accept: 'application/json' },
      },
    );
    return { available: true, canSubscribe: Boolean(raw?.canSubscribe) };
  } catch (error) {
    const status =
      typeof error === 'object' && error !== null && 'status' in error
        ? (error as { status?: unknown }).status
        : undefined;
    if (status === 404 || status === 501) {
      return { available: false, canSubscribe: false };
    }
    throw error;
  }
}

export async function listAllFeeds(api: PluginApiClient): Promise<Feed[]> {
  const feeds: Feed[] = [];
  let pageToken = '';
  for (let page = 0; page < 50; page += 1) {
    const params = new URLSearchParams({ pageSize: '100' });
    if (pageToken) {
      params.set('pageToken', pageToken);
    }
    const raw = await api.fetchJson<{ feeds?: Partial<Feed>[]; nextPageToken?: string }>(
      `${RSS_API_BASE}/v1/feeds?${params.toString()}`,
    );
    for (const item of raw?.feeds ?? []) {
      feeds.push(normalizeFeed(item));
    }
    pageToken = raw?.nextPageToken ?? '';
    if (!pageToken) {
      break;
    }
  }
  return feeds;
}

export async function createFeed(
  api: PluginApiClient,
  input: { uri: string; displayName?: string; requestId?: string },
): Promise<Feed> {
  const requestId = input.requestId ?? createUuidV4();
  const params = new URLSearchParams({ requestId });
  const body: { uri: string; displayName?: string } = { uri: input.uri.trim() };
  const trimmedName = input.displayName?.trim() ?? '';
  if (trimmedName.length > 0) {
    body.displayName = trimmedName;
  }
  const raw = await api.fetchJson<Partial<Feed>>(`${RSS_API_BASE}/v1/feeds?${params.toString()}`, {
    method: 'POST',
    headers: { Accept: 'application/json' },
    body: JSON.stringify(body),
  });
  return normalizeFeed(raw ?? {});
}

export async function refreshFeed(
  api: PluginApiClient,
  name: string,
): Promise<RefreshFeedResponse> {
  const raw = await api.fetchJson<Partial<RefreshFeedResponse>>(`${encodeFeedPath(name)}:refresh`, {
    method: 'POST',
    headers: { Accept: 'application/json' },
    body: '{}',
  });
  return {
    processedArticleCount: Number(raw?.processedArticleCount ?? 0),
  };
}

export async function renameFeed(
  api: PluginApiClient,
  name: string,
  displayName: string,
): Promise<Feed> {
  const raw = await api.fetchJson<Partial<Feed>>(
    `${encodeFeedPath(name)}?updateMask=display_name`,
    {
      method: 'PATCH',
      headers: { Accept: 'application/json' },
      body: JSON.stringify({ displayName: displayName.trim() }),
    },
  );
  return normalizeFeed(raw ?? {});
}

export async function deleteFeed(api: PluginApiClient, name: string): Promise<void> {
  await api.fetchJson<void>(encodeFeedPath(name), {
    method: 'DELETE',
    headers: { Accept: 'application/json' },
  });
}
