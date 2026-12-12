import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import { Provider, type TextFieldRef } from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import {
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
import { ReaderStoreContext, useReaderStore } from '../store';
import type { Article, Feed, LayoutMode } from '../types';
import { ArticleDetailPane } from './ArticleDetailPane';
import { ArticleStreamPane } from './ArticleStreamPane';
import { FeedDialogs } from './FeedDialogs';
import { SourcesPane } from './SourcesPane';

const WIDE_MIN_WIDTH = 980;
const MEDIUM_MIN_WIDTH = 720;

function computeLayoutMode(width: number): LayoutMode {
  if (width >= WIDE_MIN_WIDTH) {
    return 'wide';
  }
  if (width >= MEDIUM_MIN_WIDTH) {
    return 'medium';
  }
  return 'narrow';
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
  const selectedArticleName = useReaderStore((state) => state.selectedArticleName);
  const narrowPane = useReaderStore((state) => state.narrowPane);
  const sourcesDrawerOpen = useReaderStore((state) => state.sourcesDrawerOpen);
  const sidebarCollapsedByUser = useReaderStore((state) => state.sidebarCollapsedByUser);
  const dialog = useReaderStore((state) => state.dialog);

  const setNarrowPane = useReaderStore((state) => state.setNarrowPane);
  const setSourcesDrawerOpen = useReaderStore((state) => state.setSourcesDrawerOpen);
  const toggleSourcesDrawer = useReaderStore((state) => state.toggleSourcesDrawer);
  const toggleWideSidebar = useReaderStore((state) => state.toggleWideSidebar);
  const setDialog = useReaderStore((state) => state.setDialog);

  const deskRef = useRef<HTMLDivElement | null>(null);
  const searchFieldRef = useRef<TextFieldRef<HTMLInputElement> | null>(null);
  const listContainerRef = useRef<HTMLDivElement | null>(null);
  const savedListScrollTopRef = useRef<number>(0);

  const [layoutMode, setLayoutMode] = useState<LayoutMode>(() =>
    computeLayoutMode(window.innerWidth),
  );

  // Measure the actual plugin mount container width so breakpoints track the
  // available reading desk space even when the Host sidebar collapses or expands.
  useEffect(() => {
    const element = deskRef.current;
    if (!element) {
      return;
    }
    const updateWidth = (width: number) => {
      if (width > 0) {
        setLayoutMode(computeLayoutMode(width));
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

  // Automatically close transient drawer when entering wide mode.
  useEffect(() => {
    if (layoutMode === 'wide' && sourcesDrawerOpen) {
      setSourcesDrawerOpen(false);
    }
  }, [layoutMode, setSourcesDrawerOpen, sourcesDrawerOpen]);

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
      state.setNarrowPane('list');
    }
  }, [layoutMode, store]);

  // Register keyboard shortcuts exclusively through the Host's plugin shortcut registry.
  const latestHandlersRef = useRef({
    toggleRead: () => {},
    nextArticle: () => {},
    prevArticle: () => {},
    focusSearch: () => {},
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

  const handleToggleSources = useCallback(() => {
    if (layoutMode === 'wide') {
      toggleWideSidebar();
    } else {
      toggleSourcesDrawer();
    }
  }, [layoutMode, toggleSourcesDrawer, toggleWideSidebar]);

  const showWideSidebar = layoutMode === 'wide' && !sidebarCollapsedByUser;
  const showDrawer = layoutMode !== 'wide' && sourcesDrawerOpen;
  const showStreamPane = layoutMode !== 'narrow' || narrowPane === 'list';
  const showDetailPane = layoutMode !== 'narrow' || narrowPane === 'detail';

  const sourcesElement = (
    <SourcesPane
      totals={data.totals}
      rssAvailable={data.rssAvailable}
      canSubscribe={data.canSubscribe}
      isLoadingFeeds={data.feedsQuery.isLoading}
      subscribedSources={data.subscribedSources}
      otherSources={data.otherSources}
      isDrawer={showDrawer}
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
        data-reduced-motion={context.reducedMotion || undefined}
      >
        {showWideSidebar ? <div className="lth-reader-sources-col">{sourcesElement}</div> : null}

        <div className="lth-reader-stream-col" data-hidden={!showStreamPane || undefined}>
          <ArticleStreamPane
            layoutMode={layoutMode}
            locale={locale}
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
        </div>

        <div className="lth-reader-detail-col" data-hidden={!showDetailPane || undefined}>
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
            onBack={() => setNarrowPane('list')}
            onToggleRead={handleToggleRead}
            onRetry={() => void data.articleDetailQuery.refetch()}
          />
        </div>

        {showDrawer ? (
          <div className="lth-reader-drawer-layer" role="presentation">
            <button
              type="button"
              className="lth-reader-drawer-backdrop"
              aria-label={t('reader.sources.closeAria')}
              onClick={() => setSourcesDrawerOpen(false)}
            />
            <div className="lth-reader-drawer-panel">{sourcesElement}</div>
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
