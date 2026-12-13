import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Button,
  DialogContainer,
  Heading,
  InlineAlert,
  ProgressCircle,
  Text,
  type TextFieldRef,
} from '@react-spectrum/s2';
import ChevronLeftIcon from '@react-spectrum/s2/icons/ChevronLeft';
import FolderSearchIcon from '@react-spectrum/s2/icons/FolderSearch';
import ListBulletedIcon from '@react-spectrum/s2/icons/ListBulleted';
import UserAddIcon from '@react-spectrum/s2/icons/UserAdd';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  type CSSProperties,
  type KeyboardEvent as ReactKeyboardEvent,
  type PointerEvent as ReactPointerEvent,
  useContext,
  useDeferredValue,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { createGamesApi } from './api';
import { AddGameDialog } from './components/dialogs/AddGameDialog';
import { ConnectAccountDialog } from './components/dialogs/ConnectAccountDialog';
import { EditMetadataDialog } from './components/dialogs/EditMetadataDialog';
import { IdentifyGameDialog } from './components/dialogs/IdentifyGameDialog';
import { ReassignObservationDialog } from './components/dialogs/ReassignObservationDialog';
import { ScanDirectoryDialog } from './components/dialogs/ScanDirectoryDialog';
import { GameInspector } from './components/GameInspector';
import { GamesSidebar } from './components/GamesSidebar';
import { GamesTableView } from './components/GamesTableView';
import { PosterGrid } from './components/PosterGrid';
import { ShelfToolbar } from './components/ShelfToolbar';
import { SourcesView } from './components/SourcesView';
import { formatGamesError, useGamesI18n } from './i18n';
import { buildGamesHref, buildGamesPath, normalizeSubHref, parseGamesLocation } from './routing';
import {
  GamesStoreContext,
  INSPECTOR_MIN_WIDTH,
  resolveWidePanelWidths,
  SIDEBAR_MIN_WIDTH,
  useGamesStore,
} from './store';
import type { GamesLayoutMode } from './types';

interface GamesWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

const RSS_PLUGIN_ID = 'lazytuihub.plugin.tuihub.rss';
const WIDE_BREAKPOINT_PX = 1040;
const MEDIUM_BREAKPOINT_PX = 680;
const OVERLAY_EXIT_MS = 200;

function layoutModeForWidth(width: number): GamesLayoutMode {
  if (width >= WIDE_BREAKPOINT_PX) {
    return 'wide';
  }
  if (width >= MEDIUM_BREAKPOINT_PX) {
    return 'medium';
  }
  return 'mobile';
}

function useOverlayPresence(open: boolean, instant: boolean, durationMs = OVERLAY_EXIT_MS) {
  const [keptMounted, setKeptMounted] = useState(open);

  useEffect(() => {
    if (open) {
      setKeptMounted(true);
      return;
    }
    if (instant) {
      setKeptMounted(false);
      return;
    }
    const timer = window.setTimeout(() => setKeptMounted(false), durationMs);
    return () => window.clearTimeout(timer);
  }, [open, instant, durationMs]);

  const present = open || (!instant && keptMounted);
  return { present, closing: !open && present };
}

interface PanelResizerProps {
  readonly side: 'left' | 'right';
  readonly label: string;
  readonly value: number;
  readonly min: number;
  readonly max: number;
  readonly dragging: boolean;
  readonly onDraggingChange: (dragging: boolean) => void;
  readonly onChange: (next: number) => void;
  readonly onReset: () => void;
}

function PanelResizer({
  side,
  label,
  value,
  min,
  max,
  dragging,
  onDraggingChange,
  onChange,
  onReset,
}: PanelResizerProps) {
  const cleanupDragRef = useRef<(() => void) | null>(null);

  useEffect(() => {
    return () => {
      cleanupDragRef.current?.();
    };
  }, []);

  const handlePointerDown = (event: ReactPointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) {
      return;
    }
    event.preventDefault();
    cleanupDragRef.current?.();

    const startX = event.clientX;
    const startWidth = value;
    const maxAtStart = max;
    const sign = (side === 'left' ? 1 : -1) * (document.dir === 'rtl' ? -1 : 1);
    onDraggingChange(true);

    const finish = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', finish);
      window.removeEventListener('pointercancel', finish);
      cleanupDragRef.current = null;
      onDraggingChange(false);
    };

    const onMove = (moveEvent: PointerEvent) => {
      const next = Math.min(
        maxAtStart,
        Math.max(min, Math.round(startWidth + (moveEvent.clientX - startX) * sign)),
      );
      onChange(next);
    };

    cleanupDragRef.current = finish;
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', finish);
    window.addEventListener('pointercancel', finish);
  };

  const handleKeyDown = (event: ReactKeyboardEvent<HTMLDivElement>) => {
    const sign = (side === 'left' ? 1 : -1) * (document.dir === 'rtl' ? -1 : 1);
    const step = event.shiftKey ? 24 : 12;
    if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
      event.preventDefault();
      event.stopPropagation();
      const delta = (event.key === 'ArrowRight' ? 1 : -1) * sign * step;
      onChange(Math.min(max, Math.max(min, value + delta)));
    } else if (event.key === 'Home') {
      event.preventDefault();
      event.stopPropagation();
      onChange(min);
    } else if (event.key === 'End') {
      event.preventDefault();
      event.stopPropagation();
      onChange(max);
    } else if (event.key === 'Enter' || event.key === 'Backspace' || event.key === 'Delete') {
      event.preventDefault();
      event.stopPropagation();
      onReset();
    }
  };

  return (
    <div
      role="slider"
      tabIndex={0}
      aria-orientation="vertical"
      aria-label={label}
      aria-valuemin={min}
      aria-valuemax={max}
      aria-valuenow={value}
      className={`games-resizer is-${side}`}
      data-dragging={dragging ? 'true' : undefined}
      onPointerDown={handlePointerDown}
      onDoubleClick={onReset}
      onKeyDown={handleKeyDown}
    />
  );
}

const loadingStateStyle = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 40,
  minHeight: 280,
});

const errorBoxStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  padding: 24,
  maxWidth: 520,
});

const sourcesToolbarActionsStyle = style({
  display: 'flex',
  alignItems: 'center',
  flexWrap: 'wrap',
  gap: 8,
  flexShrink: 0,
});

export function GamesWorkspace({ context, colorScheme }: GamesWorkspaceProps) {
  const { locale, t } = useGamesI18n();
  const queryClient = useQueryClient();
  const storeApi = useContext(GamesStoreContext);
  const rootRef = useRef<HTMLDivElement | null>(null);
  const searchRef = useRef<TextFieldRef<HTMLInputElement> | null>(null);

  const api = useMemo(() => createGamesApi(context.api), [context.api]);

  const layoutMode = useGamesStore((state) => state.layoutMode);
  const section = useGamesStore((state) => state.section);
  const scope = useGamesStore((state) => state.scope);
  const connectionId = useGamesStore((state) => state.connectionId);
  const query = useGamesStore((state) => state.query);
  const appliedQuery = useGamesStore((state) => state.appliedQuery);
  const category = useGamesStore((state) => state.category);
  const provider = useGamesStore((state) => state.provider);
  const sort = useGamesStore((state) => state.sort);
  const viewMode = useGamesStore((state) => state.viewMode);
  const sidebarOpen = useGamesStore((state) => state.sidebarOpen);
  const inspectorOpen = useGamesStore((state) => state.inspectorOpen);
  const preferredSidebarWidth = useGamesStore((state) => state.preferredSidebarWidth);
  const preferredInspectorWidth = useGamesStore((state) => state.preferredInspectorWidth);
  const overlaySidebarOpen = useGamesStore((state) => state.overlaySidebarOpen);
  const overlayInspectorOpen = useGamesStore((state) => state.overlayInspectorOpen);
  const selectedGameId = useGamesStore((state) => state.selectedGameId);
  const activeDialog = useGamesStore((state) => state.activeDialog);

  const setLayoutMode = useGamesStore((state) => state.setLayoutMode);
  const setSection = useGamesStore((state) => state.setSection);
  const setAppliedQuery = useGamesStore((state) => state.setAppliedQuery);
  const toggleSidebar = useGamesStore((state) => state.toggleSidebar);
  const setPreferredSidebarWidth = useGamesStore((state) => state.setPreferredSidebarWidth);
  const setPreferredInspectorWidth = useGamesStore((state) => state.setPreferredInspectorWidth);
  const closeOverlays = useGamesStore((state) => state.closeOverlays);
  const openDialog = useGamesStore((state) => state.openDialog);
  const closeDialog = useGamesStore((state) => state.closeDialog);

  const [containerWidth, setContainerWidth] = useState(1280);
  const [activeResizeSide, setActiveResizeSide] = useState<'left' | 'right' | null>(null);
  const [mobileSearchFocusNonce, setMobileSearchFocusNonce] = useState(0);
  const lastSyncedHrefRef = useRef<string | null>(null);
  const lastSyncedPathRef = useRef<string | null>(null);
  const mountedOnceRef = useRef(false);

  const deferredQuery = useDeferredValue(query);

  useEffect(() => {
    const trimmed = query.trim();
    if (trimmed === appliedQuery) {
      return;
    }
    const timer = window.setTimeout(() => setAppliedQuery(trimmed), trimmed.length === 0 ? 0 : 200);
    return () => window.clearTimeout(timer);
  }, [appliedQuery, query, setAppliedQuery]);

  // Measure container width with ResizeObserver for responsive breakpoints and panel budgets.
  useEffect(() => {
    const el = rootRef.current;
    if (!el) {
      return;
    }
    const updateWidth = (width: number) => {
      if (width > 0) {
        const rounded = Math.round(width);
        setContainerWidth(rounded);
        setLayoutMode(layoutModeForWidth(rounded));
      }
    };
    updateWidth(el.getBoundingClientRect().width);
    if (typeof ResizeObserver === 'undefined') {
      return;
    }
    const observer = new ResizeObserver((entries) => {
      for (const entry of entries) {
        updateWidth(entry.contentRect.width);
      }
    });
    observer.observe(el);
    return () => observer.disconnect();
  }, [setLayoutMode]);

  useEffect(() => {
    if (layoutMode !== 'wide') {
      setActiveResizeSide(null);
    }
  }, [layoutMode]);

  const overviewQuery = useQuery({
    queryKey: ['overview'],
    queryFn: ({ signal }) => api.getOverview(signal),
  });

  const shelfParams = useMemo(
    () => ({
      query: deferredQuery,
      category,
      provider,
      scope,
      sort,
      connection: connectionId,
    }),
    [category, connectionId, deferredQuery, provider, scope, sort],
  );

  const shelfQuery = useQuery({
    queryKey: ['shelf', shelfParams],
    queryFn: ({ signal }) => api.getShelf(shelfParams, signal),
    enabled: section === 'library',
  });

  const isRssActive = context.activePluginIds.includes(RSS_PLUGIN_ID);

  useEffect(() => {
    if (!overviewQuery.data) return;
    const needsMatch = overviewQuery.data.scopeCounts.needsMatchCount;
    context.setPageBadge(needsMatch > 0 ? needsMatch : null);
  }, [context, overviewQuery.data]);

  useEffect(() => {
    return context.events.subscribeAll(() => {
      void queryClient.invalidateQueries({ queryKey: ['overview'] });
      void queryClient.invalidateQueries({ queryKey: ['shelf'] });
      void queryClient.invalidateQueries({ queryKey: ['game'] });
    });
  }, [context.events, queryClient]);

  // Direction 1: Sync external URL (initial mount, popstate Back/Forward, Global Search, 2A sidebar reset) -> Store.
  useEffect(() => {
    if (!storeApi) {
      return;
    }
    const syncFromUrl = () => {
      const actualHref = normalizeSubHref(context.navigation.path, context.navigation.searchParams);
      if (actualHref === lastSyncedHrefRef.current) {
        return;
      }

      const defaultSort = storeApi.getState().sort;
      const parsed = parseGamesLocation(
        context.navigation.path,
        context.navigation.searchParams,
        defaultSort,
      );
      mountedOnceRef.current = true;

      if (parsed.bareRoot) {
        const snapshot = {
          section: 'library' as const,
          scope: 'All' as const,
          connectionId: null,
          selectedGameId: null,
          query: '',
          category: null,
          provider: null,
          sort: defaultSort,
        };
        storeApi.getState().applyRouteState(snapshot);
        const canonical = buildGamesHref(snapshot);
        lastSyncedPathRef.current = buildGamesPath(
          snapshot.section,
          snapshot.scope,
          snapshot.connectionId,
        );
        lastSyncedHrefRef.current = canonical;
        context.navigation.navigate(canonical, { replace: true });
        return;
      }

      storeApi.getState().applyRouteState(parsed);
      const canonical = buildGamesHref(parsed);
      lastSyncedPathRef.current = buildGamesPath(parsed.section, parsed.scope, parsed.connectionId);
      lastSyncedHrefRef.current = canonical;
      if (parsed.needsReplace || canonical !== actualHref) {
        context.navigation.navigate(canonical, { replace: true });
      }
    };
    syncFromUrl();
    return context.navigation.subscribe(syncFromUrl);
  }, [context.navigation, storeApi]);

  // Direction 2: Sync user-initiated Store navigation -> URL (1B: path changes push, ?game=/filters replace).
  useEffect(() => {
    if (!mountedOnceRef.current) {
      return;
    }
    const snapshot = {
      section,
      scope,
      connectionId,
      selectedGameId,
      query: appliedQuery,
      category,
      provider,
      sort,
    };
    const nextPath = buildGamesPath(section, scope, connectionId);
    const nextHref = buildGamesHref(snapshot);
    if (nextHref === lastSyncedHrefRef.current) {
      return;
    }
    const replace = nextPath === lastSyncedPathRef.current;
    lastSyncedPathRef.current = nextPath;
    lastSyncedHrefRef.current = nextHref;
    context.navigation.navigate(nextHref, { replace });
  }, [
    appliedQuery,
    category,
    connectionId,
    context.navigation,
    provider,
    scope,
    section,
    selectedGameId,
    sort,
  ]);

  // Dismiss overlay sidebar/inspector drawers on Escape when no modal dialog is active.
  useEffect(() => {
    if (layoutMode === 'wide' || (!overlaySidebarOpen && !overlayInspectorOpen) || activeDialog) {
      return;
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        closeOverlays();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [layoutMode, overlaySidebarOpen, overlayInspectorOpen, activeDialog, closeOverlays]);

  useEffect(() => {
    if (!storeApi) return;
    const disposers = [
      context.shortcuts.register('Mod+1', (event) => {
        event.preventDefault();
        storeApi.getState().setViewMode('grid');
      }),
      context.shortcuts.register('Mod+2', (event) => {
        event.preventDefault();
        storeApi.getState().setViewMode('compact');
      }),
      context.shortcuts.register('Mod+3', (event) => {
        event.preventDefault();
        storeApi.getState().setViewMode('table');
      }),
      context.shortcuts.register('Mod+B', (event) => {
        event.preventDefault();
        storeApi.getState().toggleSidebar();
      }),
      context.shortcuts.register('Mod+I', (event) => {
        event.preventDefault();
        storeApi.getState().toggleInspector();
      }),
      context.shortcuts.register('Mod+F', (event) => {
        event.preventDefault();
        const state = storeApi.getState();
        if (state.section !== 'library') {
          state.setSection('library');
        }
        setMobileSearchFocusNonce((nonce) => nonce + 1);
      }),
      context.shortcuts.register('Escape', () => {
        const state = storeApi.getState();
        if (state.activeDialog) return;
        if (
          state.layoutMode !== 'wide' &&
          (state.overlaySidebarOpen || state.overlayInspectorOpen)
        ) {
          state.closeOverlays();
          return;
        }
        if (state.query.trim().length > 0) {
          state.setQuery('');
          return;
        }
        if (state.layoutMode === 'wide' && state.inspectorOpen) {
          state.setInspectorOpen(false);
        }
      }),
    ];
    return () => {
      for (const dispose of disposers) {
        dispose();
      }
    };
  }, [context.shortcuts, storeApi]);

  const handleRefresh = () => {
    void Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['game'] }),
    ]);
  };

  const overview = overviewQuery.data;
  const rawShelfItems = shelfQuery.data;
  const shelfItems = useMemo(() => {
    const list = rawShelfItems ?? [];
    if (sort !== 'Title' || list.length <= 1) {
      return list;
    }
    const collator = new Intl.Collator(locale, { numeric: true, sensitivity: 'base' });
    return [...list].sort((a, b) => collator.compare(a.title, b.title));
  }, [locale, rawShelfItems, sort]);
  const hasLibraryGames = (overview?.scopeCounts.allCount ?? 0) > 0;
  const hasActiveFilters = Boolean(
    query.trim() || category || provider || connectionId || scope !== 'All',
  );
  const isFiltered = hasActiveFilters || hasLibraryGames;
  const isRefreshing = overviewQuery.isFetching || shelfQuery.isFetching;

  const isWide = layoutMode === 'wide';
  const isMobile = layoutMode === 'mobile';
  const isSidebarActive = isWide ? sidebarOpen : overlaySidebarOpen;
  const wideInspectorOpen = section === 'library' && inspectorOpen;
  const canManageSources = overview?.permissions.canManageSources ?? false;

  const prefersReducedMotion =
    context.reducedMotion ||
    (typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches);

  const { sidebarWidth, inspectorWidth, sidebarMaxDrag, inspectorMaxDrag } = resolveWidePanelWidths(
    containerWidth,
    preferredSidebarWidth,
    preferredInspectorWidth,
    sidebarOpen,
    wideInspectorOpen,
  );

  const instantOverlay = prefersReducedMotion || isWide;
  const sidebarOverlay = useOverlayPresence(!isWide && overlaySidebarOpen, instantOverlay);
  const inspectorOverlay = useOverlayPresence(
    !isWide && section === 'library' && overlayInspectorOpen,
    instantOverlay,
  );
  const hasOverlayPresent = sidebarOverlay.present || inspectorOverlay.present;
  const isBackdropClosing = !(
    !isWide &&
    (overlaySidebarOpen || (section === 'library' && overlayInspectorOpen))
  );

  return (
    <div
      ref={rootRef}
      className="games-workspace"
      data-layout={layoutMode}
      data-color-scheme={colorScheme}
      data-reduced-motion={context.reducedMotion ? 'true' : 'false'}
      data-resizing={activeResizeSide ? 'true' : undefined}
    >
      {hasOverlayPresent ? (
        <button
          type="button"
          className={`games-overlay-backdrop${isBackdropClosing ? ' is-closing' : ''}`}
          aria-label={t('games.common.close')}
          disabled={isBackdropClosing}
          onClick={closeOverlays}
        />
      ) : null}

      {isWide ? (
        <div
          className="games-panel-slot is-left"
          data-open={sidebarOpen ? 'true' : 'false'}
          inert={!sidebarOpen}
          style={
            {
              '--panel-slot-width': sidebarOpen ? `${sidebarWidth}px` : '0px',
              '--panel-inner-width': `${sidebarWidth}px`,
            } as CSSProperties
          }
        >
          <div className="games-panel-clip">
            <GamesSidebar overview={overview} />
          </div>
          {sidebarOpen ? (
            <PanelResizer
              side="left"
              label={t('games.workspace.resizeSidebarAria')}
              value={sidebarWidth}
              min={SIDEBAR_MIN_WIDTH}
              max={sidebarMaxDrag}
              dragging={activeResizeSide === 'left'}
              onDraggingChange={(dragging) => setActiveResizeSide(dragging ? 'left' : null)}
              onChange={setPreferredSidebarWidth}
              onReset={() => setPreferredSidebarWidth(null)}
            />
          ) : null}
        </div>
      ) : sidebarOverlay.present ? (
        <GamesSidebar
          overview={overview}
          isOverlay
          isClosing={sidebarOverlay.closing}
          onCloseOverlay={closeOverlays}
        />
      ) : null}

      <main className="games-main" aria-label={t('games.workspace.mainAria')}>
        {section === 'sources' ? (
          <>
            <section
              className={`games-toolbar${isMobile ? ' is-mobile' : ''}`}
              aria-label={t('games.sources.title')}
            >
              <div className="games-toolbar-row">
                <div className="games-toolbar-title-group">
                  <ActionButton
                    isQuiet
                    size="S"
                    aria-label={t('games.toolbar.toggleSidebarAria')}
                    aria-pressed={isSidebarActive}
                    onPress={toggleSidebar}
                  >
                    <ListBulletedIcon />
                  </ActionButton>
                  <h1 className="games-toolbar-heading">{t('games.sources.title')}</h1>
                  <Badge variant="neutral" fillStyle="subtle" size={isMobile ? 'S' : 'M'}>
                    <span className="games-tabular">{overview?.origins.length ?? 0}</span>
                  </Badge>
                </div>

                <div className={sourcesToolbarActionsStyle}>
                  <ActionButton isQuiet size="S" onPress={() => setSection('library')}>
                    <ChevronLeftIcon />
                    <Text>{t('games.toolbar.backToLibrary')}</Text>
                  </ActionButton>
                  {canManageSources && overview ? (
                    <>
                      <Button
                        variant="accent"
                        size="S"
                        isDisabled={overview.providers.length === 0}
                        onPress={() => openDialog({ type: 'connect-account' })}
                      >
                        <UserAddIcon />
                        <Text>{t('games.sources.connectButton')}</Text>
                      </Button>
                      <Button
                        variant="secondary"
                        size="S"
                        isDisabled={overview.scanners.length === 0}
                        onPress={() => openDialog({ type: 'scan-directory' })}
                      >
                        <FolderSearchIcon />
                        <Text>{t('games.sources.scanButton')}</Text>
                      </Button>
                    </>
                  ) : null}
                </div>
              </div>
            </section>

            {overviewQuery.isPending ? (
              <div className={loadingStateStyle}>
                <ProgressCircle
                  aria-label={t('games.workspace.loadingSourcesAria')}
                  isIndeterminate
                />
                <Text>{t('games.workspace.loadingSourcesText')}</Text>
              </div>
            ) : overviewQuery.isError ? (
              <div className={errorBoxStyle}>
                <InlineAlert variant="negative">
                  <Heading>{t('games.workspace.sourcesErrorHeading')}</Heading>
                  <Text>{formatGamesError(overviewQuery.error, t)}</Text>
                </InlineAlert>
                <div>
                  <Button variant="secondary" onPress={() => overviewQuery.refetch()}>
                    {t('games.common.retry')}
                  </Button>
                </div>
              </div>
            ) : (
              <div className="games-main-scroll">
                <SourcesView
                  api={api}
                  context={context}
                  overview={overviewQuery.data}
                  isRssActive={isRssActive}
                />
              </div>
            )}
          </>
        ) : (
          <>
            <ShelfToolbar
              overview={overview}
              resultCount={shelfItems.length}
              isRefreshing={isRefreshing}
              onRefresh={handleRefresh}
              searchRef={searchRef}
              mobileSearchFocusNonce={mobileSearchFocusNonce}
            />

            <div className="games-main-scroll">
              {overviewQuery.isError ? (
                <div className={errorBoxStyle}>
                  <InlineAlert variant="negative">
                    <Heading>{t('games.workspace.libraryErrorHeading')}</Heading>
                    <Text>{formatGamesError(overviewQuery.error, t)}</Text>
                  </InlineAlert>
                  <div>
                    <Button variant="secondary" onPress={handleRefresh}>
                      {t('games.common.retry')}
                    </Button>
                  </div>
                </div>
              ) : shelfQuery.isPending ? (
                <div className={loadingStateStyle}>
                  <ProgressCircle
                    aria-label={t('games.workspace.loadingGamesAria')}
                    isIndeterminate
                  />
                  <Text>{t('games.workspace.loadingGamesText')}</Text>
                </div>
              ) : shelfQuery.isError ? (
                <div className={errorBoxStyle}>
                  <InlineAlert variant="negative">
                    <Heading>{t('games.workspace.shelfErrorHeading')}</Heading>
                    <Text>{formatGamesError(shelfQuery.error, t)}</Text>
                  </InlineAlert>
                  <div>
                    <Button variant="secondary" onPress={() => shelfQuery.refetch()}>
                      {t('games.common.retry')}
                    </Button>
                  </div>
                </div>
              ) : viewMode === 'table' ? (
                <GamesTableView
                  items={shelfItems}
                  overview={overview}
                  locale={locale}
                  isFiltered={isFiltered}
                />
              ) : (
                <PosterGrid
                  items={shelfItems}
                  overview={overview}
                  isFiltered={isFiltered}
                  density={viewMode === 'compact' ? 'compact' : 'large'}
                />
              )}
            </div>
          </>
        )}
      </main>

      {isWide ? (
        <div
          className="games-panel-slot is-right"
          data-open={wideInspectorOpen ? 'true' : 'false'}
          inert={!wideInspectorOpen}
          style={
            {
              '--panel-slot-width': wideInspectorOpen ? `${inspectorWidth}px` : '0px',
              '--panel-inner-width': `${inspectorWidth}px`,
            } as CSSProperties
          }
        >
          {wideInspectorOpen ? (
            <PanelResizer
              side="right"
              label={t('games.workspace.resizeInspectorAria')}
              value={inspectorWidth}
              min={INSPECTOR_MIN_WIDTH}
              max={inspectorMaxDrag}
              dragging={activeResizeSide === 'right'}
              onDraggingChange={(dragging) => setActiveResizeSide(dragging ? 'right' : null)}
              onChange={setPreferredInspectorWidth}
              onReset={() => setPreferredInspectorWidth(null)}
            />
          ) : null}
          <div className="games-panel-clip">
            <GameInspector
              api={api}
              context={context}
              overview={overview}
              isRssActive={isRssActive}
              layoutMode={layoutMode}
            />
          </div>
        </div>
      ) : section === 'library' && inspectorOverlay.present ? (
        <GameInspector
          api={api}
          context={context}
          overview={overview}
          isRssActive={isRssActive}
          layoutMode={layoutMode}
          isClosing={inspectorOverlay.closing}
        />
      ) : null}

      <DialogContainer onDismiss={closeDialog}>
        {activeDialog?.type === 'add-game' ? (
          <AddGameDialog api={api} context={context} overview={overview} onClose={closeDialog} />
        ) : activeDialog?.type === 'connect-account' ? (
          <ConnectAccountDialog
            api={api}
            context={context}
            overview={overview}
            defaultProvider={activeDialog.defaultProvider}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'scan-directory' ? (
          <ScanDirectoryDialog
            api={api}
            context={context}
            overview={overview}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'identify-game' ? (
          <IdentifyGameDialog
            api={api}
            context={context}
            overview={overview}
            gameId={activeDialog.gameId}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'edit-metadata' ? (
          <EditMetadataDialog
            api={api}
            context={context}
            overview={overview}
            gameId={activeDialog.gameId}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'reassign-observation' ? (
          <ReassignObservationDialog
            api={api}
            context={context}
            gameId={activeDialog.gameId}
            gameTitle={activeDialog.gameTitle}
            observation={activeDialog.observation}
            onClose={closeDialog}
          />
        ) : null}
      </DialogContainer>
    </div>
  );
}
