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
const WILDCARD_TOKEN_RE = /^\{\*([a-zA-Z0-9_]+)\}$/;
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

interface TrieNode {
  staticChildren: Map<string, TrieNode> | null;
  paramChildren: Array<{ paramName: string; child: TrieNode }> | null;
  wildcardTarget: { paramName: string; link: WebResourceLinkSummary } | null;
  target: WebResourceLinkSummary | null;
}

interface CompiledLinkTrie {
  spaceRoot: TrieNode;
  globalRoot: TrieNode;
}

const compiledTrieCache = new WeakMap<readonly WebResourceLinkSummary[], CompiledLinkTrie>();

function createTrieNode(): TrieNode {
  return {
    staticChildren: null,
    paramChildren: null,
    wildcardTarget: null,
    target: null,
  };
}

function insertLink(root: TrieNode, link: WebResourceLinkSummary): void {
  const segments = link.pathPattern ? link.pathPattern.split('/') : [];
  let current = root;
  for (const token of segments) {
    const wildcard = WILDCARD_TOKEN_RE.exec(token);
    if (wildcard) {
      if (!current.wildcardTarget) {
        current.wildcardTarget = { paramName: wildcard[1], link };
      }
      return;
    }
    const capture = CAPTURE_TOKEN_RE.exec(token);
    if (capture) {
      const paramName = capture[1];
      if (!current.paramChildren) {
        current.paramChildren = [];
      }
      const existing = current.paramChildren.find((item) => item.paramName === paramName);
      if (existing) {
        current = existing.child;
      } else {
        const next = createTrieNode();
        current.paramChildren.push({ paramName, child: next });
        current = next;
      }
      continue;
    }
    if (!current.staticChildren) {
      current.staticChildren = new Map();
    }
    let next = current.staticChildren.get(token);
    if (!next) {
      next = createTrieNode();
      current.staticChildren.set(token, next);
    }
    current = next;
  }
  if (!current.target) {
    current.target = link;
  }
}

function getCompiledTrie(links: readonly WebResourceLinkSummary[]): CompiledLinkTrie {
  const cached = compiledTrieCache.get(links);
  if (cached) {
    return cached;
  }
  const compiled: CompiledLinkTrie = {
    spaceRoot: createTrieNode(),
    globalRoot: createTrieNode(),
  };
  for (const link of links) {
    insertLink(link.scope === 'global' ? compiled.globalRoot : compiled.spaceRoot, link);
  }
  compiledTrieCache.set(links, compiled);
  return compiled;
}

function matchTrieNode(
  node: TrieNode,
  segments: readonly string[],
  index: number,
  captures: Record<string, string>,
): WebResourceLinkSummary | null {
  if (index === segments.length) {
    if (node.target) {
      return node.target;
    }
    if (node.wildcardTarget) {
      captures[node.wildcardTarget.paramName] = '';
      return node.wildcardTarget.link;
    }
    return null;
  }

  const segment = segments[index];
  const staticChild = node.staticChildren?.get(segment);
  if (staticChild) {
    const hit = matchTrieNode(staticChild, segments, index + 1, captures);
    if (hit) {
      return hit;
    }
  }

  if (node.paramChildren) {
    for (const { paramName, child } of node.paramChildren) {
      const hadPrev = Object.hasOwn(captures, paramName);
      const prev = captures[paramName];
      captures[paramName] = segment;
      const hit = matchTrieNode(child, segments, index + 1, captures);
      if (hit) {
        return hit;
      }
      if (hadPrev) {
        captures[paramName] = prev;
      } else {
        delete captures[paramName];
      }
    }
  }

  if (node.wildcardTarget) {
    captures[node.wildcardTarget.paramName] = segments.slice(index).join('/');
    return node.wildcardTarget.link;
  }

  return null;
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

export function buildSpacePageUri(space: string, pluginId: string, pageId: string): string {
  const pluginKey = pluginId.startsWith(PLUGIN_ID_PREFIX)
    ? pluginId.slice(PLUGIN_ID_PREFIX.length)
    : pluginId;
  return `${URI_PREFIX}${encodeRfc3986Segment(space)}/${CORE_AUTHORITY}/pages/${encodeRfc3986Segment(pluginKey)}/${encodeRfc3986Segment(pageId)}`;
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
    if (
      pathSegments.length >= 1 &&
      pathSegments[0] !== CORE_AUTHORITY &&
      !isPluginKey(pathSegments[0])
    ) {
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
    expandedPath = normalized.replace(
      /\{(\*?)([a-zA-Z0-9_]+)\}/g,
      (_, star: string, key: string) => {
        const value = captures[key] ?? '';
        if (star === '*') {
          return value ? value.split('/').map(encodeRfc3986Segment).join('/') : '';
        }
        return encodeRfc3986Segment(value);
      },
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

  const trie = getCompiledTrie(bootstrap.resourceLinks);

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
    const globalCaptures: Record<string, string> = {};
    const globalHit = matchTrieNode(trie.globalRoot, parsed.pathSegments, 0, globalCaptures);
    if (!globalHit) {
      return null;
    }
    const suffix = expandSubPathTemplate(
      globalHit.subPathTemplate,
      globalCaptures,
      parsed.queryParams,
    );
    return {
      parsed,
      space: null,
      viewHref: `${pluginPageHref(globalHit.viewerPluginId, globalHit.pageId)}${suffix}`,
    };
  }

  const space = parsed.authority;
  if (parsed.pathSegments.length === 0) {
    return { parsed, space, viewHref: '/' };
  }

  // O(1) bijection for framework-managed space page nodes:
  // lazytuihub://<space>/core/pages/<pluginKey>/<pageId> -> /plugins/<pluginId>/<pageId>
  if (
    parsed.pathSegments.length === 4 &&
    parsed.pathSegments[0] === CORE_AUTHORITY &&
    parsed.pathSegments[1] === 'pages' &&
    isPluginKey(parsed.pathSegments[2])
  ) {
    const pluginId = `${PLUGIN_ID_PREFIX}${parsed.pathSegments[2]}`;
    const pageId = parsed.pathSegments[3];
    const hasPage = bootstrap.pages.some(
      (page) => page.pluginId === pluginId && page.id === pageId,
    );
    if (hasPage) {
      return { parsed, space, viewHref: pluginPageHref(pluginId, pageId) };
    }
    return null;
  }

  const spaceCaptures: Record<string, string> = {};
  const spaceHit = matchTrieNode(trie.spaceRoot, parsed.pathSegments, 0, spaceCaptures);
  if (spaceHit) {
    const suffix = expandSubPathTemplate(
      spaceHit.subPathTemplate,
      spaceCaptures,
      parsed.queryParams,
    );
    return {
      parsed,
      space,
      viewHref: `${pluginPageHref(spaceHit.viewerPluginId, spaceHit.pageId)}${suffix}`,
    };
  }

  if (parsed.pathSegments.length === 1 && isPluginKey(parsed.pathSegments[0])) {
    const pluginKey = parsed.pathSegments[0];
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
    const prefix = `${pluginKey}/`;
    const fallback = bootstrap.resourceLinks.find(
      (link) =>
        link.scope === 'space' &&
        (link.pathPattern === pluginKey || link.pathPattern.startsWith(prefix)),
    );
    if (fallback) {
      return {
        parsed,
        space,
        viewHref: pluginPageHref(fallback.viewerPluginId, fallback.pageId),
      };
    }
  }

  return null;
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
