import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Button,
  Cell,
  Column,
  DialogContainer,
  Picker,
  PickerItem,
  Row,
  SearchField,
  SegmentedControl,
  SegmentedControlItem,
  TableBody,
  TableHeader,
  TableView,
  Text,
  ToggleButton,
} from '@react-spectrum/s2';
import Cloud from '@react-spectrum/s2/icons/Cloud';
import Delete from '@react-spectrum/s2/icons/Delete';
import FolderAdd from '@react-spectrum/s2/icons/FolderAdd';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import ViewGrid from '@react-spectrum/s2/icons/ViewGrid';
import ViewGridFluid from '@react-spectrum/s2/icons/ViewGridFluid';
import ViewList from '@react-spectrum/s2/icons/ViewList';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useRef, useState, useSyncExternalStore } from 'react';
import { createGalleryApi, type EditGalleryItemInput } from './api';
import { ColorSketchPopover } from './components/ColorSketchPopover';
import {
  ConnectAccountDialog,
  EditGalleryItemDialog,
  GroupItemsDialog,
  MatchCatalogDialog,
  ScanFolderDialog,
} from './components/GalleryDialogs';
import { GalleryInspector } from './components/GalleryInspector';
import { GalleryLightbox } from './components/GalleryLightbox';
import { formatGalleryError, useGalleryI18n } from './i18n';
import { normalizeColorGrid } from './palette';
import { buildGalleryHref, type GalleryRouteFilters, parseGalleryRoute } from './routing';
import { useGalleryStore } from './store';
import type { GalleryAspectBucket, GalleryScope, GallerySortKey, GalleryViewMode } from './types';

const GAMES_PLUGIN_ID = 'lazytuihub.plugin.tuihub.games';
const SEARCH_DEBOUNCE_MS = 150;
const COLOR_GRID_DEBOUNCE_MS = 120;

function useDebouncedValue(value: string, delayMs: number, immediateWhenEmpty = false): string {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    if (immediateWhenEmpty && value === '') {
      setDebounced('');
      return;
    }
    const handle = window.setTimeout(() => setDebounced(value), delayMs);
    return () => window.clearTimeout(handle);
  }, [value, delayMs, immediateWhenEmpty]);
  return immediateWhenEmpty && value === '' ? '' : debounced;
}

interface GalleryWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

export function GalleryWorkspace({ context, colorScheme }: GalleryWorkspaceProps) {
  const { t } = useGalleryI18n();
  const queryClient = useQueryClient();
  const api = useMemo(() => createGalleryApi(context.api), [context.api]);

  const navSnapshot = useSyncExternalStore(
    (listener) => context.navigation.subscribe(listener),
    () => `${context.navigation.path}?${context.navigation.searchParams.toString()}`,
  );
  const route = useMemo(() => {
    const queryIdx = navSnapshot.indexOf('?');
    const pathPart = queryIdx >= 0 ? navSnapshot.slice(0, queryIdx) : navSnapshot;
    const queryPart = queryIdx >= 0 ? navSnapshot.slice(queryIdx + 1) : '';
    return parseGalleryRoute(pathPart, new URLSearchParams(queryPart));
  }, [navSnapshot]);

  const viewMode = useGalleryStore((s) => s.viewMode);
  const setViewMode = useGalleryStore((s) => s.setViewMode);
  const storeSort = useGalleryStore((s) => s.sort);
  const setStoreSort = useGalleryStore((s) => s.setSort);

  const [searchText, setSearchText] = useState(route.query);
  const [colorGrid, setColorGrid] = useState(route.colorGrid);
  const debouncedSearch = useDebouncedValue(searchText, SEARCH_DEBOUNCE_MS, true);
  const debouncedColorGrid = useDebouncedValue(colorGrid, COLOR_GRID_DEBOUNCE_MS, true);

  const lastUrlQueryRef = useRef(route.query);
  const lastUrlGridRef = useRef(route.colorGrid);

  useEffect(() => {
    if (route.query !== lastUrlQueryRef.current) {
      lastUrlQueryRef.current = route.query;
      setSearchText(route.query);
    }
  }, [route.query]);

  useEffect(() => {
    if (route.colorGrid !== lastUrlGridRef.current) {
      lastUrlGridRef.current = route.colorGrid;
      setColorGrid(route.colorGrid);
    }
  }, [route.colorGrid]);

  useEffect(() => {
    if (route.scope === 'origins') {
      return;
    }
    const normalizedQuery = debouncedSearch.trim();
    const currentUrlQuery = route.query.trim();
    if (normalizedQuery === currentUrlQuery && debouncedColorGrid === route.colorGrid) {
      return;
    }
    lastUrlQueryRef.current = normalizedQuery;
    lastUrlGridRef.current = debouncedColorGrid;
    const nextHref = buildGalleryHref(route.scope, route.itemId, {
      query: normalizedQuery,
      category: route.category,
      aspect: route.aspect,
      creator: route.creator,
      tag: route.tag,
      gameId: route.gameId,
      originId: route.originId,
      sort: route.sort,
      colorGrid: debouncedColorGrid,
    });
    context.navigation.navigate(nextHref, { replace: true });
  }, [
    context.navigation,
    debouncedSearch,
    debouncedColorGrid,
    route.scope,
    route.itemId,
    route.query,
    route.category,
    route.aspect,
    route.creator,
    route.tag,
    route.gameId,
    route.originId,
    route.sort,
    route.colorGrid,
  ]);

  const categoryFilter = route.category;
  const aspectFilter = route.aspect;
  const creatorFilter = route.creator;
  const tagFilter = route.tag;
  const gameFilter = route.gameId;
  const originFilter = route.originId;
  const effectiveSort = route.sort ?? storeSort;

  const [selectMode, setSelectMode] = useState(false);
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [scanOpen, setScanOpen] = useState(false);
  const [connectOpen, setConnectOpen] = useState(false);
  const [editOpen, setEditOpen] = useState(false);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [groupOpen, setGroupOpen] = useState(false);
  const [lightboxPage, setLightboxPage] = useState<number | null>(null);

  useEffect(() => {
    return context.events.subscribe('gallery.changed', () => {
      void queryClient.invalidateQueries({ queryKey: ['gallery-overview'] });
      void queryClient.invalidateQueries({ queryKey: ['gallery-items'] });
      void queryClient.invalidateQueries({ queryKey: ['gallery-detail'] });
    });
  }, [context.events, queryClient]);

  const currentFilters = (overrides?: GalleryRouteFilters): GalleryRouteFilters => ({
    query: overrides?.query !== undefined ? overrides.query : searchText.trim(),
    category: overrides?.category !== undefined ? overrides.category : categoryFilter,
    aspect: overrides?.aspect !== undefined ? overrides.aspect : aspectFilter,
    creator: overrides?.creator !== undefined ? overrides.creator : creatorFilter,
    tag: overrides?.tag !== undefined ? overrides.tag : tagFilter,
    gameId: overrides?.gameId !== undefined ? overrides.gameId : gameFilter,
    originId: overrides?.originId !== undefined ? overrides.originId : originFilter,
    sort: overrides?.sort !== undefined ? overrides.sort : route.sort,
    colorGrid: overrides?.colorGrid !== undefined ? overrides.colorGrid : colorGrid,
  });

  const replaceFilters = (overrides: GalleryRouteFilters, nextItemId?: string | null) => {
    const merged = currentFilters(overrides);
    const normalizedQuery = (merged.query ?? '').trim();
    const normalizedGrid = normalizeColorGrid(merged.colorGrid);
    lastUrlQueryRef.current = normalizedQuery;
    lastUrlGridRef.current = normalizedGrid;
    const itemId = nextItemId !== undefined ? nextItemId : route.itemId;
    context.navigation.navigate(
      buildGalleryHref(route.scope === 'origins' ? 'all' : route.scope, itemId, {
        ...merged,
        query: normalizedQuery,
        colorGrid: normalizedGrid,
      }),
      { replace: true },
    );
  };

  const overviewQuery = useQuery({
    queryKey: ['gallery-overview'],
    queryFn: () => api.inspectGallery(),
  });

  const itemsQuery = useQuery({
    queryKey: [
      'gallery-items',
      route.scope,
      debouncedSearch,
      categoryFilter,
      creatorFilter,
      tagFilter,
      aspectFilter,
      gameFilter,
      originFilter,
      effectiveSort,
      debouncedColorGrid,
    ],
    enabled: route.scope !== 'origins',
    queryFn: () =>
      api.queryItems({
        query: debouncedSearch,
        scope: route.scope,
        category: categoryFilter,
        creator: creatorFilter,
        tag: tagFilter,
        aspectBucket: aspectFilter,
        gameId: gameFilter,
        originId: originFilter,
        sort: effectiveSort,
        colorGrid: debouncedColorGrid,
      }),
  });

  const items = itemsQuery.data ?? [];
  const activeItemId = route.itemId ?? items[0]?.id ?? null;
  const activeSummary = items.find((item) => item.id === activeItemId) ?? null;

  const detailQuery = useQuery({
    queryKey: ['gallery-detail', activeItemId],
    enabled: Boolean(activeItemId) && route.scope !== 'origins',
    queryFn: () => api.inspectItem(activeItemId as string),
  });

  const gamesActive = context.activePluginIds.includes(GAMES_PLUGIN_ID);
  const gameChoicesQuery = useQuery({
    queryKey: ['gallery-linked-game-choices'],
    enabled: editOpen && gamesActive,
    queryFn: () => api.listGamesForLink(),
  });

  const navigateScope = (nextScope: GalleryScope, nextItemId: string | null = null) => {
    if (nextScope === 'origins') {
      context.navigation.navigate(buildGalleryHref('origins', null));
      return;
    }
    const filters = currentFilters();
    context.navigation.navigate(buildGalleryHref(nextScope, nextItemId, filters));
  };

  const selectItem = (itemId: string) => {
    replaceFilters({}, itemId);
  };

  const handleSortChange = (nextSort: GallerySortKey) => {
    setStoreSort(nextSort);
    replaceFilters({ sort: nextSort });
  };

  const handleClearColorGrid = () => {
    setColorGrid('');
    replaceFilters({ colorGrid: '' });
  };

  const handleClearAllFilters = () => {
    setSearchText('');
    setColorGrid('');
    replaceFilters({
      query: '',
      category: null,
      aspect: null,
      creator: null,
      tag: null,
      gameId: null,
      originId: null,
      colorGrid: '',
    });
  };

  const toggleMultiSelect = (itemId: string) => {
    setSelectedIds((prev) =>
      prev.includes(itemId) ? prev.filter((id) => id !== itemId) : [...prev, itemId],
    );
  };

  const refreshAll = async () => {
    await queryClient.invalidateQueries({ queryKey: ['gallery-overview'] });
    await queryClient.invalidateQueries({ queryKey: ['gallery-items'] });
    await queryClient.invalidateQueries({ queryKey: ['gallery-detail'] });
  };

  const handleScan = async (scanner: string, rootPath: string, label: string) => {
    const res = await api.scanOrigin(scanner, rootPath, label);
    await refreshAll();
    context.notify({
      tone: 'positive',
      title: t('gallery.toast.scanComplete', {
        files: res.scannedFiles,
        items: res.itemsAffected,
      }),
    });
  };

  const handleConnectAccount = async (provider: string, secret: string) => {
    const res = await api.connectAccount(provider, secret);
    await refreshAll();
    context.notify({
      tone: 'positive',
      title: t('gallery.toast.accountConnected', {
        label: res.connection.label,
        count: res.syncedCount,
      }),
    });
  };

  const handleSyncConnection = async (connectionId: string) => {
    try {
      const res = await api.syncConnection(connectionId);
      await refreshAll();
      context.notify({
        tone: 'positive',
        title: t('gallery.toast.connectionSynced', {
          label: res.connection.label,
          count: res.syncedCount,
        }),
      });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleDisconnectConnection = async (connectionId: string) => {
    try {
      await api.disconnectConnection(connectionId);
      await refreshAll();
      context.notify({ tone: 'info', title: t('gallery.toast.accountDisconnected') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleRemoveOrigin = async (originId: string) => {
    try {
      await api.removeOrigin(originId);
      if (originFilter === originId) {
        replaceFilters({ originId: null });
      }
      await refreshAll();
      context.notify({ tone: 'info', title: t('gallery.toast.originRemoved') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleEdit = async (input: EditGalleryItemInput) => {
    await api.editItem(input);
    await refreshAll();
    context.notify({ tone: 'positive', title: t('gallery.toast.saved') });
  };

  const handleAutoFill = async () => {
    if (!detailQuery.data) {
      return;
    }
    try {
      const res = await api.fillItem(detailQuery.data.summary.id);
      await refreshAll();
      context.notify({
        tone: res.linkedCount > 0 ? 'positive' : 'info',
        title:
          res.linkedCount > 0
            ? t('gallery.toast.autoFilled', { count: res.linkedCount })
            : t('gallery.toast.autoFillNone'),
      });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleLinkCatalog = async (provider: string, externalId: string) => {
    if (!detailQuery.data) {
      return;
    }
    await api.linkCatalog(detailQuery.data.summary.id, provider, externalId);
    await refreshAll();
    context.notify({ tone: 'positive', title: t('gallery.toast.catalogLinked') });
  };

  const handleUnlinkCatalog = async (provider: string) => {
    if (!detailQuery.data) {
      return;
    }
    try {
      await api.unlinkCatalog(detailQuery.data.summary.id, provider);
      await refreshAll();
      context.notify({ tone: 'info', title: t('gallery.toast.catalogUnlinked') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleToggleFavorite = async () => {
    if (!detailQuery.data) {
      return;
    }
    try {
      await api.editItem({
        itemId: detailQuery.data.summary.id,
        updateFavorite: true,
        favorite: !detailQuery.data.summary.favorite,
      });
      await refreshAll();
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleGroupSelected = async (title: string) => {
    try {
      const merged = await api.groupItems(selectedIds, title);
      setSelectedIds([]);
      setSelectMode(false);
      await refreshAll();
      selectItem(merged.summary.id);
      context.notify({ tone: 'positive', title: t('gallery.toast.grouped') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const handleSplitSet = async () => {
    if (!detailQuery.data) {
      return;
    }
    try {
      const result = await api.splitItem(detailQuery.data.summary.id);
      await refreshAll();
      context.notify({
        tone: 'positive',
        title: t('gallery.toast.split', { count: result.length }),
      });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatGalleryError(err, t) });
    }
  };

  const overview = overviewQuery.data;
  const counts = overview?.scopeCounts;
  const hasColorSketch = colorGrid.length > 0;
  const hasActiveColorQuery = debouncedColorGrid.length > 0;
  const hasOtherFilters = Boolean(
    searchText.trim() ||
      categoryFilter ||
      creatorFilter ||
      tagFilter ||
      aspectFilter ||
      gameFilter ||
      originFilter,
  );
  const hasFilters = hasColorSketch || hasOtherFilters;
  const matchedInspectorPage =
    hasActiveColorQuery && activeSummary && activeSummary.pageCount > 1
      ? activeSummary.matchedPageIndex
      : 0;

  const scopes: Array<{ id: GalleryScope; label: string; count?: number }> = [
    { id: 'all', label: t('gallery.scope.all'), count: counts?.all },
    { id: 'local', label: t('gallery.scope.local'), count: counts?.local },
    { id: 'online', label: t('gallery.scope.online'), count: counts?.online },
    { id: 'sets', label: t('gallery.scope.sets'), count: counts?.sets },
    { id: 'needs-match', label: t('gallery.scope.needsMatch'), count: counts?.needsMatch },
    { id: 'favorites', label: t('gallery.scope.favorites'), count: counts?.favorites },
    { id: 'origins', label: t('gallery.scope.origins'), count: overview?.origins.length },
  ];

  const aspects: ReadonlyArray<{ id: GalleryAspectBucket; label: string }> = [
    { id: 'landscape', label: t('gallery.aspect.landscape') },
    { id: 'ultrawide', label: t('gallery.aspect.ultrawide') },
    { id: 'portrait', label: t('gallery.aspect.portrait') },
    { id: 'square', label: t('gallery.aspect.square') },
  ];

  const handleNavigateLightboxItem = (delta: -1 | 1) => {
    if (!activeItemId || items.length < 2) {
      return;
    }
    const idx = items.findIndex((item) => item.id === activeItemId);
    if (idx < 0) {
      return;
    }
    const next = items[(idx + delta + items.length) % items.length];
    if (next) {
      selectItem(next.id);
      setLightboxPage(hasActiveColorQuery && next.pageCount > 1 ? next.matchedPageIndex : 0);
    }
  };

  const localConnections = (overview?.origins ?? []).filter((o) => o.local);
  const onlineConnections = (overview?.origins ?? []).filter((o) => !o.local);

  return (
    <div className="gal-workspace" data-color-scheme={colorScheme}>
      <nav className="gal-sidebar" aria-label={t('gallery.title')}>
        <div className="gal-sidebar-scroll">
          <div>
            <div className="gal-section-title">{t('gallery.section.library')}</div>
            <div className="gal-nav-list">
              {scopes.map((scope) => (
                <button
                  key={scope.id}
                  type="button"
                  className="gal-nav-item"
                  data-active={route.scope === scope.id}
                  onClick={() => navigateScope(scope.id)}
                >
                  <span className="gal-nav-label">{scope.label}</span>
                  {scope.count !== undefined ? (
                    <span className="gal-nav-count">{scope.count}</span>
                  ) : null}
                </button>
              ))}
            </div>
          </div>

          {overview && overview.categories.length > 0 ? (
            <div>
              <div className="gal-section-title">{t('gallery.section.categories')}</div>
              <div className="gal-chip-wrap">
                {overview.categories.map((cat) => (
                  <button
                    key={cat}
                    type="button"
                    className="gal-chip"
                    data-active={categoryFilter === cat}
                    onClick={() =>
                      replaceFilters({ category: categoryFilter === cat ? null : cat })
                    }
                  >
                    {cat}
                  </button>
                ))}
              </div>
            </div>
          ) : null}

          <div>
            <div className="gal-section-title">{t('gallery.section.aspect')}</div>
            <div className="gal-chip-wrap">
              {aspects.map((aspect) => (
                <button
                  key={aspect.id}
                  type="button"
                  className="gal-chip"
                  data-active={aspectFilter === aspect.id}
                  onClick={() =>
                    replaceFilters({ aspect: aspectFilter === aspect.id ? null : aspect.id })
                  }
                >
                  {aspect.label}
                </button>
              ))}
            </div>
          </div>

          {overview && overview.linkedGames.length > 0 ? (
            <div>
              <div className="gal-section-title">{t('gallery.section.games')}</div>
              <div className="gal-nav-list">
                {overview.linkedGames.map((game) => (
                  <button
                    key={game.gameId}
                    type="button"
                    className="gal-nav-item"
                    data-active={gameFilter === game.gameId}
                    onClick={() =>
                      replaceFilters({ gameId: gameFilter === game.gameId ? null : game.gameId })
                    }
                  >
                    <span className="gal-nav-label">{game.gameTitle}</span>
                    <span className="gal-nav-count">{game.itemCount}</span>
                  </button>
                ))}
              </div>
            </div>
          ) : null}

          {overview && overview.creators.length > 0 ? (
            <div>
              <div className="gal-section-title">{t('gallery.section.creators')}</div>
              <div className="gal-chip-wrap">
                {overview.creators.map((creator) => (
                  <button
                    key={creator}
                    type="button"
                    className="gal-chip"
                    data-active={creatorFilter === creator}
                    onClick={() =>
                      replaceFilters({ creator: creatorFilter === creator ? null : creator })
                    }
                  >
                    {creator}
                  </button>
                ))}
              </div>
            </div>
          ) : null}

          {overview && overview.tags.length > 0 ? (
            <div>
              <div className="gal-section-title">{t('gallery.section.tags')}</div>
              <div className="gal-chip-wrap">
                {overview.tags.map((tag) => (
                  <button
                    key={tag}
                    type="button"
                    className="gal-chip"
                    data-active={tagFilter === tag}
                    onClick={() => replaceFilters({ tag: tagFilter === tag ? null : tag })}
                  >
                    {`#${tag}`}
                  </button>
                ))}
              </div>
            </div>
          ) : null}
        </div>

        {overview?.permissions.canManageOrigins ? (
          <div className="gal-sidebar-footer">
            <Button variant="accent" onPress={() => setScanOpen(true)}>
              <FolderAdd />
              <Text>{t('gallery.action.scanFolder')}</Text>
            </Button>
          </div>
        ) : null}
      </nav>

      <main className="gal-main">
        {route.scope === 'origins' ? (
          <div className="gal-canvas">
            <div style={{ display: 'flex', flexDirection: 'column', gap: 18, maxWidth: 860 }}>
              <div
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  flexWrap: 'wrap',
                  gap: 8,
                }}
              >
                <h2 style={{ margin: 0, fontSize: 18 }}>{t('gallery.section.origins')}</h2>
                {overview?.permissions.canManageOrigins ? (
                  <div style={{ display: 'flex', gap: 8 }}>
                    {overview.accountProviders.length > 0 ? (
                      <Button variant="secondary" onPress={() => setConnectOpen(true)}>
                        <Cloud />
                        <Text>{t('gallery.action.connectAccount')}</Text>
                      </Button>
                    ) : null}
                    <Button variant="accent" onPress={() => setScanOpen(true)}>
                      <FolderAdd />
                      <Text>{t('gallery.action.scanFolder')}</Text>
                    </Button>
                  </div>
                ) : null}
              </div>

              <section style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                <div className="gal-section-title" style={{ paddingLeft: 0 }}>
                  {t('gallery.origins.localSection')}
                </div>
                {localConnections.length > 0 ? (
                  localConnections.map((origin) => (
                    <div key={origin.id} className="gal-origin-card">
                      <div style={{ minWidth: 0 }}>
                        <div style={{ fontWeight: 600, fontSize: 14 }}>{origin.label}</div>
                        <div className="gal-mono" style={{ color: 'var(--gal-muted)' }}>
                          {origin.rootPath}
                        </div>
                        <div style={{ fontSize: 12, color: 'var(--gal-muted)', marginTop: 4 }}>
                          {`${origin.scanner} · ${t('gallery.origins.assets', { count: origin.assetCount })}`}
                        </div>
                      </div>
                      <div style={{ display: 'flex', gap: 6, flexShrink: 0 }}>
                        <ActionButton size="S" onPress={() => void handleSyncConnection(origin.id)}>
                          <Refresh />
                          <Text>{t('gallery.action.refresh')}</Text>
                        </ActionButton>
                        <ActionButton size="S" onPress={() => void handleRemoveOrigin(origin.id)}>
                          <Delete />
                          <Text>{t('gallery.action.remove')}</Text>
                        </ActionButton>
                      </div>
                    </div>
                  ))
                ) : (
                  <div className="gal-empty" style={{ padding: 16 }}>
                    {t('gallery.origins.empty')}
                  </div>
                )}
              </section>

              <section style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                <div className="gal-section-title" style={{ paddingLeft: 0 }}>
                  {t('gallery.origins.accountsSection')}
                </div>
                {onlineConnections.length > 0 ? (
                  onlineConnections.map((conn) => (
                    <div key={conn.id} className="gal-origin-card">
                      <div style={{ minWidth: 0 }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                          <span style={{ fontWeight: 600, fontSize: 14 }}>{conn.label}</span>
                          <Badge variant={conn.connected ? 'positive' : 'neutral'}>
                            {conn.connected
                              ? t('gallery.origins.connected')
                              : t('gallery.origins.disconnected')}
                          </Badge>
                        </div>
                        <div style={{ fontSize: 12, color: 'var(--gal-muted)', marginTop: 4 }}>
                          {`${conn.scanner} · ${t('gallery.origins.assets', { count: conn.assetCount })}`}
                        </div>
                      </div>
                      <div style={{ display: 'flex', gap: 6, flexShrink: 0 }}>
                        {conn.connected ? (
                          <>
                            <ActionButton
                              size="S"
                              onPress={() => void handleSyncConnection(conn.id)}
                            >
                              <Refresh />
                              <Text>{t('gallery.action.sync')}</Text>
                            </ActionButton>
                            <ActionButton
                              size="S"
                              onPress={() => void handleDisconnectConnection(conn.id)}
                            >
                              <Text>{t('gallery.action.disconnect')}</Text>
                            </ActionButton>
                          </>
                        ) : null}
                        <ActionButton size="S" onPress={() => void handleRemoveOrigin(conn.id)}>
                          <Delete />
                          <Text>{t('gallery.action.remove')}</Text>
                        </ActionButton>
                      </div>
                    </div>
                  ))
                ) : (
                  <div className="gal-empty" style={{ padding: 16 }}>
                    {t('gallery.origins.accountsEmpty')}
                  </div>
                )}
              </section>

              {overview && overview.catalogs.length > 0 ? (
                <section style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                  <div className="gal-section-title" style={{ paddingLeft: 0 }}>
                    {t('gallery.origins.catalogsSection')}
                  </div>
                  {overview.catalogs.map((cat) => (
                    <div key={cat.id} className="gal-origin-card">
                      <div style={{ minWidth: 0 }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                          <span style={{ fontWeight: 600, fontSize: 14 }}>{cat.displayName}</span>
                          <Badge variant={cat.available ? 'positive' : 'notice'}>
                            {cat.available
                              ? t('gallery.origins.available')
                              : t('gallery.origins.unavailable')}
                          </Badge>
                          {cat.supportsHashLookup ? <Badge variant="informative">MD5</Badge> : null}
                        </div>
                        <div style={{ fontSize: 12, color: 'var(--gal-muted)', marginTop: 4 }}>
                          {cat.statusText}
                        </div>
                      </div>
                    </div>
                  ))}
                </section>
              ) : null}
            </div>
          </div>
        ) : (
          <>
            <div className="gal-toolbar">
              <div className="gal-toolbar-search">
                <SearchField
                  aria-label={t('gallery.searchPlaceholder')}
                  placeholder={t('gallery.searchPlaceholder')}
                  value={searchText}
                  onChange={setSearchText}
                />
              </div>
              <ColorSketchPopover
                colorGrid={colorGrid}
                aspectFilter={aspectFilter}
                colorScheme={colorScheme}
                onChangeGrid={setColorGrid}
                onClearGrid={handleClearColorGrid}
                onChangeAspect={(nextAspect) => replaceFilters({ aspect: nextAspect })}
              />
              <div className="gal-toolbar-sort">
                <Picker
                  aria-label={t('gallery.sort.label')}
                  selectedKey={hasColorSketch ? 'match' : effectiveSort}
                  isDisabled={hasColorSketch}
                  onSelectionChange={(key) => {
                    if (typeof key === 'string' && key !== 'match') {
                      handleSortChange(key as GallerySortKey);
                    }
                  }}
                >
                  {hasColorSketch ? (
                    <PickerItem id="match">{t('gallery.sort.match')}</PickerItem>
                  ) : null}
                  <PickerItem id="recent">{t('gallery.sort.recent')}</PickerItem>
                  <PickerItem id="captured">{t('gallery.sort.captured')}</PickerItem>
                  <PickerItem id="title">{t('gallery.sort.title')}</PickerItem>
                  <PickerItem id="rating">{t('gallery.sort.rating')}</PickerItem>
                  <PickerItem id="size">{t('gallery.sort.size')}</PickerItem>
                </Picker>
              </div>
              <div className="gal-toolbar-spacer" />
              {overview?.permissions.canEdit ? (
                <ToggleButton
                  size="S"
                  isSelected={selectMode}
                  onChange={(next) => {
                    setSelectMode(next);
                    if (!next) {
                      setSelectedIds([]);
                    }
                  }}
                >
                  <Text>{t('gallery.action.selectMode')}</Text>
                </ToggleButton>
              ) : null}
              <SegmentedControl
                selectedKey={viewMode}
                onSelectionChange={(key) => {
                  if (typeof key === 'string') {
                    setViewMode(key as GalleryViewMode);
                  }
                }}
              >
                <SegmentedControlItem id="waterfall" aria-label={t('gallery.view.waterfall')}>
                  <ViewGridFluid />
                </SegmentedControlItem>
                <SegmentedControlItem id="grid" aria-label={t('gallery.view.grid')}>
                  <ViewGrid />
                </SegmentedControlItem>
                <SegmentedControlItem id="table" aria-label={t('gallery.view.table')}>
                  <ViewList />
                </SegmentedControlItem>
              </SegmentedControl>
            </div>

            {selectMode ? (
              <div className="gal-batch-bar">
                <Button
                  variant="accent"
                  size="S"
                  isDisabled={selectedIds.length < 2}
                  onPress={() => setGroupOpen(true)}
                >
                  {t('gallery.action.group', { count: selectedIds.length })}
                </Button>
                <ActionButton
                  isQuiet
                  size="S"
                  onPress={() => {
                    setSelectedIds([]);
                    setSelectMode(false);
                  }}
                >
                  <Text>{t('gallery.action.clearSelection')}</Text>
                </ActionButton>
              </div>
            ) : null}

            <div className="gal-canvas">
              {items.length === 0 ? (
                <div className="gal-empty">
                  <strong style={{ fontSize: 16, color: 'var(--gal-text)' }}>
                    {hasColorSketch
                      ? t('gallery.empty.colorTitle')
                      : hasFilters
                        ? t('gallery.empty.filteredTitle')
                        : t('gallery.empty.title')}
                  </strong>
                  <span>
                    {hasColorSketch
                      ? t('gallery.empty.colorBody')
                      : hasFilters
                        ? t('gallery.empty.filteredBody')
                        : t('gallery.empty.body')}
                  </span>
                  {hasColorSketch ? (
                    <div className="gal-empty-actions">
                      <Button variant="secondary" onPress={handleClearColorGrid}>
                        {t('gallery.action.clearColorSketch')}
                      </Button>
                      {hasOtherFilters ? (
                        <Button variant="secondary" onPress={handleClearAllFilters}>
                          {t('gallery.action.clearFilters')}
                        </Button>
                      ) : null}
                    </div>
                  ) : hasFilters ? (
                    <Button variant="secondary" onPress={handleClearAllFilters}>
                      {t('gallery.action.clearFilters')}
                    </Button>
                  ) : overview?.permissions.canManageOrigins ? (
                    <Button variant="accent" onPress={() => setScanOpen(true)}>
                      <FolderAdd />
                      <Text>{t('gallery.action.scanFolder')}</Text>
                    </Button>
                  ) : null}
                </div>
              ) : viewMode === 'table' ? (
                <div className="gal-table-wrap">
                  <TableView
                    aria-label={t('gallery.title')}
                    selectionMode="single"
                    selectedKeys={activeItemId ? [activeItemId] : []}
                    onSelectionChange={(keys) => {
                      if (keys !== 'all') {
                        const first = keys.values().next().value;
                        if (typeof first === 'string') {
                          selectItem(first);
                        }
                      }
                    }}
                  >
                    <TableHeader>
                      <Column id="title" isRowHeader minWidth={160}>
                        {t('gallery.table.title')}
                      </Column>
                      <Column id="category" width={104}>
                        {t('gallery.table.category')}
                      </Column>
                      <Column id="creator" width={104}>
                        {t('gallery.table.creator')}
                      </Column>
                      <Column id="dims" width={96}>
                        {t('gallery.table.dimensions')}
                      </Column>
                      <Column id="pages" width={64} align="end">
                        {t('gallery.table.pages')}
                      </Column>
                      <Column id="game" minWidth={112}>
                        {t('gallery.table.game')}
                      </Column>
                    </TableHeader>
                    <TableBody>
                      {items.map((item) => (
                        <Row key={item.id} id={item.id}>
                          <Cell>{item.title}</Cell>
                          <Cell>{item.category}</Cell>
                          <Cell>{item.creator || '—'}</Cell>
                          <Cell>{item.width > 0 ? `${item.width}×${item.height}` : '—'}</Cell>
                          <Cell>{String(item.pageCount)}</Cell>
                          <Cell>{item.gameTitle || item.externalHint || '—'}</Cell>
                        </Row>
                      ))}
                    </TableBody>
                  </TableView>
                </div>
              ) : (
                <div className={viewMode === 'waterfall' ? 'gal-waterfall' : 'gal-grid'}>
                  {items.map((item) => {
                    const isChecked = selectedIds.includes(item.id);
                    const openPage =
                      hasActiveColorQuery && item.pageCount > 1 ? item.matchedPageIndex : 0;
                    const aspectStyle =
                      viewMode === 'waterfall' && item.width > 0 && item.height > 0
                        ? { aspectRatio: `${item.width} / ${item.height}` }
                        : undefined;
                    return (
                      <button
                        key={item.id}
                        type="button"
                        className="gal-waterfall-card"
                        data-selected={activeItemId === item.id}
                        onClick={() => {
                          if (selectMode) {
                            toggleMultiSelect(item.id);
                          } else {
                            selectItem(item.id);
                          }
                        }}
                        onDoubleClick={() => {
                          selectItem(item.id);
                          if (item.pageCount > 0) {
                            setLightboxPage(openPage);
                          }
                        }}
                      >
                        <div
                          className="gal-thumb-frame"
                          style={{ background: item.dominantColor, ...aspectStyle }}
                        >
                          {item.thumbnailUri ? (
                            <img
                              className="gal-thumb-img"
                              src={item.thumbnailUri}
                              alt={item.title}
                              loading="lazy"
                            />
                          ) : (
                            <div
                              style={{
                                display: 'flex',
                                alignItems: 'center',
                                justifyContent: 'center',
                                width: '100%',
                                height: '100%',
                                color: '#fff',
                                fontSize: 12,
                                padding: 12,
                              }}
                            >
                              {item.category}
                            </div>
                          )}
                          {selectMode ? (
                            <div className="gal-select-dot" data-checked={isChecked}>
                              {isChecked ? '✓' : ''}
                            </div>
                          ) : null}
                          <div className="gal-badge-stack">
                            {hasActiveColorQuery &&
                            item.pageCount > 1 &&
                            item.matchedPageIndex > 0 ? (
                              <span className="gal-pill gal-pill-match">
                                {`P${item.matchedPageIndex + 1}`}
                              </span>
                            ) : null}
                            {item.pageCount > 1 ? (
                              <span className="gal-pill">{`${item.pageCount}P`}</span>
                            ) : null}
                            {item.hasOnline && !item.hasLocal ? (
                              <span className="gal-pill">☁</span>
                            ) : null}
                            {item.favorite ? <span className="gal-pill">♥</span> : null}
                          </div>
                        </div>
                        <div className="gal-card-meta">
                          <div className="gal-card-title" title={item.title}>
                            {item.title}
                          </div>
                          <div className="gal-card-sub">
                            <span>
                              {item.creator || item.gameTitle || item.externalHint || item.category}
                            </span>
                            <span>
                              {item.width > 0 ? `${item.width}×${item.height}` : item.category}
                            </span>
                          </div>
                        </div>
                      </button>
                    );
                  })}
                </div>
              )}
            </div>
          </>
        )}
      </main>

      {route.scope !== 'origins' ? (
        <GalleryInspector
          key={`${activeItemId ?? 'empty'}:${matchedInspectorPage}`}
          detail={detailQuery.data ?? null}
          initialPageIndex={matchedInspectorPage}
          hasCatalogs={(overview?.catalogs.length ?? 0) > 0}
          onOpenLightbox={(pageIdx) => setLightboxPage(pageIdx)}
          onToggleFavorite={() => void handleToggleFavorite()}
          onOpenEdit={() => setEditOpen(true)}
          onOpenCatalog={() => setCatalogOpen(true)}
          onAutoFill={() => void handleAutoFill()}
          onUnlinkCatalog={(provider) => void handleUnlinkCatalog(provider)}
          onSplitSet={() => void handleSplitSet()}
        />
      ) : null}

      {lightboxPage !== null && detailQuery.data && detailQuery.data.pages.length > 0 ? (
        <GalleryLightbox
          key={detailQuery.data.summary.id}
          detail={detailQuery.data}
          initialPageIndex={lightboxPage}
          onClose={() => setLightboxPage(null)}
          onNavigateItem={handleNavigateLightboxItem}
        />
      ) : null}

      <DialogContainer onDismiss={() => setScanOpen(false)}>
        {scanOpen && overview ? (
          <ScanFolderDialog
            context={context}
            scanners={overview.scanners}
            onSubmit={handleScan}
            onClose={() => setScanOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setConnectOpen(false)}>
        {connectOpen && overview ? (
          <ConnectAccountDialog
            providers={overview.accountProviders}
            onSubmit={handleConnectAccount}
            onClose={() => setConnectOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setCatalogOpen(false)}>
        {catalogOpen && detailQuery.data && overview ? (
          <MatchCatalogDialog
            detail={detailQuery.data}
            catalogs={overview.catalogs}
            onSearch={(provider, query) => api.searchCatalog(provider, query)}
            onLink={handleLinkCatalog}
            onClose={() => setCatalogOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setEditOpen(false)}>
        {editOpen && detailQuery.data ? (
          <EditGalleryItemDialog
            detail={detailQuery.data}
            gameChoices={gameChoicesQuery.data ?? []}
            onSubmit={handleEdit}
            onClose={() => setEditOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setGroupOpen(false)}>
        {groupOpen ? (
          <GroupItemsDialog
            count={selectedIds.length}
            defaultTitle={items.find((i) => i.id === selectedIds[0])?.title ?? ''}
            onSubmit={handleGroupSelected}
            onClose={() => setGroupOpen(false)}
          />
        ) : null}
      </DialogContainer>
    </div>
  );
}
