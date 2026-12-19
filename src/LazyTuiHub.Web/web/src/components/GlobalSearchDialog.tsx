import {
  Badge,
  Content,
  Dialog,
  DialogContainer,
  Heading,
  InlineAlert,
  ProgressCircle,
  SearchField,
  Text,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { type HostTranslateFn, useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import {
  inspectCapabilities,
  inspectWorkflowCatalog,
  queryWorkspace,
  resolvePageTitle,
} from '../services/controlApi';
import { openResourceUri, parseLazyTuiHubUri, resolveResourceLink } from '../services/deepLinks';
import { appRouter, pluginPageHref } from '../services/router';
import { useShellStore } from '../state/shellStore';
import type { BootstrapResponse } from '../types/api';

interface GlobalSearchDialogProps {
  bootstrap: BootstrapResponse;
}

interface SearchEntry {
  id: string;
  section: 'navigation' | 'results' | 'capabilities' | 'workflows';
  categoryLabel: string;
  title: string;
  subtitle: string;
  targetPath: string;
  resourceUri?: string;
}

const dialogBody = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  minHeight: '[420px]',
});

const listScroll = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  overflowY: 'auto',
  maxHeight: '[360px]',
  paddingEnd: 4,
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 24,
});

const hintBar = style({
  font: 'body-xs',
  color: 'neutral-subdued',
  paddingTop: 4,
});

const loadingRow = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  paddingY: 4,
});

function useDebouncedValue<T>(value: T, delayMs: number): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(value), delayMs);
    return () => window.clearTimeout(timer);
  }, [value, delayMs]);
  return debounced;
}

function categoryBadgeLabel(category: string, t: HostTranslateFn): string {
  switch (category.toLowerCase()) {
    case 'article':
      return t('globalSearch.category.article');
    case 'feed':
      return t('globalSearch.category.feed');
    case 'game':
      return t('globalSearch.category.game');
    case 'calendar':
      return t('globalSearch.category.calendar');
    case 'event':
      return t('globalSearch.category.event');
    default:
      return category || t('globalSearch.category.navigation');
  }
}

function GlobalSearchContent({
  bootstrap,
  onClose,
}: {
  bootstrap: BootstrapResponse;
  onClose: () => void;
}) {
  const { locale, t } = useHostI18n();
  const queryClient = useQueryClient();
  const developerMode = useShellStore((state) => state.developerMode);
  const selectedSpace = useShellStore((state) => state.selectedSpace);

  const [queryText, setQueryText] = useState('');
  const [highlightedIndex, setHighlightedIndex] = useState(0);

  const trimmed = queryText.trim();
  const isCommandMode = developerMode && trimmed.startsWith('>');
  const isResourceUriMode = !isCommandMode && trimmed.startsWith('lazytuihub://');
  const commandFilter = isCommandMode ? trimmed.slice(1).trim().toLowerCase() : '';
  const debouncedQuery = useDebouncedValue(isCommandMode || isResourceUriMode ? '' : trimmed, 150);

  const workspaceSearchQuery = useQuery({
    queryKey: ['host-workspace-search', debouncedQuery, selectedSpace ?? 'default'],
    queryFn: ({ signal }) => queryWorkspace(debouncedQuery, 8, signal),
    enabled: !isCommandMode && !isResourceUriMode && debouncedQuery.length > 0,
    staleTime: 10_000,
    retry: false,
  });

  const capabilitiesQuery = useQuery({
    queryKey: ['host-capabilities'],
    queryFn: inspectCapabilities,
    enabled: isCommandMode,
    retry: false,
  });

  const canManageOperations = bootstrap.session.canManageOperations;

  const workflowsQuery = useQuery({
    queryKey: ['host-workflows'],
    queryFn: inspectWorkflowCatalog,
    enabled: isCommandMode && canManageOperations,
    retry: false,
  });

  const navigationItems = useMemo<SearchEntry[]>(() => {
    const base: SearchEntry[] = [
      ...bootstrap.pages.map((page) => ({
        id: `nav:plugin:${page.pluginId}:${page.id}`,
        section: 'navigation' as const,
        categoryLabel: t('globalSearch.category.navigation'),
        title: resolvePageTitle(page, locale),
        subtitle: page.pluginId,
        targetPath: pluginPageHref(page.pluginId, page.id),
      })),
      ...(canManageOperations
        ? [
            {
              id: 'nav:nodes',
              section: 'navigation' as const,
              categoryLabel: t('globalSearch.category.navigation'),
              title: t('shell.nav.nodes'),
              subtitle: '/nodes',
              targetPath: '/nodes',
            },
          ]
        : []),
      {
        id: 'nav:settings:appearance',
        section: 'navigation',
        categoryLabel: t('globalSearch.category.navigation'),
        title: t('globalSearch.settingsAppearance'),
        subtitle: '/settings/appearance',
        targetPath: '/settings/appearance',
      },
      {
        id: 'nav:settings:account',
        section: 'navigation',
        categoryLabel: t('globalSearch.category.navigation'),
        title: t('globalSearch.settingsAccount'),
        subtitle: '/settings/account',
        targetPath: '/settings/account',
      },
      ...(canManageOperations
        ? [
            {
              id: 'nav:settings:plugins',
              section: 'navigation' as const,
              categoryLabel: t('globalSearch.category.navigation'),
              title: t('globalSearch.settingsPlugins'),
              subtitle: '/settings/plugins',
              targetPath: '/settings/plugins',
            },
            {
              id: 'nav:settings:storage',
              section: 'navigation' as const,
              categoryLabel: t('globalSearch.category.navigation'),
              title: t('globalSearch.settingsStorage'),
              subtitle: '/settings/storage',
              targetPath: '/settings/storage',
            },
          ]
        : []),
    ];
    if (developerMode) {
      const devRoot = canManageOperations ? '/workflows' : '/operations';
      base.push({
        id: 'nav:developer',
        section: 'navigation',
        categoryLabel: t('globalSearch.category.navigation'),
        title: t('developer.title'),
        subtitle: devRoot,
        targetPath: devRoot,
      });
    }
    return base;
  }, [bootstrap.pages, canManageOperations, developerMode, locale, t]);

  const entries = useMemo<SearchEntry[]>(() => {
    if (isCommandMode) {
      const capItems: SearchEntry[] = [];
      for (const group of capabilitiesQuery.data?.groups ?? []) {
        for (const action of group.actions) {
          const full = `${group.group}.${action.action}`;
          if (
            !commandFilter ||
            full.toLowerCase().includes(commandFilter) ||
            action.description.toLowerCase().includes(commandFilter)
          ) {
            capItems.push({
              id: `cap:${group.group}:${action.action}`,
              section: 'capabilities',
              categoryLabel: t('globalSearch.category.capability'),
              title: full,
              subtitle: action.description,
              targetPath: `/operations/${encodeURIComponent(group.group)}/${encodeURIComponent(action.action)}`,
            });
          }
        }
      }
      const wfItems: SearchEntry[] = [];
      if (canManageOperations) {
        for (const wf of workflowsQuery.data?.workflows ?? []) {
          if (!commandFilter || wf.workflow.toLowerCase().includes(commandFilter)) {
            wfItems.push({
              id: `wf:${wf.workflow}`,
              section: 'workflows',
              categoryLabel: t('globalSearch.category.workflow'),
              title: wf.workflow,
              subtitle: t('developer.catalog.workflowMeta', {
                nodes: wf.definition.nodes.length,
                inputs: wf.definition.inputs.length,
              }),
              targetPath: `/workflows/${encodeURIComponent(wf.workflow)}`,
            });
          }
        }
      }
      return [...capItems, ...wfItems];
    }

    if (isResourceUriMode) {
      const parsed = parseLazyTuiHubUri(trimmed);
      const resolved = parsed ? resolveResourceLink(trimmed, bootstrap) : null;
      let subtitle: string;
      if (!parsed) {
        subtitle = t('deepLink.invalidDesc', { uri: trimmed });
      } else if (
        parsed.targetNode &&
        bootstrap.cluster.id &&
        parsed.targetNode !== bootstrap.cluster.id
      ) {
        subtitle = t('deepLink.wrongNodeDesc', {
          target: parsed.targetNode,
          current: bootstrap.cluster.id,
        });
      } else if (resolved) {
        subtitle = resolved.space ? `${resolved.space} → ${resolved.viewHref}` : resolved.viewHref;
      } else {
        subtitle = t('deepLink.unresolvableDesc', { uri: parsed.canonicalUri });
      }
      return [
        {
          id: `uri:${trimmed}`,
          section: 'results',
          categoryLabel: t('globalSearch.category.resourceLink'),
          title: trimmed,
          subtitle,
          targetPath: resolved?.viewHref ?? '/',
          resourceUri: trimmed,
        },
      ];
    }

    const lower = trimmed.toLowerCase();
    const matchedNav = lower
      ? navigationItems.filter(
          (item) =>
            item.title.toLowerCase().includes(lower) || item.subtitle.toLowerCase().includes(lower),
        )
      : navigationItems;

    const hitItems: SearchEntry[] =
      debouncedQuery.length > 0
        ? (workspaceSearchQuery.data?.hits ?? []).map((hit, index) => ({
            id: `hit:${hit.pluginId}:${hit.targetPath}:${index}`,
            section: 'results',
            categoryLabel: categoryBadgeLabel(hit.category, t),
            title: hit.title,
            subtitle: hit.subtitle,
            targetPath: hit.targetPath,
            resourceUri: hit.resourceUri || undefined,
          }))
        : [];

    return [...hitItems, ...matchedNav];
  }, [
    bootstrap,
    canManageOperations,
    capabilitiesQuery.data,
    commandFilter,
    debouncedQuery,
    isCommandMode,
    isResourceUriMode,
    navigationItems,
    t,
    trimmed,
    workflowsQuery.data,
    workspaceSearchQuery.data,
  ]);

  const safeIndex = entries.length > 0 ? Math.min(highlightedIndex, entries.length - 1) : 0;

  const activateEntry = useCallback(
    (entry: SearchEntry) => {
      onClose();
      if (entry.resourceUri) {
        openResourceUri(entry.resourceUri, bootstrap, { t, queryClient });
        return;
      }
      appRouter.navigate(entry.targetPath);
    },
    [bootstrap, onClose, queryClient, t],
  );

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.isComposing || event.keyCode === 229) {
        return;
      }
      if (entries.length === 0) {
        return;
      }
      if (event.key === 'ArrowDown') {
        event.preventDefault();
        setHighlightedIndex((prev) => (prev + 1) % entries.length);
      } else if (event.key === 'ArrowUp') {
        event.preventDefault();
        setHighlightedIndex((prev) => (prev - 1 + entries.length) % entries.length);
      } else if (event.key === 'Enter') {
        event.preventDefault();
        const target = entries[safeIndex];
        if (target) {
          activateEntry(target);
        }
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [activateEntry, entries, safeIndex]);

  const groupedSections = useMemo(() => {
    const order: SearchEntry['section'][] = isCommandMode
      ? ['capabilities', 'workflows']
      : ['results', 'navigation'];
    const sectionTitles: Record<SearchEntry['section'], string> = {
      navigation: t('globalSearch.section.navigation'),
      results: t('globalSearch.section.results'),
      capabilities: t('globalSearch.section.capabilities'),
      workflows: t('globalSearch.section.workflows'),
    };
    const result: Array<{
      key: SearchEntry['section'];
      title: string;
      items: Array<{ entry: SearchEntry; index: number }>;
    }> = [];
    for (const key of order) {
      const items: Array<{ entry: SearchEntry; index: number }> = [];
      entries.forEach((entry, index) => {
        if (entry.section === key) {
          items.push({ entry, index });
        }
      });
      if (items.length > 0) {
        result.push({ key, title: sectionTitles[key], items });
      }
    }
    return result;
  }, [entries, isCommandMode, t]);

  const isSearchingRemote =
    (!isCommandMode && debouncedQuery.length > 0 && workspaceSearchQuery.isFetching) ||
    (isCommandMode && (capabilitiesQuery.isLoading || workflowsQuery.isLoading));

  return (
    <Dialog size="L" isDismissible data-react-aria-top-layer="true">
      <Heading slot="title">{t('globalSearch.title')}</Heading>
      <Content>
        <search className={dialogBody}>
          <SearchField
            aria-label={t('globalSearch.searchAria')}
            placeholder={
              developerMode ? t('globalSearch.placeholderDeveloper') : t('globalSearch.placeholder')
            }
            value={queryText}
            onChange={(value) => {
              setQueryText(value);
              setHighlightedIndex(0);
            }}
            autoFocus
            styles={style({ width: 'full' })}
          />

          {isSearchingRemote ? (
            <div className={loadingRow}>
              <ProgressCircle size="S" aria-label={t('globalSearch.searching')} isIndeterminate />
              <Text>{t('globalSearch.searching')}</Text>
            </div>
          ) : null}

          {!isCommandMode && workspaceSearchQuery.isError ? (
            <InlineAlert variant="negative">
              <Heading>{t('globalSearch.errorFallback')}</Heading>
              <Content>
                {formatHostError(
                  workspaceSearchQuery.error,
                  t,
                  t('globalSearch.errorFallback'),
                  locale,
                )}
              </Content>
            </InlineAlert>
          ) : null}

          {entries.length === 0 && !isSearchingRemote ? (
            <div className={centerState}>
              <Text>{t('globalSearch.empty')}</Text>
            </div>
          ) : (
            <div className={listScroll}>
              {groupedSections.map((group) => (
                <div key={group.key} className="lth-cap-group">
                  <div className="lth-cap-group-title">{group.title}</div>
                  {group.items.map(({ entry, index }) => (
                    <button
                      key={entry.id}
                      type="button"
                      className={`lth-cap-item${index === safeIndex ? ' is-active' : ''}`}
                      onMouseEnter={() => setHighlightedIndex(index)}
                      onClick={() => activateEntry(entry)}
                    >
                      <div className="lth-cap-item-main">
                        <span className="lth-cap-item-name">{entry.title}</span>
                        {entry.subtitle ? (
                          <span className="lth-cap-item-desc">{entry.subtitle}</span>
                        ) : null}
                      </div>
                      <div className="lth-cap-item-badges">
                        <Badge variant="neutral" fillStyle="subtle" size="S">
                          {entry.categoryLabel}
                        </Badge>
                      </div>
                    </button>
                  ))}
                </div>
              ))}
            </div>
          )}

          {developerMode ? <div className={hintBar}>{t('globalSearch.developerHint')}</div> : null}
        </search>
      </Content>
    </Dialog>
  );
}

export function GlobalSearchDialog({ bootstrap }: GlobalSearchDialogProps) {
  const paletteOpen = useShellStore((state) => state.paletteOpen);
  const setPaletteOpen = useShellStore((state) => state.setPaletteOpen);

  return (
    <DialogContainer onDismiss={() => setPaletteOpen(false)}>
      {paletteOpen ? (
        <GlobalSearchContent bootstrap={bootstrap} onClose={() => setPaletteOpen(false)} />
      ) : null}
    </DialogContainer>
  );
}
