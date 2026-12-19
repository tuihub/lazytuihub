import type { QueryClient } from '@tanstack/react-query';
import type { HostTranslateFn } from '../i18n';
import { notifyHost, useShellStore } from '../state/shellStore';
import type { BootstrapResponse, WebResourceLinkSummary } from '../types/api';
import { hostMediaPlayer } from './mediaPlayer';
import { appRouter, pluginPageHref } from './router';

const URI_PREFIX = 'lazytuihub://';
const CORE_AUTHORITY = 'core';
const PLUGIN_ID_PREFIX = 'lazytuihub.plugin.';
const MAX_URI_LENGTH = 2048;

const SPACE_ID_RE = /^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/;
const PLUGIN_KEY_RE = /^[a-z0-9]+(?:-[a-z0-9]+)*(?:\.[a-z0-9]+(?:-[a-z0-9]+)*)+$/;
const CAPTURE_TOKEN_RE = /^\{([a-zA-Z0-9_]+)\}$/;
const DISALLOWED_RFC3986_CHARS = new Set(['"', '<', '>', '\\', '^', '`', '{', '|', '}']);

export interface ParsedLazyTuiHubUri {
  readonly canonicalUri: string;
  readonly authority: string;
  readonly pathSegments: readonly string[];
  readonly targetNode: string | null;
  readonly queryParams: Readonly<Record<string, string>>;
  readonly fragment: string | null;
}

export interface ResolvedResourceLink {
  readonly parsed: ParsedLazyTuiHubUri;
  readonly space: string | null;
  readonly viewHref: string;
}

function isSpaceId(value: string): boolean {
  return value !== CORE_AUTHORITY && value !== 'system' && SPACE_ID_RE.test(value);
}

function isPluginKey(value: string): boolean {
  return !value.startsWith(PLUGIN_ID_PREFIX) && PLUGIN_KEY_RE.test(value);
}

function hasControlChar(value: string): boolean {
  for (let i = 0; i < value.length; i++) {
    const code = value.charCodeAt(i);
    if (code < 0x20 || code === 0x7f) {
      return true;
    }
  }
  return false;
}

function isValidRfc3986Ascii(uri: string): boolean {
  if (!uri || uri.length > MAX_URI_LENGTH) {
    return false;
  }
  for (let i = 0; i < uri.length; i++) {
    const code = uri.charCodeAt(i);
    if (code < 0x21 || code > 0x7e) {
      return false;
    }
    if (DISALLOWED_RFC3986_CHARS.has(uri[i])) {
      return false;
    }
  }
  return true;
}

function safeDecode(raw: string): string | null {
  try {
    const decoded = decodeURIComponent(raw);
    return hasControlChar(decoded) ? null : decoded;
  } catch {
    return null;
  }
}

function encodeRfc3986Segment(value: string): string {
  return encodeURIComponent(value).replace(
    /[!'()*]/g,
    (ch) => `%${ch.charCodeAt(0).toString(16).toUpperCase()}`,
  );
}

export function parseLazyTuiHubUri(raw: string): ParsedLazyTuiHubUri | null {
  const uri = raw.trim();
  if (!isValidRfc3986Ascii(uri) || !uri.startsWith(URI_PREFIX)) {
    return null;
  }

  let fragment: string | null = null;
  let withoutFragment = uri;
  const hashIndex = uri.indexOf('#');
  if (hashIndex >= 0) {
    fragment = safeDecode(uri.slice(hashIndex + 1));
    if (fragment === null) {
      return null;
    }
    withoutFragment = uri.slice(0, hashIndex);
  }

  let rawQuery: string | null = null;
  let baseUri = withoutFragment;
  const queryIndex = withoutFragment.indexOf('?');
  if (queryIndex >= 0) {
    rawQuery = withoutFragment.slice(queryIndex + 1);
    baseUri = withoutFragment.slice(0, queryIndex);
  }

  const body = baseUri.slice(URI_PREFIX.length);
  if (body.length === 0) {
    return null;
  }
  const rawSegments = body.split('/');
  const rawAuthority = rawSegments[0] ?? '';
  if (rawAuthority.includes('@') || rawAuthority.includes(':')) {
    return null;
  }

  const decodedSegments: string[] = [];
  for (const segment of rawSegments) {
    if (segment.length === 0 || /%2f/i.test(segment)) {
      return null;
    }
    const decoded = safeDecode(segment);
    if (decoded === null || decoded === '' || decoded === '.' || decoded === '..') {
      return null;
    }
    if (encodeRfc3986Segment(decoded) !== segment) {
      return null;
    }
    decodedSegments.push(decoded);
  }

  const authority = decodedSegments[0] ?? '';
  const pathSegments = decodedSegments.slice(1);
  if (authority !== CORE_AUTHORITY) {
    if (!isSpaceId(authority)) {
      return null;
    }
    if (pathSegments.length >= 1 && !isPluginKey(pathSegments[0])) {
      return null;
    }
  }

  const queryParams: Record<string, string> = {};
  if (rawQuery) {
    for (const pair of rawQuery.split('&')) {
      if (!pair) {
        continue;
      }
      const eq = pair.indexOf('=');
      const rawKey = eq >= 0 ? pair.slice(0, eq) : pair;
      const rawValue = eq >= 0 ? pair.slice(eq + 1) : '';
      const key = safeDecode(rawKey);
      const value = safeDecode(rawValue);
      if (!key || value === null) {
        return null;
      }
      queryParams[key] = value;
    }
  }

  const targetNode = queryParams.node?.trim() || null;
  return {
    canonicalUri: baseUri,
    authority,
    pathSegments,
    targetNode,
    queryParams,
    fragment,
  };
}

function matchPattern(
  pattern: string,
  resourceSegments: readonly string[],
): { captures: Record<string, string>; literalCount: number } | null {
  const patternSegments = pattern.split('/');
  if (patternSegments.length !== resourceSegments.length) {
    return null;
  }
  const captures: Record<string, string> = {};
  let literalCount = 0;
  for (let i = 0; i < patternSegments.length; i++) {
    const token = patternSegments[i];
    const match = CAPTURE_TOKEN_RE.exec(token);
    if (match) {
      captures[match[1]] = resourceSegments[i];
      continue;
    }
    if (token !== resourceSegments[i]) {
      return null;
    }
    literalCount += 1;
  }
  return { captures, literalCount };
}

function expandSubPathTemplate(
  template: string,
  captures: Readonly<Record<string, string>>,
  queryParams: Readonly<Record<string, string>>,
): string {
  if (!template) {
    return '';
  }
  const queryIndex = template.indexOf('?');
  const pathTemplate = queryIndex >= 0 ? template.slice(0, queryIndex) : template;
  const queryTemplate = queryIndex >= 0 ? template.slice(queryIndex + 1) : '';

  let expandedPath = '';
  if (pathTemplate) {
    const normalized = pathTemplate.startsWith('/') ? pathTemplate : `/${pathTemplate}`;
    expandedPath = normalized.replace(/\{([a-zA-Z0-9_]+)\}/g, (_, key: string) =>
      encodeRfc3986Segment(captures[key] ?? ''),
    );
  }

  if (!queryTemplate) {
    return expandedPath;
  }

  const pairs: string[] = [];
  for (const entry of queryTemplate.split('&')) {
    if (!entry) {
      continue;
    }
    const eq = entry.indexOf('=');
    const key = eq >= 0 ? entry.slice(0, eq) : entry;
    const valueTemplate = eq >= 0 ? entry.slice(eq + 1) : '';
    let omitted = false;
    const expandedValue = valueTemplate.replace(/\{(\??)([a-zA-Z0-9_]+)\}/g, (_, opt, name) => {
      if (opt === '?') {
        const value = queryParams[name];
        if (!value) {
          omitted = true;
          return '';
        }
        return value;
      }
      return captures[name] ?? '';
    });
    if (omitted) {
      continue;
    }
    pairs.push(`${encodeURIComponent(key)}=${encodeURIComponent(expandedValue)}`);
  }

  return pairs.length > 0 ? `${expandedPath}?${pairs.join('&')}` : expandedPath;
}

export function resolveResourceLink(
  uri: string,
  bootstrap: BootstrapResponse,
): ResolvedResourceLink | null {
  const parsed = parseLazyTuiHubUri(uri);
  if (!parsed) {
    return null;
  }

  if (parsed.authority === CORE_AUTHORITY) {
    const [first, second] = parsed.pathSegments;
    if (
      parsed.pathSegments.length === 0 ||
      (first === 'system' && (second === 'users' || second === 'spaces' || second === 'devices'))
    ) {
      return { parsed, space: null, viewHref: '/settings/account' };
    }
    if ((first === 'system' && second === 'operations') || first === 'devices') {
      return { parsed, space: null, viewHref: '/nodes' };
    }
    return null;
  }

  const space = parsed.authority;
  if (parsed.pathSegments.length === 0) {
    return { parsed, space, viewHref: '/' };
  }

  const pluginKey = parsed.pathSegments[0];
  if (parsed.pathSegments.length === 1) {
    const pluginId = `${PLUGIN_ID_PREFIX}${pluginKey}`;
    const ownedPages = bootstrap.pages
      .filter((page) => page.pluginId === pluginId)
      .sort((a, b) => (a.order !== b.order ? a.order - b.order : a.id.localeCompare(b.id)));
    if (ownedPages.length > 0) {
      return {
        parsed,
        space,
        viewHref: pluginPageHref(ownedPages[0].pluginId, ownedPages[0].id),
      };
    }
    const fallback = bootstrap.resourceLinks.find((link) => link.pluginKey === pluginKey);
    if (fallback) {
      return {
        parsed,
        space,
        viewHref: pluginPageHref(fallback.viewerPluginId, fallback.pageId),
      };
    }
    return null;
  }

  const resourceSegments = parsed.pathSegments.slice(1);
  let bestLink: WebResourceLinkSummary | null = null;
  let bestCaptures: Record<string, string> | null = null;
  let bestLiterals = -1;

  for (const link of bootstrap.resourceLinks) {
    if (link.pluginKey !== pluginKey) {
      continue;
    }
    const matched = matchPattern(link.resourcePattern, resourceSegments);
    if (!matched || matched.literalCount <= bestLiterals) {
      continue;
    }
    bestLiterals = matched.literalCount;
    bestLink = link;
    bestCaptures = matched.captures;
  }

  if (!bestLink || !bestCaptures) {
    return null;
  }

  const suffix = expandSubPathTemplate(bestLink.subPathTemplate, bestCaptures, parsed.queryParams);
  const baseHref = pluginPageHref(bestLink.viewerPluginId, bestLink.pageId);
  return {
    parsed,
    space,
    viewHref: `${baseHref}${suffix}`,
  };
}

export function openResourceUri(
  uri: string,
  bootstrap: BootstrapResponse,
  options: {
    t: HostTranslateFn;
    queryClient: QueryClient;
    replace?: boolean;
  },
): boolean {
  const { t, queryClient, replace } = options;
  const parsed = parseLazyTuiHubUri(uri);
  if (!parsed) {
    notifyHost({
      tone: 'notice',
      title: t('deepLink.invalidTitle'),
      description: t('deepLink.invalidDesc', { uri }),
    });
    return false;
  }

  if (parsed.targetNode && bootstrap.cluster.id && parsed.targetNode !== bootstrap.cluster.id) {
    notifyHost({
      tone: 'notice',
      title: t('deepLink.wrongNodeTitle'),
      description: t('deepLink.wrongNodeDesc', {
        target: parsed.targetNode,
        current: bootstrap.cluster.id,
      }),
    });
    return false;
  }

  const resolved = resolveResourceLink(uri, bootstrap);
  if (!resolved) {
    notifyHost({
      tone: 'notice',
      title: t('deepLink.unresolvableTitle'),
      description: t('deepLink.unresolvableDesc', { uri: parsed.canonicalUri }),
    });
    return false;
  }

  if (resolved.space && resolved.space !== bootstrap.session.space) {
    const targetSpace = bootstrap.accessibleSpaces.find((item) => item.spaceId === resolved.space);
    if (bootstrap.accessibleSpaces.length > 0 && !targetSpace) {
      notifyHost({
        tone: 'notice',
        title: t('deepLink.spaceUnavailableTitle'),
        description: t('deepLink.spaceUnavailableDesc', { space: resolved.space }),
      });
      return false;
    }
    useShellStore.getState().setSelectedSpace(targetSpace?.defaultSpace ? null : resolved.space);
    hostMediaPlayer.clear();
    void queryClient.invalidateQueries();
  }

  appRouter.navigate(resolved.viewHref, { replace });
  return true;
}
