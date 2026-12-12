import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  type InfiniteData,
  useInfiniteQuery,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query';
import { useCallback, useContext, useEffect, useMemo, useState } from 'react';
import {
  ARTICLES_PAGE_SIZE,
  buildArticleFilter,
  checkFeedAccess,
  createFeed,
  deleteFeed,
  formatApiError,
  getArticle,
  listAllFeeds,
  listArticles,
  RSS_PLUGIN_ID,
  refreshFeed,
  renameFeed,
  setArticleReadState,
  startOfLocalTodayIso,
  summarizeArticles,
} from '../api';
import { formatSourceFallbackLabel } from '../format';
import { ReaderStoreContext, useReaderStore } from '../store';
import type {
  Article,
  ArticleSourceCount,
  Feed,
  ListArticlesResponse,
  SourceEntry,
  SummarizeArticlesResponse,
} from '../types';

export function useReaderData(context: PluginMountContext) {
  const queryClient = useQueryClient();
  const store = useContext(ReaderStoreContext);
  if (!store) {
    throw new Error('ReaderStoreContext is missing.');
  }

  const scope = useReaderStore((state) => state.scope);
  const appliedSearch = useReaderStore((state) => state.appliedSearch);
  const selectedArticleName = useReaderStore((state) => state.selectedArticleName);
  const pinnedArticle = useReaderStore((state) => state.pinnedArticle);

  const [todaySinceIso, setTodaySinceIso] = useState<string>(() => startOfLocalTodayIso());

  const rssPluginActive = context.activePluginIds.includes(RSS_PLUGIN_ID);

  const summaryQuery = useQuery({
    queryKey: ['reader', 'summary'],
    queryFn: () => summarizeArticles(context.api),
  });

  const todayFilter = useMemo(
    () => buildArticleFilter({ kind: 'today' }, '', todaySinceIso),
    [todaySinceIso],
  );

  const todayCountQuery = useQuery({
    queryKey: ['reader', 'today-count', todaySinceIso],
    queryFn: () => listArticles(context.api, { pageSize: 1, filter: todayFilter }),
  });

  const rssAccessQuery = useQuery({
    queryKey: ['reader', 'rss-access'],
    queryFn: () => checkFeedAccess(context.api),
    enabled: rssPluginActive,
  });

  const rssAvailable = rssPluginActive && (rssAccessQuery.data?.available ?? true);
  const canSubscribe = Boolean(rssAvailable && rssAccessQuery.data?.canSubscribe);

  const feedsQuery = useQuery({
    queryKey: ['reader', 'feeds'],
    queryFn: () => listAllFeeds(context.api),
    enabled: rssAvailable,
  });

  const activeFilter = useMemo(
    () => buildArticleFilter(scope, appliedSearch, todaySinceIso),
    [scope, appliedSearch, todaySinceIso],
  );

  const articlesQuery = useInfiniteQuery({
    queryKey: ['reader', 'articles', activeFilter],
    initialPageParam: '',
    queryFn: ({ pageParam }) =>
      listArticles(context.api, {
        pageSize: ARTICLES_PAGE_SIZE,
        pageToken: pageParam || undefined,
        filter: activeFilter || undefined,
      }),
    getNextPageParam: (lastPage) => lastPage.nextPageToken || undefined,
  });

  const articleDetailQuery = useQuery({
    queryKey: ['reader', 'article', selectedArticleName],
    queryFn: () => {
      if (!selectedArticleName) {
        throw new Error('No article selected.');
      }
      return getArticle(context.api, selectedArticleName);
    },
    enabled: Boolean(selectedArticleName),
  });

  useEffect(() => {
    if (articleDetailQuery.data) {
      store.getState().syncPinnedArticle(articleDetailQuery.data);
    }
  }, [articleDetailQuery.data, store]);

  const countsBySource = useMemo(() => {
    const map = new Map<string, ArticleSourceCount>();
    for (const item of summaryQuery.data?.sourceCounts ?? []) {
      map.set(item.source, item);
    }
    return map;
  }, [summaryQuery.data]);

  const totals = useMemo(() => {
    let all = 0;
    let unread = 0;
    for (const item of summaryQuery.data?.sourceCounts ?? []) {
      all += item.articleCount;
      unread += item.unreadCount;
    }
    return {
      all,
      unread,
      today: todayCountQuery.data?.totalSize ?? 0,
    };
  }, [summaryQuery.data, todayCountQuery.data]);

  useEffect(() => {
    if (summaryQuery.data !== undefined) {
      context.setPageBadge(totals.unread > 0 ? totals.unread : null);
    }
  }, [context, summaryQuery.data, totals.unread]);

  const { subscribedSources, otherSources, sourceLabelMap, feedsByName } = useMemo(() => {
    const feeds = feedsQuery.data ?? [];
    const feedMap = new Map<string, Feed>();
    const labelMap = new Map<string, string>();
    const subscribed: SourceEntry[] = [];

    for (const feed of feeds) {
      feedMap.set(feed.name, feed);
      const label = feed.displayName.trim() || formatSourceFallbackLabel(feed.name, feed.uri);
      labelMap.set(feed.name, label);
      const counts = countsBySource.get(feed.name);
      subscribed.push({
        source: feed.name,
        label,
        uri: feed.uri,
        canManage: feed.canManage,
        isSubscribed: true,
        feed,
        articleCount: counts?.articleCount ?? 0,
        unreadCount: counts?.unreadCount ?? 0,
      });
    }

    const others: SourceEntry[] = [];
    for (const item of summaryQuery.data?.sourceCounts ?? []) {
      if (feedMap.has(item.source)) {
        continue;
      }
      const label = formatSourceFallbackLabel(item.source);
      labelMap.set(item.source, label);
      others.push({
        source: item.source,
        label,
        canManage: false,
        isSubscribed: false,
        articleCount: item.articleCount,
        unreadCount: item.unreadCount,
      });
    }

    return {
      subscribedSources: subscribed,
      otherSources: others,
      sourceLabelMap: labelMap,
      feedsByName: feedMap,
    };
  }, [countsBySource, feedsQuery.data, summaryQuery.data]);

  const articles = useMemo(() => {
    const seen = new Set<string>();
    const list: Article[] = [];
    for (const page of articlesQuery.data?.pages ?? []) {
      for (const item of page.articles) {
        if (!seen.has(item.name)) {
          seen.add(item.name);
          list.push(item);
        }
      }
    }
    return list;
  }, [articlesQuery.data]);

  const totalMatching = articlesQuery.data?.pages[0]?.totalSize ?? articles.length;

  const activeArticle: Article | null = useMemo(() => {
    if (!selectedArticleName) {
      return null;
    }
    if (articleDetailQuery.data?.name === selectedArticleName) {
      return articleDetailQuery.data;
    }
    if (pinnedArticle?.name === selectedArticleName) {
      return pinnedArticle;
    }
    return articles.find((item) => item.name === selectedArticleName) ?? null;
  }, [articleDetailQuery.data, articles, pinnedArticle, selectedArticleName]);

  const invalidateReaderQueries = useCallback(async () => {
    const freshToday = startOfLocalTodayIso();
    setTodaySinceIso(freshToday);
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['reader', 'summary'] }),
      queryClient.invalidateQueries({ queryKey: ['reader', 'today-count'] }),
      queryClient.invalidateQueries({ queryKey: ['reader', 'articles'] }),
      ...(rssAvailable ? [queryClient.invalidateQueries({ queryKey: ['reader', 'feeds'] })] : []),
    ]);
  }, [queryClient, rssAvailable]);

  // Listen for host SSE events scoped to this plugin so background refreshes stay live.
  useEffect(() => {
    return context.events.subscribeAll(() => {
      void queryClient.invalidateQueries({ queryKey: ['reader', 'summary'] });
      void queryClient.invalidateQueries({ queryKey: ['reader', 'today-count'] });
      void queryClient.invalidateQueries({ queryKey: ['reader', 'articles'] });
    });
  }, [context.events, queryClient]);

  const toggleReadMutation = useMutation({
    mutationFn: (input: { article: Article; nextRead: boolean }) =>
      setArticleReadState(context.api, input.article.name, input.nextRead),
    onSuccess: (updated, variables) => {
      queryClient.setQueryData(['reader', 'article', updated.name], updated);
      store.getState().syncPinnedArticle(updated);

      // Update the article's read flag in-place in all cached list queries so
      // the list indicator and title weight reflect the change immediately
      // without ripping the open article out from under the reader.
      queryClient.setQueriesData<InfiniteData<ListArticlesResponse>>(
        { queryKey: ['reader', 'articles'] },
        (existing) => {
          if (!existing) {
            return existing;
          }
          return {
            ...existing,
            pages: existing.pages.map((page) => ({
              ...page,
              articles: page.articles.map((item) =>
                item.name === updated.name ? { ...item, read: updated.read } : item,
              ),
            })),
          };
        },
      );

      // Optimistically update unread counts for instantaneous sidebar/badge feedback.
      if (variables.article.read !== updated.read) {
        const delta = updated.read ? -1 : 1;
        queryClient.setQueryData<SummarizeArticlesResponse>(['reader', 'summary'], (existing) => {
          if (!existing) {
            return existing;
          }
          return {
            sourceCounts: existing.sourceCounts.map((entry) =>
              entry.source === updated.source
                ? { ...entry, unreadCount: Math.max(0, entry.unreadCount + delta) }
                : entry,
            ),
          };
        });
      }

      void queryClient.invalidateQueries({ queryKey: ['reader', 'summary'] });
      void queryClient.invalidateQueries({ queryKey: ['reader', 'today-count'] });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: 'Failed to update read status',
        description: formatApiError(error),
      });
    },
  });

  const refreshFeedAction = useCallback(
    async (
      feedName: string,
      options?: { autoSelectFirst?: boolean; isInitialRefresh?: boolean; label?: string },
    ) => {
      const state = store.getState();
      if (state.refreshingFeeds[feedName]) {
        return;
      }
      state.setFeedRefreshing(feedName, true);
      try {
        const result = await refreshFeed(context.api, feedName);
        store.getState().setFeedError(feedName, null);
        await invalidateReaderQueries();

        if (options?.autoSelectFirst && !store.getState().selectedArticleName) {
          const firstPage = await listArticles(context.api, {
            pageSize: ARTICLES_PAGE_SIZE,
            filter: buildArticleFilter({ kind: 'source', source: feedName }, '', todaySinceIso),
          });
          if (firstPage.articles.length > 0) {
            store.getState().selectArticle(firstPage.articles[0], { openDetail: false });
          }
        }

        const title = options?.label || feedsByName.get(feedName)?.displayName || 'Feed';
        const entriesText =
          result.processedArticleCount === 1
            ? '1 entry processed.'
            : `${result.processedArticleCount} entries processed.`;
        context.notify({
          tone: 'positive',
          title: options?.isInitialRefresh ? `Added ${title}` : `Refreshed ${title}`,
          description: entriesText,
        });
      } catch (error) {
        const message = formatApiError(error, 'Could not fetch feed entries.');
        store.getState().setFeedError(feedName, message);
        context.notify({
          tone: options?.isInitialRefresh ? 'notice' : 'negative',
          title: options?.isInitialRefresh
            ? 'Feed added, initial refresh failed'
            : 'Feed refresh failed',
          description: message,
        });
      } finally {
        store.getState().setFeedRefreshing(feedName, false);
      }
    },
    [context, feedsByName, invalidateReaderQueries, store, todaySinceIso],
  );

  const addFeedMutation = useMutation({
    mutationFn: (input: { uri: string; displayName: string; requestId: string }) =>
      createFeed(context.api, input),
    onSuccess: (created) => {
      queryClient.setQueryData<Feed[]>(['reader', 'feeds'], (existing) => {
        if (!existing) {
          return [created];
        }
        if (existing.some((item) => item.name === created.name)) {
          return existing;
        }
        return [...existing, created];
      });
      void queryClient.invalidateQueries({ queryKey: ['reader', 'feeds'] });

      const state = store.getState();
      state.setDialog(null);
      state.setScope({ kind: 'source', source: created.name });

      // Trigger initial refresh immediately; if it fails, the subscription stays
      // visible in the sidebar with an inline error and one-click Retry.
      void refreshFeedAction(created.name, {
        autoSelectFirst: true,
        isInitialRefresh: true,
        label: created.displayName || created.uri,
      });
    },
  });

  const renameFeedMutation = useMutation({
    mutationFn: (input: { feed: Feed; displayName: string }) =>
      renameFeed(context.api, input.feed.name, input.displayName),
    onSuccess: (updated) => {
      queryClient.setQueryData<Feed[]>(['reader', 'feeds'], (existing) =>
        (existing ?? []).map((item) => (item.name === updated.name ? updated : item)),
      );
      void queryClient.invalidateQueries({ queryKey: ['reader', 'feeds'] });
      store.getState().setDialog(null);
      context.notify({
        tone: 'positive',
        title: 'Subscription renamed',
        description: updated.displayName || updated.uri,
      });
    },
  });

  const deleteFeedMutation = useMutation({
    mutationFn: (feed: Feed) => deleteFeed(context.api, feed.name),
    onSuccess: (_data, feed) => {
      const state = store.getState();
      state.setFeedError(feed.name, null);
      state.setFeedRefreshing(feed.name, false);
      state.setDialog(null);

      queryClient.setQueryData<Feed[]>(['reader', 'feeds'], (existing) =>
        (existing ?? []).filter((item) => item.name !== feed.name),
      );
      void queryClient.invalidateQueries({ queryKey: ['reader', 'feeds'] });
      void queryClient.invalidateQueries({ queryKey: ['reader', 'summary'] });

      const retainedCount = countsBySource.get(feed.name)?.articleCount ?? 0;
      if (
        state.scope.kind === 'source' &&
        state.scope.source === feed.name &&
        retainedCount === 0
      ) {
        state.setScope({ kind: 'all' });
      }

      context.notify({
        tone: 'info',
        title: `Unsubscribed from ${feed.displayName || feed.uri}`,
        description: 'Collected articles remain readable in Reader.',
      });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: 'Failed to unsubscribe',
        description: formatApiError(error),
      });
    },
  });

  return {
    rssPluginActive,
    rssAvailable,
    canSubscribe,
    summaryQuery,
    feedsQuery,
    articlesQuery,
    articleDetailQuery,
    totals,
    subscribedSources,
    otherSources,
    sourceLabelMap,
    feedsByName,
    articles,
    totalMatching,
    activeArticle,
    invalidateReaderQueries,
    toggleReadMutation,
    refreshFeedAction,
    addFeedMutation,
    renameFeedMutation,
    deleteFeedMutation,
  };
}
