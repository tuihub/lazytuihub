import {
  ActionButton,
  Button,
  Content,
  Heading,
  InlineAlert,
  ProgressCircle,
  SearchField,
  Text,
  type TextFieldRef,
} from '@react-spectrum/s2';
import Add from '@react-spectrum/s2/icons/Add';
import MenuHamburger from '@react-spectrum/s2/icons/MenuHamburger';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { type RefObject, useEffect, useMemo, useRef } from 'react';
import { formatFullDateTime, formatRelativeTime, formatSourceFallbackLabel } from '../format';
import { formatReaderError, useReaderI18n } from '../i18n';
import { extractPlainExcerpt } from '../sanitize';
import { useReaderStore } from '../store';
import type { Article, Feed, LayoutMode, ReaderScope } from '../types';

interface ArticleStreamPaneProps {
  layoutMode: LayoutMode;
  locale: string;
  scopeTitle: string;
  articles: Article[];
  totalMatching: number;
  totalLibraryCount: number;
  subscribedFeedCount: number;
  rssAvailable: boolean;
  canSubscribe: boolean;
  selectedFeed: Feed | null;
  sourceLabelMap: Map<string, string>;
  isLoading: boolean;
  isFetching: boolean;
  isError: boolean;
  error: unknown;
  hasNextPage: boolean;
  isFetchingNextPage: boolean;
  isFetchNextPageError: boolean;
  searchFieldRef: RefObject<TextFieldRef<HTMLInputElement> | null>;
  listContainerRef: RefObject<HTMLDivElement | null>;
  onToggleSources: () => void;
  onRefreshCurrent: () => void;
  onRetryFeed: (feedName: string) => void;
  onRetryList: () => void;
  onLoadMore: () => void;
}

const paneRoot = style({
  display: 'flex',
  flexDirection: 'column',
  height: 'full',
  minHeight: 0,
  backgroundColor: 'base',
  borderEndWidth: 1,
  borderEndColor: 'gray-200',
  borderStyle: 'solid',
  borderTopWidth: 0,
  borderBottomWidth: 0,
  borderStartWidth: 0,
});

const narrowPaneRoot = style({
  display: 'flex',
  flexDirection: 'column',
  height: 'full',
  minHeight: 0,
  backgroundColor: 'base',
});

const headerBar = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 8,
  height: 52,
  paddingX: 12,
  flexShrink: 0,
  borderBottomWidth: 1,
  borderBottomColor: 'gray-200',
  borderStyle: 'solid',
  borderTopWidth: 0,
  borderStartWidth: 0,
  borderEndWidth: 0,
});

const headerLeft = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  minWidth: 0,
  flexGrow: 1,
});

const headerTitle = style({
  font: 'title-sm',
  color: 'heading',
  margin: 0,
  overflow: 'hidden',
  textOverflow: 'ellipsis',
  whiteSpace: 'nowrap',
});

const headerCount = style({
  font: 'detail-sm',
  color: 'neutral-subdued',
  flexShrink: 0,
});

const searchBarWrap = style({
  paddingX: 12,
  paddingY: 8,
  flexShrink: 0,
  borderBottomWidth: 1,
  borderBottomColor: 'gray-200',
  borderStyle: 'solid',
  borderTopWidth: 0,
  borderStartWidth: 0,
  borderEndWidth: 0,
});

const fullWidthSearch = style({
  width: 'full',
});

const listScroll = style({
  flexGrow: 1,
  minHeight: 0,
  overflowY: 'auto',
});

const centeredState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  textAlign: 'center',
  gap: 12,
  paddingX: 24,
  paddingY: 48,
});

const emptyHeading = style({
  font: 'title-sm',
  color: 'heading',
  margin: 0,
});

const emptyBody = style({
  font: 'body-sm',
  color: 'neutral-subdued',
  margin: 0,
  maxWidth: '[280px]',
});

const alertPad = style({
  padding: 12,
});

const footerWrap = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  gap: 8,
  paddingX: 16,
  paddingY: 16,
});

const footerCaption = style({
  font: 'body-xs',
  color: 'neutral-subdued',
});

interface ArticleRowProps {
  article: Article;
  sourceLabel: string;
  locale: string;
  isSelected: boolean;
  onSelect: (article: Article) => void;
}

function ArticleStreamRow({ article, sourceLabel, locale, isSelected, onSelect }: ArticleRowProps) {
  const { t } = useReaderI18n();
  const excerpt = useMemo(() => extractPlainExcerpt(article.content, 200), [article.content]);
  const relativeTime = formatRelativeTime(article.publishTime, locale, t('reader.time.justNow'));
  const fullTime = formatFullDateTime(article.publishTime, locale, t('reader.time.undated'));
  const title = article.title.trim() || t('reader.detail.untitled');

  return (
    <button
      type="button"
      className="lth-reader-article-row"
      data-selected={isSelected || undefined}
      data-read={article.read || undefined}
      data-article-name={article.name}
      aria-current={isSelected ? 'true' : undefined}
      onClick={() => onSelect(article)}
    >
      <div className="lth-reader-article-meta">
        <span className="lth-reader-article-source">
          {!article.read ? (
            <span className="lth-reader-unread-dot" aria-hidden="true" />
          ) : (
            <span className="lth-reader-unread-spacer" aria-hidden="true" />
          )}
          <span className="lth-reader-article-source-text">{sourceLabel}</span>
        </span>
        {relativeTime ? (
          <time
            className="lth-reader-article-time lth-reader-tabular"
            dateTime={article.publishTime}
            title={fullTime}
          >
            {relativeTime}
          </time>
        ) : null}
      </div>
      <div className="lth-reader-article-title">{title}</div>
      {excerpt ? <div className="lth-reader-article-excerpt">{excerpt}</div> : null}
    </button>
  );
}

export function ArticleStreamPane({
  layoutMode,
  locale,
  scopeTitle,
  articles,
  totalMatching,
  totalLibraryCount,
  subscribedFeedCount,
  rssAvailable,
  canSubscribe,
  selectedFeed,
  sourceLabelMap,
  isLoading,
  isFetching,
  isError,
  error,
  hasNextPage,
  isFetchingNextPage,
  isFetchNextPageError,
  searchFieldRef,
  listContainerRef,
  onToggleSources,
  onRefreshCurrent,
  onRetryFeed,
  onRetryList,
  onLoadMore,
}: ArticleStreamPaneProps) {
  const { t } = useReaderI18n();
  const scope = useReaderStore((state) => state.scope);
  const searchInput = useReaderStore((state) => state.searchInput);
  const appliedSearch = useReaderStore((state) => state.appliedSearch);
  const selectedArticleName = useReaderStore((state) => state.selectedArticleName);
  const feedErrors = useReaderStore((state) => state.feedErrors);
  const refreshingFeeds = useReaderStore((state) => state.refreshingFeeds);
  const setSearchInput = useReaderStore((state) => state.setSearchInput);
  const setAppliedSearch = useReaderStore((state) => state.setAppliedSearch);
  const clearSearch = useReaderStore((state) => state.clearSearch);
  const selectArticle = useReaderStore((state) => state.selectArticle);
  const setScope = useReaderStore((state) => state.setScope);
  const setDialog = useReaderStore((state) => state.setDialog);

  const isComposingRef = useRef(false);
  const loadMoreSentinelRef = useRef<HTMLDivElement | null>(null);

  // Track IME composition directly on the underlying SearchField input so CJK
  // composition never triggers premature searches or swallows Escape handling.
  useEffect(() => {
    const input = searchFieldRef.current?.getInputElement();
    if (!input) {
      return;
    }
    const handleCompositionStart = () => {
      isComposingRef.current = true;
    };
    const handleCompositionEnd = () => {
      isComposingRef.current = false;
      setAppliedSearch(input.value.trim());
    };
    input.addEventListener('compositionstart', handleCompositionStart);
    input.addEventListener('compositionend', handleCompositionEnd);
    return () => {
      input.removeEventListener('compositionstart', handleCompositionStart);
      input.removeEventListener('compositionend', handleCompositionEnd);
    };
  }, [searchFieldRef, setAppliedSearch]);

  // Debounce server-side search queries while respecting IME composition.
  useEffect(() => {
    if (isComposingRef.current) {
      return;
    }
    if (searchInput === '') {
      setAppliedSearch('');
      return;
    }
    const timer = window.setTimeout(() => {
      if (!isComposingRef.current) {
        setAppliedSearch(searchInput.trim());
      }
    }, 260);
    return () => window.clearTimeout(timer);
  }, [searchInput, setAppliedSearch]);

  // Auto-paginate when scrolling near the end of the article stream.
  useEffect(() => {
    const sentinel = loadMoreSentinelRef.current;
    const container = listContainerRef.current;
    if (!sentinel || !container || !hasNextPage || isFetchingNextPage || isFetchNextPageError) {
      return;
    }
    if (typeof IntersectionObserver === 'undefined') {
      return;
    }
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting)) {
          onLoadMore();
        }
      },
      { root: container, rootMargin: '180px' },
    );
    observer.observe(sentinel);
    return () => observer.disconnect();
  }, [hasNextPage, isFetchingNextPage, isFetchNextPageError, listContainerRef, onLoadMore]);

  // Keep the selected article scrolled into view when navigating by keyboard.
  useEffect(() => {
    const container = listContainerRef.current;
    if (!container || !selectedArticleName) {
      return;
    }
    const items = container.querySelectorAll<HTMLButtonElement>('[data-article-name]');
    for (const item of items) {
      if (item.dataset.articleName === selectedArticleName) {
        item.scrollIntoView({ block: 'nearest' });
        break;
      }
    }
  }, [listContainerRef, selectedArticleName]);

  const currentFeedErrorRaw = scope.kind === 'source' ? feedErrors[scope.source] : undefined;
  const currentFeedError =
    currentFeedErrorRaw !== undefined
      ? formatReaderError(currentFeedErrorRaw, t, t('reader.error.fetchFeed'))
      : undefined;
  const isCurrentFeedRefreshing =
    scope.kind === 'source' ? Boolean(refreshingFeeds[scope.source]) : false;

  const renderEmptyState = (currentScope: ReaderScope) => {
    if (appliedSearch.trim().length > 0) {
      return (
        <div className={centeredState}>
          <h3 className={emptyHeading}>{t('reader.stream.emptySearchTitle')}</h3>
          <p className={emptyBody}>
            {t('reader.stream.emptySearchBody', { query: appliedSearch })}
          </p>
          <Button
            variant="secondary"
            size="S"
            onPress={() => {
              clearSearch();
              listContainerRef.current?.focus();
            }}
          >
            {t('reader.stream.clearSearch')}
          </Button>
        </div>
      );
    }

    if (currentScope.kind === 'source' && isCurrentFeedRefreshing) {
      return (
        <div className={centeredState}>
          <ProgressCircle isIndeterminate aria-label={t('reader.stream.fetchingFeedAria')} />
          <p className={emptyBody}>{t('reader.stream.fetchingFeedText')}</p>
        </div>
      );
    }

    if (currentScope.kind === 'source') {
      return (
        <div className={centeredState}>
          <h3 className={emptyHeading}>{t('reader.stream.emptySourceTitle')}</h3>
          <p className={emptyBody}>
            {currentFeedError
              ? t('reader.stream.emptySourceErrorBody')
              : t('reader.stream.emptySourceBody')}
          </p>
          {selectedFeed?.canManage ? (
            <Button
              variant="secondary"
              size="S"
              isDisabled={isCurrentFeedRefreshing}
              onPress={() => onRetryFeed(selectedFeed.name)}
            >
              <Refresh />
              <Text>
                {currentFeedError
                  ? t('reader.stream.retryRefresh')
                  : t('reader.stream.refreshFeed')}
              </Text>
            </Button>
          ) : null}
        </div>
      );
    }

    if (totalLibraryCount === 0 && subscribedFeedCount === 0) {
      return (
        <div className={centeredState}>
          <h3 className={emptyHeading}>{t('reader.stream.emptyDeskTitle')}</h3>
          <p className={emptyBody}>
            {rssAvailable && canSubscribe
              ? t('reader.stream.emptyDeskBodyCanSubscribe')
              : rssAvailable
                ? t('reader.stream.emptyDeskBodyReadOnly')
                : t('reader.stream.emptyDeskBodyRssInactive')}
          </p>
          {rssAvailable && canSubscribe ? (
            <Button variant="accent" onPress={() => setDialog({ kind: 'add-feed' })}>
              <Add />
              <Text>{t('reader.stream.addFirstFeed')}</Text>
            </Button>
          ) : null}
        </div>
      );
    }

    if (currentScope.kind === 'unread') {
      return (
        <div className={centeredState}>
          <h3 className={emptyHeading}>{t('reader.stream.emptyUnreadTitle')}</h3>
          <p className={emptyBody}>{t('reader.stream.emptyUnreadBody')}</p>
          <Button variant="secondary" size="S" onPress={() => setScope({ kind: 'all' })}>
            {t('reader.stream.viewAll')}
          </Button>
        </div>
      );
    }

    if (currentScope.kind === 'today') {
      return (
        <div className={centeredState}>
          <h3 className={emptyHeading}>{t('reader.stream.emptyTodayTitle')}</h3>
          <p className={emptyBody}>{t('reader.stream.emptyTodayBody')}</p>
          <Button variant="secondary" size="S" onPress={() => setScope({ kind: 'all' })}>
            {t('reader.stream.viewAll')}
          </Button>
        </div>
      );
    }

    return (
      <div className={centeredState}>
        <h3 className={emptyHeading}>{t('reader.stream.emptyAllTitle')}</h3>
        <p className={emptyBody}>{t('reader.stream.emptyAllBody')}</p>
      </div>
    );
  };

  return (
    <section
      className={layoutMode === 'narrow' ? narrowPaneRoot : paneRoot}
      aria-label={t('reader.stream.regionAria')}
    >
      <header className={headerBar}>
        <div className={headerLeft}>
          <ActionButton
            isQuiet
            size="S"
            aria-label={
              layoutMode === 'wide'
                ? t('reader.stream.toggleSourcesAria')
                : t('reader.stream.openSourcesAria')
            }
            onPress={onToggleSources}
          >
            <MenuHamburger />
          </ActionButton>
          <h2 className={headerTitle} title={scopeTitle}>
            {scopeTitle}
          </h2>
          {totalMatching > 0 ? (
            <span className={`${headerCount} lth-reader-tabular`}>{totalMatching}</span>
          ) : null}
        </div>

        <ActionButton
          isQuiet
          size="S"
          aria-label={
            selectedFeed?.canManage
              ? t('reader.stream.refreshScopeAria', { scope: scopeTitle })
              : t('reader.stream.refreshArticlesAria')
          }
          isDisabled={isCurrentFeedRefreshing || (isFetching && !isFetchingNextPage)}
          onPress={onRefreshCurrent}
        >
          <Refresh />
        </ActionButton>
      </header>

      <div className={searchBarWrap}>
        <SearchField
          ref={searchFieldRef}
          aria-label={t('reader.stream.searchAria')}
          placeholder={t('reader.stream.searchPlaceholder')}
          size="M"
          styles={fullWidthSearch}
          value={searchInput}
          onChange={setSearchInput}
          onClear={() => {
            clearSearch();
            listContainerRef.current?.focus();
          }}
          onSubmit={(value) => {
            setAppliedSearch(value.trim());
          }}
          onKeyDown={(event) => {
            if (event.key === 'Escape' && !isComposingRef.current) {
              event.preventDefault();
              if (searchInput.length > 0 || appliedSearch.length > 0) {
                clearSearch();
              }
              listContainerRef.current?.focus();
            }
          }}
        />
      </div>

      {currentFeedError && scope.kind === 'source' ? (
        <div className={alertPad}>
          <InlineAlert variant="negative" fillStyle="subtleFill">
            <Heading>{t('reader.stream.refreshFailedHeading')}</Heading>
            <Content>
              <div className={style({ display: 'flex', flexDirection: 'column', gap: 8 })}>
                <span>{currentFeedError}</span>
                <div>
                  <Button
                    variant="secondary"
                    size="S"
                    isDisabled={isCurrentFeedRefreshing}
                    onPress={() => onRetryFeed(scope.source)}
                  >
                    {t('reader.common.retry')}
                  </Button>
                </div>
              </div>
            </Content>
          </InlineAlert>
        </div>
      ) : null}

      <div ref={listContainerRef} className={listScroll} tabIndex={-1}>
        {isLoading && articles.length === 0 ? (
          <div className={centeredState}>
            <ProgressCircle isIndeterminate aria-label={t('reader.stream.loadingAria')} />
          </div>
        ) : isError && articles.length === 0 ? (
          <div className={alertPad}>
            <InlineAlert variant="negative">
              <Heading>{t('reader.stream.loadErrorHeading')}</Heading>
              <Content>
                <div className={style({ display: 'flex', flexDirection: 'column', gap: 8 })}>
                  <span>{formatReaderError(error, t)}</span>
                  <div>
                    <Button variant="secondary" size="S" onPress={onRetryList}>
                      {t('reader.common.retry')}
                    </Button>
                  </div>
                </div>
              </Content>
            </InlineAlert>
          </div>
        ) : articles.length === 0 ? (
          renderEmptyState(scope)
        ) : (
          <div className="lth-reader-article-list">
            {articles.map((article) => (
              <ArticleStreamRow
                key={article.name}
                article={article}
                sourceLabel={
                  sourceLabelMap.get(article.source) ??
                  formatSourceFallbackLabel(article.source, t, article.uri)
                }
                locale={locale}
                isSelected={article.name === selectedArticleName}
                onSelect={(chosen) => selectArticle(chosen, { openDetail: true })}
              />
            ))}

            <div className={footerWrap}>
              {isFetchNextPageError ? (
                <InlineAlert variant="negative" fillStyle="subtleFill">
                  <Heading>{t('reader.stream.loadMoreErrorHeading')}</Heading>
                  <Content>
                    <div className={style({ display: 'flex', flexDirection: 'column', gap: 8 })}>
                      <span>{formatReaderError(error, t)}</span>
                      <div>
                        <Button variant="secondary" size="S" onPress={onLoadMore}>
                          {t('reader.common.retry')}
                        </Button>
                      </div>
                    </div>
                  </Content>
                </InlineAlert>
              ) : isFetchingNextPage ? (
                <ProgressCircle
                  size="S"
                  isIndeterminate
                  aria-label={t('reader.stream.loadingMoreAria')}
                />
              ) : hasNextPage ? (
                <>
                  <div ref={loadMoreSentinelRef} className="lth-reader-sentinel" />
                  <Button variant="secondary" size="S" onPress={onLoadMore}>
                    {t('reader.stream.loadMore')}
                  </Button>
                </>
              ) : (
                <span className={footerCaption}>{t('reader.stream.endOfList')}</span>
              )}
            </div>
          </div>
        )}
      </div>
    </section>
  );
}
