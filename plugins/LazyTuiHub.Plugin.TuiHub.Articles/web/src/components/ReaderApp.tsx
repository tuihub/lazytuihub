import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import { Provider, type TextFieldRef } from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import {
  type CSSProperties,
  type KeyboardEvent as ReactKeyboardEvent,
  type PointerEvent as ReactPointerEvent,
  useCallback,
  useContext,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  useSyncExternalStore,
} from 'react';
import { formatSourceFallbackLabel } from '../format';
import { useReaderData } from '../hooks/useReaderData';
import { ReaderIntlProvider, resolveReaderLocale, useReaderI18n } from '../i18n';
import { buildReaderHref, normalizeSubHref, parseReaderLocation } from '../routing';
import {
  ReaderStoreContext,
  resolveReaderPaneWidths,
  SOURCES_MIN_WIDTH,
  STREAM_MIN_WIDTH,
  useReaderStore,
} from '../store';
import type { Article, Feed, LayoutMode } from '../types';
import { ArticleDetailPane } from './ArticleDetailPane';
import { ArticleStreamPane } from './ArticleStreamPane';
import { FeedDialogs } from './FeedDialogs';
import { SourcesPane } from './SourcesPane';

const WIDE_MIN_WIDTH = 1020;
const MEDIUM_MIN_WIDTH = 680;
const OVERLAY_EXIT_MS = 200;

function computeLayoutMode(width: number): LayoutMode {
  if (width >= WIDE_MIN_WIDTH) {
    return 'wide';
  }
  if (width >= MEDIUM_MIN_WIDTH) {
    return 'medium';
  }
  return 'narrow';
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
    const sign = document.dir === 'rtl' ? -1 : 1;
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
    const sign = document.dir === 'rtl' ? -1 : 1;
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
      className="lth-reader-resizer"
      data-dragging={dragging ? 'true' : undefined}
      onPointerDown={handlePointerDown}
      onDoubleClick={onReset}
      onKeyDown={handleKeyDown}
    />
  );
}

const providerStyles = style({
  display: 'flex',
  flexDirection: 'column',
  width: 'full',
  height: 'full',
  minHeight: 0,
  overflow: 'hidden',
});

function ReaderWorkspace({
  context,
  colorScheme,
}: {
  context: PluginMountContext;
  colorScheme: ColorScheme;
}) {
  const { locale, t } = useReaderI18n();
  const store = useContext(ReaderStoreContext);
  if (!store) {
    throw new Error('ReaderStoreContext is missing.');
  }

  const scope = useReaderStore((state) => state.scope);
  const appliedSearch = useReaderStore((state) => state.appliedSearch);
  const selectedArticleName = useReaderStore((state) => state.selectedArticleName);
  const narrowPane = useReaderStore((state) => state.narrowPane);
  const sourcesDrawerOpen = useReaderStore((state) => state.sourcesDrawerOpen);
  const sidebarOpen = useReaderStore((state) => state.sidebarOpen);
  const preferredSourcesWidth = useReaderStore((state) => state.preferredSourcesWidth);
  const preferredStreamWidth = useReaderStore((state) => state.preferredStreamWidth);
  const dialog = useReaderStore((state) => state.dialog);

  const setSourcesDrawerOpen = useReaderStore((state) => state.setSourcesDrawerOpen);
  const toggleSourcesDrawer = useReaderStore((state) => state.toggleSourcesDrawer);
  const toggleWideSidebar = useReaderStore((state) => state.toggleWideSidebar);
  const setPreferredSourcesWidth = useReaderStore((state) => state.setPreferredSourcesWidth);
  const setPreferredStreamWidth = useReaderStore((state) => state.setPreferredStreamWidth);
  const setDialog = useReaderStore((state) => state.setDialog);

  const deskRef = useRef<HTMLDivElement | null>(null);
  const searchFieldRef = useRef<TextFieldRef<HTMLInputElement> | null>(null);
  const listContainerRef = useRef<HTMLDivElement | null>(null);
  const savedListScrollTopRef = useRef<number>(0);
  const lastSyncedHrefRef = useRef<string | null>(null);
  const mountedOnceRef = useRef(false);

  const [containerWidth, setContainerWidth] = useState<number>(() =>
    Math.max(320, Math.round(window.innerWidth)),
  );
  const [layoutMode, setLayoutMode] = useState<LayoutMode>(() =>
    computeLayoutMode(window.innerWidth),
  );
  const [activeResizePane, setActiveResizePane] = useState<'sources' | 'stream' | null>(null);

  // Measure the actual plugin mount container width so breakpoints and pane
  // width budgets track the available reading desk space live.
  useEffect(() => {
    const element = deskRef.current;
    if (!element) {
      return;
    }
    const updateWidth = (width: number) => {
      if (width > 0) {
        const rounded = Math.round(width);
        setContainerWidth(rounded);
        setLayoutMode(computeLayoutMode(rounded));
      }
    };
    updateWidth(element.getBoundingClientRect().width);
    if (typeof ResizeObserver === 'undefined') {
      return;
    }
    const observer = new ResizeObserver((entries) => {
      for (const entry of entries) {
        updateWidth(entry.contentRect.width);
      }
    });
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  // Automatically close transient drawer when entering wide mode and clear active drag on narrow.
  useEffect(() => {
    if (layoutMode === 'wide' && sourcesDrawerOpen) {
      setSourcesDrawerOpen(false);
    }
    if (layoutMode === 'narrow') {
      setActiveResizePane(null);
    }
  }, [layoutMode, setSourcesDrawerOpen, sourcesDrawerOpen]);

  // Dismiss overlay sources drawer on Escape when no modal dialog is open.
  useEffect(() => {
    if (layoutMode === 'wide' || !sourcesDrawerOpen || dialog) {
      return;
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        setSourcesDrawerOpen(false);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [layoutMode, sourcesDrawerOpen, dialog, setSourcesDrawerOpen]);

  // Preserve list scroll position when pushing into detail and returning on narrow viewports.
  useEffect(() => {
    const listEl = listContainerRef.current;
    if (!listEl) {
      return;
    }
    const handleScroll = () => {
      if (layoutMode !== 'narrow' || narrowPane === 'list') {
        savedListScrollTopRef.current = listEl.scrollTop;
      }
    };
    listEl.addEventListener('scroll', handleScroll, { passive: true });
    return () => listEl.removeEventListener('scroll', handleScroll);
  }, [layoutMode, narrowPane]);

  useLayoutEffect(() => {
    if (layoutMode === 'narrow' && narrowPane === 'list' && listContainerRef.current) {
      listContainerRef.current.scrollTop = savedListScrollTopRef.current;
    }
  }, [layoutMode, narrowPane]);

  const data = useReaderData(context);

  // Direction 1: Sync external URL (initial mount, popstate Back/Forward, Global Search, 2A sidebar reset) -> Store.
  useEffect(() => {
    const syncFromUrl = () => {
      const actualHref = normalizeSubHref(context.navigation.path, context.navigation.searchParams);
      if (actualHref === lastSyncedHrefRef.current) {
        return;
      }

      const parsed = parseReaderLocation(context.navigation.path, context.navigation.searchParams);
      const isInitialMount = !mountedOnceRef.current;
      mountedOnceRef.current = true;

      if (parsed.bareRoot) {
        const targetScope = isInitialMount ? store.getState().scope : ({ kind: 'unread' } as const);
        store.getState().applyRouteState({
          scope: targetScope,
          selectedArticleName: null,
          query: '',
        });
        const canonical = buildReaderHref(targetScope, null, '');
        lastSyncedHrefRef.current = canonical;
        context.navigation.navigate(canonical, { replace: true });
        return;
      }

      store.getState().applyRouteState({
        scope: parsed.scope,
        selectedArticleName: parsed.selectedArticleName,
        query: parsed.query,
      });
      const canonical = buildReaderHref(parsed.scope, parsed.selectedArticleName, parsed.query);
      lastSyncedHrefRef.current = canonical;
      if (parsed.needsReplace || canonical !== actualHref) {
        context.navigation.navigate(canonical, { replace: true });
      }
    };
    syncFromUrl();
    return context.navigation.subscribe(syncFromUrl);
  }, [context.navigation, store]);

  // Direction 2: Sync user-initiated Store navigation -> URL (1B: scope & article push, ?q= replace).
  useEffect(() => {
    if (!mountedOnceRef.current) {
      return;
    }
    const nextHref = buildReaderHref(scope, selectedArticleName, appliedSearch);
    if (nextHref === lastSyncedHrefRef.current) {
      return;
    }
    const replace = store.getState().lastNavKind === 'replace';
    lastSyncedHrefRef.current = nextHref;
    context.navigation.navigate(nextHref, { replace });
  }, [appliedSearch, context.navigation, scope, selectedArticleName, store]);

  const selectedFeed =
    scope.kind === 'source' ? (data.feedsByName.get(scope.source) ?? null) : null;

  const scopeTitle = (() => {
    switch (scope.kind) {
      case 'unread':
        return t('reader.scope.unread');
      case 'today':
        return t('reader.scope.today');
      case 'all':
        return t('reader.scope.all');
      case 'source':
        return (
          data.sourceLabelMap.get(scope.source) ??
          formatSourceFallbackLabel(scope.source, t, selectedFeed?.uri)
        );
    }
  })();

  const handleToggleRead = useCallback(
    (article: Article) => {
      if (!article.canChangeReadState || data.toggleReadMutation.isPending) {
        return;
      }
      data.toggleReadMutation.mutate({ article, nextRead: !article.read });
    },
    [data.toggleReadMutation],
  );

  const handleStepArticle = useCallback(
    (delta: 1 | -1) => {
      const list = data.articles;
      if (list.length === 0) {
        return;
      }
      const currentName = store.getState().selectedArticleName;
      const currentIndex = currentName ? list.findIndex((item) => item.name === currentName) : -1;
      let nextIndex: number;
      if (currentIndex < 0) {
        nextIndex = delta > 0 ? 0 : list.length - 1;
      } else {
        nextIndex = Math.max(0, Math.min(list.length - 1, currentIndex + delta));
      }
      const target = list[nextIndex];
      if (!target) {
        return;
      }
      const currentPane = store.getState().narrowPane;
      store.getState().selectArticle(target, {
        openDetail: layoutMode !== 'narrow' || currentPane === 'detail',
      });
    },
    [data.articles, layoutMode, store],
  );

  const handleFocusSearch = useCallback(() => {
    if (layoutMode === 'narrow' && store.getState().narrowPane === 'detail') {
      store.getState().setNarrowPane('list');
      window.requestAnimationFrame(() => {
        searchFieldRef.current?.focus();
        searchFieldRef.current?.select();
      });
      return;
    }
    searchFieldRef.current?.focus();
    searchFieldRef.current?.select();
  }, [layoutMode, store]);

  const handleEscapeShortcut = useCallback(() => {
    const state = store.getState();
    if (state.dialog) {
      return;
    }
    if (state.sourcesDrawerOpen) {
      state.setSourcesDrawerOpen(false);
      return;
    }
    if (state.searchInput.length > 0 || state.appliedSearch.length > 0) {
      state.clearSearch();
      listContainerRef.current?.focus();
      return;
    }
    if (layoutMode === 'narrow' && state.narrowPane === 'detail') {
      state.selectArticle(null);
    }
  }, [layoutMode, store]);

  const handleToggleSources = useCallback(() => {
    if (layoutMode === 'wide') {
      toggleWideSidebar();
    } else {
      toggleSourcesDrawer();
    }
  }, [layoutMode, toggleSourcesDrawer, toggleWideSidebar]);

  // Register keyboard shortcuts exclusively through the Host's plugin shortcut registry.
  const latestHandlersRef = useRef({
    toggleRead: () => {},
    nextArticle: () => {},
    prevArticle: () => {},
    focusSearch: () => {},
    toggleSources: () => {},
    escape: () => {},
  });

  latestHandlersRef.current = {
    toggleRead: () => {
      if (data.activeArticle) {
        handleToggleRead(data.activeArticle);
      }
    },
    nextArticle: () => handleStepArticle(1),
    prevArticle: () => handleStepArticle(-1),
    focusSearch: handleFocusSearch,
    toggleSources: handleToggleSources,
    escape: handleEscapeShortcut,
  };

  useEffect(() => {
    const disposers = [
      context.shortcuts.register('M', (event) => {
        event.preventDefault();
        latestHandlersRef.current.toggleRead();
      }),
      context.shortcuts.register('ArrowDown', (event) => {
        event.preventDefault();
        latestHandlersRef.current.nextArticle();
      }),
      context.shortcuts.register('j', (event) => {
        event.preventDefault();
        latestHandlersRef.current.nextArticle();
      }),
      context.shortcuts.register('ArrowUp', (event) => {
        event.preventDefault();
        latestHandlersRef.current.prevArticle();
      }),
      context.shortcuts.register('k', (event) => {
        event.preventDefault();
        latestHandlersRef.current.prevArticle();
      }),
      context.shortcuts.register('Mod+B', (event) => {
        event.preventDefault();
        latestHandlersRef.current.toggleSources();
      }),
      context.shortcuts.register('Mod+F', (event) => {
        event.preventDefault();
        latestHandlersRef.current.focusSearch();
      }),
      context.shortcuts.register('Escape', () => {
        latestHandlersRef.current.escape();
      }),
    ];
    return () => {
      for (const dispose of disposers) {
        dispose();
      }
    };
  }, [context.shortcuts]);

  const handleCopyFeedUrl = useCallback(
    async (feed: Feed) => {
      try {
        await navigator.clipboard.writeText(feed.uri);
        context.notify({
          tone: 'positive',
          title: t('reader.toast.copySuccessTitle'),
          description: feed.uri,
        });
      } catch {
        context.notify({
          tone: 'notice',
          title: t('reader.toast.copyFailedTitle'),
          description: feed.uri,
        });
      }
    },
    [context, t],
  );

  const handleRefreshCurrent = useCallback(() => {
    if (scope.kind === 'source' && selectedFeed?.canManage) {
      void data.refreshFeedAction(selectedFeed.name);
      return;
    }
    void data.invalidateReaderQueries();
  }, [data, scope.kind, selectedFeed]);

  const isWide = layoutMode === 'wide';
  const isNarrow = layoutMode === 'narrow';
  const isSourcesActive = isWide ? sidebarOpen : sourcesDrawerOpen;

  const prefersReducedMotion =
    context.reducedMotion ||
    (typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches);

  const { sourcesWidth, streamWidth, sourcesMaxDrag, streamMaxDrag } = resolveReaderPaneWidths(
    containerWidth,
    layoutMode,
    preferredSourcesWidth,
    preferredStreamWidth,
    sidebarOpen,
  );

  const instantOverlay = prefersReducedMotion || isWide;
  const sourcesOverlay = useOverlayPresence(!isWide && sourcesDrawerOpen, instantOverlay);

  const renderSourcesPane = (isDrawer: boolean) => (
    <SourcesPane
      totals={data.totals}
      rssAvailable={data.rssAvailable}
      canSubscribe={data.canSubscribe}
      isLoadingFeeds={data.feedsQuery.isLoading}
      subscribedSources={data.subscribedSources}
      otherSources={data.otherSources}
      isDrawer={isDrawer}
      onCloseDrawer={() => setSourcesDrawerOpen(false)}
      onRefreshFeed={(feedName) => void data.refreshFeedAction(feedName)}
      onCopyFeedUrl={(feed) => void handleCopyFeedUrl(feed)}
    />
  );

  return (
    <>
      <div
        ref={deskRef}
        className="lth-reader-desk"
        data-layout={layoutMode}
        data-color-scheme={colorScheme}
        data-reduced-motion={context.reducedMotion ? 'true' : 'false'}
        data-resizing={activeResizePane ? 'true' : undefined}
      >
        {isWide ? (
          <div
            className="lth-reader-sources-slot"
            data-open={sidebarOpen ? 'true' : 'false'}
            inert={!sidebarOpen}
            style={
              {
                '--panel-slot-width': sidebarOpen ? `${sourcesWidth}px` : '0px',
                '--panel-inner-width': `${sourcesWidth}px`,
              } as CSSProperties
            }
          >
            <div className="lth-reader-panel-clip">{renderSourcesPane(false)}</div>
            {sidebarOpen ? (
              <PanelResizer
                label={t('reader.workspace.resizeSourcesAria')}
                value={sourcesWidth}
                min={SOURCES_MIN_WIDTH}
                max={sourcesMaxDrag}
                dragging={activeResizePane === 'sources'}
                onDraggingChange={(dragging) => setActiveResizePane(dragging ? 'sources' : null)}
                onChange={setPreferredSourcesWidth}
                onReset={() => setPreferredSourcesWidth(null)}
              />
            ) : null}
          </div>
        ) : null}

        <div
          className="lth-reader-stream-col"
          inert={isNarrow && narrowPane !== 'list'}
          data-narrow-pushed={isNarrow && narrowPane === 'detail' ? 'true' : undefined}
          style={
            !isNarrow ? ({ '--stream-col-width': `${streamWidth}px` } as CSSProperties) : undefined
          }
        >
          <ArticleStreamPane
            layoutMode={layoutMode}
            locale={locale}
            isSourcesActive={isSourcesActive}
            scopeTitle={scopeTitle}
            articles={data.articles}
            totalMatching={data.totalMatching}
            totalLibraryCount={data.totals.all}
            subscribedFeedCount={data.subscribedSources.length}
            rssAvailable={data.rssAvailable}
            canSubscribe={data.canSubscribe}
            selectedFeed={selectedFeed}
            sourceLabelMap={data.sourceLabelMap}
            isLoading={data.articlesQuery.isLoading}
            isFetching={data.articlesQuery.isFetching}
            isError={data.articlesQuery.isError}
            error={data.articlesQuery.error}
            hasNextPage={Boolean(data.articlesQuery.hasNextPage)}
            isFetchingNextPage={data.articlesQuery.isFetchingNextPage}
            isFetchNextPageError={data.articlesQuery.isFetchNextPageError}
            searchFieldRef={searchFieldRef}
            listContainerRef={listContainerRef}
            onToggleSources={handleToggleSources}
            onRefreshCurrent={handleRefreshCurrent}
            onRetryFeed={(feedName) => void data.refreshFeedAction(feedName)}
            onRetryList={() => void data.articlesQuery.refetch()}
            onLoadMore={() => {
              if (data.articlesQuery.hasNextPage && !data.articlesQuery.isFetchingNextPage) {
                void data.articlesQuery.fetchNextPage();
              }
            }}
          />
          {!isNarrow ? (
            <PanelResizer
              label={t('reader.workspace.resizeStreamAria')}
              value={streamWidth}
              min={STREAM_MIN_WIDTH}
              max={streamMaxDrag}
              dragging={activeResizePane === 'stream'}
              onDraggingChange={(dragging) => setActiveResizePane(dragging ? 'stream' : null)}
              onChange={setPreferredStreamWidth}
              onReset={() => setPreferredStreamWidth(null)}
            />
          ) : null}
        </div>

        <div
          className="lth-reader-detail-col"
          inert={isNarrow && narrowPane !== 'detail'}
          data-narrow-active={isNarrow ? (narrowPane === 'detail' ? 'true' : 'false') : undefined}
        >
          <ArticleDetailPane
            layoutMode={layoutMode}
            locale={locale}
            selectedArticleName={selectedArticleName}
            article={data.activeArticle}
            sourceLabelMap={data.sourceLabelMap}
            isLoading={data.articleDetailQuery.isFetching}
            isError={data.articleDetailQuery.isError}
            error={data.articleDetailQuery.error}
            isTogglingRead={data.toggleReadMutation.isPending}
            onBack={() => store.getState().selectArticle(null)}
            onToggleRead={handleToggleRead}
            onRetry={() => void data.articleDetailQuery.refetch()}
          />
        </div>

        {sourcesOverlay.present ? (
          <div className="lth-reader-drawer-layer" role="presentation">
            <button
              type="button"
              className={`lth-reader-drawer-backdrop${sourcesOverlay.closing ? ' is-closing' : ''}`}
              aria-label={t('reader.sources.closeAria')}
              disabled={sourcesOverlay.closing}
              onClick={() => setSourcesDrawerOpen(false)}
            />
            <div
              className={`lth-reader-drawer-panel${sourcesOverlay.closing ? ' is-closing' : ''}`}
              inert={sourcesOverlay.closing || undefined}
            >
              {renderSourcesPane(true)}
            </div>
          </div>
        ) : null}
      </div>

      <FeedDialogs
        dialog={dialog}
        isAdding={data.addFeedMutation.isPending}
        isRenaming={data.renameFeedMutation.isPending}
        isDeleting={data.deleteFeedMutation.isPending}
        onDismiss={() => setDialog(null)}
        onAddFeed={(input) => data.addFeedMutation.mutateAsync(input)}
        onRenameFeed={(input) => data.renameFeedMutation.mutateAsync(input)}
        onDeleteFeed={(feed) => data.deleteFeedMutation.mutateAsync(feed)}
      />
    </>
  );
}

export function ReaderApp({ context }: { context: PluginMountContext }) {
  const colorScheme = useSyncExternalStore(
    context.theme.subscribe,
    context.theme.get,
    context.theme.get,
  );
  const rawLocale = useSyncExternalStore(
    context.locale.subscribe,
    context.locale.get,
    context.locale.get,
  );
  const resolvedLocale = resolveReaderLocale(rawLocale);

  return (
    <Provider
      colorScheme={colorScheme}
      locale={resolvedLocale}
      elementType="div"
      background="base"
      styles={providerStyles}
    >
      <ReaderIntlProvider locale={resolvedLocale}>
        <ReaderWorkspace context={context} colorScheme={colorScheme} />
      </ReaderIntlProvider>
    </Provider>
  );
}
