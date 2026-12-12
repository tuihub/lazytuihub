import {
  ActionButton,
  Badge,
  Button,
  Content,
  Divider,
  Heading,
  InlineAlert,
  LinkButton,
  ProgressCircle,
  Text,
} from '@react-spectrum/s2';
import CheckmarkCircle from '@react-spectrum/s2/icons/CheckmarkCircle';
import ChevronLeft from '@react-spectrum/s2/icons/ChevronLeft';
import Circle from '@react-spectrum/s2/icons/Circle';
import OpenIn from '@react-spectrum/s2/icons/OpenIn';
import WebPage from '@react-spectrum/s2/icons/WebPage';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useEffect, useRef } from 'react';
import { extractHost, formatFullDateTime, formatSourceFallbackLabel } from '../format';
import { formatReaderError, useReaderI18n } from '../i18n';
import { isSafeExternalUrl, sanitizeArticleToFragment } from '../sanitize';
import type { Article, LayoutMode } from '../types';

interface ArticleDetailPaneProps {
  layoutMode: LayoutMode;
  locale: string;
  selectedArticleName: string | null;
  article: Article | null;
  sourceLabelMap: Map<string, string>;
  isLoading: boolean;
  isError: boolean;
  error: unknown;
  isTogglingRead: boolean;
  onBack: () => void;
  onToggleRead: (article: Article) => void;
  onRetry: () => void;
}

const paneRoot = style({
  display: 'flex',
  flexDirection: 'column',
  flexGrow: 1,
  minWidth: 0,
  height: 'full',
  minHeight: 0,
  backgroundColor: 'base',
});

const toolbar = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 8,
  height: 52,
  paddingX: 16,
  flexShrink: 0,
  borderBottomWidth: 1,
  borderBottomColor: 'gray-200',
  borderStyle: 'solid',
  borderTopWidth: 0,
  borderStartWidth: 0,
  borderEndWidth: 0,
});

const toolbarGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
});

const scrollBody = style({
  flexGrow: 1,
  minHeight: 0,
  overflowY: 'auto',
});

const centeredEmpty = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  textAlign: 'center',
  height: 'full',
  gap: 12,
  padding: 32,
  color: 'neutral-subdued',
});

const emptyTitle = style({
  font: 'title-sm',
  color: 'heading',
  margin: 0,
});

const emptyHint = style({
  font: 'body-xs',
  color: 'neutral-subdued',
  margin: 0,
  maxWidth: '[340px]',
});

const readingColumn = style({
  maxWidth: '[620px]',
  marginX: 'auto',
  paddingX: 28,
  paddingTop: 28,
  paddingBottom: 64,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const narrowReadingColumn = style({
  maxWidth: '[620px]',
  marginX: 'auto',
  paddingX: 20,
  paddingTop: 20,
  paddingBottom: 48,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const articleHeader = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const metaRow = style({
  display: 'flex',
  flexWrap: 'wrap',
  alignItems: 'center',
  gap: 8,
  font: 'body-xs',
  color: 'neutral-subdued',
});

const articleHeadline = style({
  font: 'heading-lg',
  color: 'heading',
  margin: 0,
});

const emptyBodyNotice = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'start',
  gap: 12,
  paddingY: 16,
  color: 'neutral-subdued',
  font: 'body-sm',
});

export function ArticleDetailPane({
  layoutMode,
  locale,
  selectedArticleName,
  article,
  sourceLabelMap,
  isLoading,
  isError,
  error,
  isTogglingRead,
  onBack,
  onToggleRead,
  onRetry,
}: ArticleDetailPaneProps) {
  const { t } = useReaderI18n();
  const scrollContainerRef = useRef<HTMLDivElement | null>(null);
  const proseContainerRef = useRef<HTMLDivElement | null>(null);
  const previousArticleNameRef = useRef<string | null>(null);

  // Reset scroll ONLY when switching to a different article so marking the
  // current article read/unread preserves exact reading scroll position.
  useEffect(() => {
    if (previousArticleNameRef.current !== selectedArticleName) {
      previousArticleNameRef.current = selectedArticleName;
      if (scrollContainerRef.current) {
        scrollContainerRef.current.scrollTop = 0;
      }
    }
  }, [selectedArticleName]);

  const articleName = article?.name ?? '';
  const articleContent = article?.content ?? '';
  const articleUri = article?.uri ?? '';

  // Mount strictly sanitized DOM nodes directly into the prose container and
  // gracefully handle broken images without disrupting reading.
  useEffect(() => {
    const container = proseContainerRef.current;
    if (!container || !articleName) {
      return;
    }
    const fragment = sanitizeArticleToFragment(articleContent, articleUri, container.ownerDocument);

    const handleImageError = (event: Event) => {
      const img = event.currentTarget as HTMLImageElement | null;
      if (!img || img.dataset.brokenHandled === 'true') {
        return;
      }
      img.dataset.brokenHandled = 'true';
      const fallback = container.ownerDocument.createElement('span');
      fallback.className = 'lth-reader-broken-image';
      const alt = img.getAttribute('alt')?.trim();
      fallback.textContent = alt
        ? t('reader.detail.imageUnavailableWithAlt', { alt })
        : t('reader.detail.imageUnavailable');
      img.replaceWith(fallback);
    };

    const images = Array.from(fragment.querySelectorAll('img'));
    for (const img of images) {
      img.addEventListener('error', handleImageError, { once: true });
    }

    container.replaceChildren(fragment);

    return () => {
      for (const img of images) {
        img.removeEventListener('error', handleImageError);
      }
      container.replaceChildren();
    };
  }, [articleName, articleContent, articleUri, t]);

  const safeOriginalUrl = isSafeExternalUrl(article?.uri);
  const originalHost = extractHost(safeOriginalUrl ?? undefined);
  const sourceLabel = article
    ? (sourceLabelMap.get(article.source) ??
      formatSourceFallbackLabel(article.source, t, article.uri))
    : '';

  return (
    <main className={paneRoot} aria-label={t('reader.detail.regionAria')}>
      <header className={toolbar}>
        <div className={toolbarGroup}>
          {layoutMode === 'narrow' ? (
            <ActionButton isQuiet size="S" onPress={onBack}>
              <ChevronLeft />
              <Text>{t('reader.detail.articlesBack')}</Text>
            </ActionButton>
          ) : null}
        </div>

        <div className={toolbarGroup}>
          {article ? (
            <>
              <ActionButton
                size="S"
                isDisabled={!article.canChangeReadState || isTogglingRead}
                onPress={() => onToggleRead(article)}
              >
                {article.read ? <Circle /> : <CheckmarkCircle />}
                <Text>
                  {article.read ? t('reader.detail.markAsUnread') : t('reader.detail.markAsRead')}
                </Text>
              </ActionButton>

              {safeOriginalUrl ? (
                <LinkButton
                  variant="secondary"
                  fillStyle="outline"
                  size="S"
                  href={safeOriginalUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  <OpenIn />
                  <Text>{t('reader.detail.openOriginal')}</Text>
                </LinkButton>
              ) : null}
            </>
          ) : null}
        </div>
      </header>

      <div ref={scrollContainerRef} className={scrollBody}>
        {!selectedArticleName ? (
          <div className={centeredEmpty}>
            <span className="lth-reader-empty-icon" aria-hidden="true">
              <WebPage />
            </span>
            <h3 className={emptyTitle}>{t('reader.detail.emptyTitle')}</h3>
            <p className={emptyHint}>{t('reader.detail.emptyHint')}</p>
          </div>
        ) : isError && !article ? (
          <div className={layoutMode === 'narrow' ? narrowReadingColumn : readingColumn}>
            <InlineAlert variant="negative">
              <Heading>{t('reader.detail.loadErrorHeading')}</Heading>
              <Content>
                <div className={style({ display: 'flex', flexDirection: 'column', gap: 8 })}>
                  <span>{formatReaderError(error, t)}</span>
                  <div>
                    <Button variant="secondary" size="S" onPress={onRetry}>
                      {t('reader.common.retry')}
                    </Button>
                  </div>
                </div>
              </Content>
            </InlineAlert>
          </div>
        ) : !article ? (
          <div className={centeredEmpty}>
            <ProgressCircle isIndeterminate aria-label={t('reader.detail.loadingAria')} />
          </div>
        ) : (
          <article className={layoutMode === 'narrow' ? narrowReadingColumn : readingColumn}>
            <header className={articleHeader}>
              <div className={metaRow}>
                <span>{sourceLabel}</span>
                <span aria-hidden="true">·</span>
                <time dateTime={article.publishTime}>
                  {formatFullDateTime(article.publishTime, locale, t('reader.time.undated'))}
                </time>
                <Badge variant={article.read ? 'neutral' : 'informative'}>
                  {article.read ? t('reader.detail.readBadge') : t('reader.detail.unreadBadge')}
                </Badge>
                {isLoading ? (
                  <ProgressCircle
                    size="S"
                    isIndeterminate
                    aria-label={t('reader.detail.syncingAria')}
                  />
                ) : null}
              </div>

              <h1 className={articleHeadline}>
                {article.title.trim() || t('reader.detail.untitled')}
              </h1>

              {safeOriginalUrl && originalHost ? (
                <a
                  className="lth-reader-origin-link"
                  href={safeOriginalUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  title={safeOriginalUrl}
                >
                  {originalHost}
                </a>
              ) : null}
            </header>

            <Divider size="S" />

            {article.content.trim().length > 0 ? (
              <div ref={proseContainerRef} className="lth-reader-prose" />
            ) : (
              <div className={emptyBodyNotice}>
                <span>{t('reader.detail.emptyBody')}</span>
                {safeOriginalUrl ? (
                  <LinkButton
                    variant="secondary"
                    size="S"
                    href={safeOriginalUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                  >
                    <OpenIn />
                    <Text>
                      {originalHost
                        ? t('reader.detail.readOnHost', { host: originalHost })
                        : t('reader.detail.readOnOriginal')}
                    </Text>
                  </LinkButton>
                ) : null}
              </div>
            )}
          </article>
        )}
      </div>
    </main>
  );
}
