import {
  ActionButton,
  Button,
  Content,
  Heading,
  InlineAlert,
  Menu,
  MenuItem,
  MenuTrigger,
  ProgressCircle,
  Text,
} from '@react-spectrum/s2';
import Add from '@react-spectrum/s2/icons/Add';
import AlertTriangle from '@react-spectrum/s2/icons/AlertTriangle';
import CalendarDay from '@react-spectrum/s2/icons/CalendarDay';
import Close from '@react-spectrum/s2/icons/Close';
import Copy from '@react-spectrum/s2/icons/Copy';
import Delete from '@react-spectrum/s2/icons/Delete';
import Edit from '@react-spectrum/s2/icons/Edit';
import Email from '@react-spectrum/s2/icons/Email';
import GlobeGrid from '@react-spectrum/s2/icons/GlobeGrid';
import ListBulleted from '@react-spectrum/s2/icons/ListBulleted';
import More from '@react-spectrum/s2/icons/More';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import type { Key } from 'react';
import { isSameScope, useReaderStore } from '../store';
import type { Feed, ReaderScope, SourceEntry } from '../types';

export interface SourcesPaneProps {
  totals: { unread: number; today: number; all: number };
  rssAvailable: boolean;
  canSubscribe: boolean;
  isLoadingFeeds: boolean;
  subscribedSources: SourceEntry[];
  otherSources: SourceEntry[];
  isDrawer?: boolean;
  onCloseDrawer?: () => void;
  onRefreshFeed: (feedName: string) => void;
  onCopyFeedUrl: (feed: Feed) => void;
}

const paneRoot = style({
  display: 'flex',
  flexDirection: 'column',
  height: 'full',
  minHeight: 0,
  backgroundColor: 'layer-1',
  borderEndWidth: 1,
  borderEndColor: 'gray-200',
  borderStyle: 'solid',
  borderTopWidth: 0,
  borderBottomWidth: 0,
  borderStartWidth: 0,
});

const paneHeader = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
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

const paneTitle = style({
  font: 'title-sm',
  color: 'heading',
  margin: 0,
});

const scrollBody = style({
  flexGrow: 1,
  minHeight: 0,
  overflowY: 'auto',
  paddingY: 8,
  paddingX: 8,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const sectionGroup = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 2,
});

const sectionHeaderRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  paddingStart: 8,
  paddingEnd: 4,
  paddingY: 4,
});

const sectionLabel = style({
  font: 'detail-sm',
  fontWeight: 'bold',
  color: 'neutral-subdued',
  textTransform: 'uppercase',
  letterSpacing: '[0.04em]',
});

const mutedNotice = style({
  font: 'body-xs',
  color: 'neutral-subdued',
  paddingX: 8,
  paddingY: 4,
});

const emptySubsWrap = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 8,
  paddingX: 8,
  paddingY: 4,
});

const countText = style({
  font: 'detail-sm',
  color: 'neutral-subdued',
  flexShrink: 0,
});

const feedErrorBox = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 8,
  paddingX: 8,
  paddingY: 4,
  marginStart: 8,
  marginBottom: 4,
  borderRadius: 'sm',
  backgroundColor: 'negative-subtle',
});

const feedErrorText = style({
  font: 'body-xs',
  color: 'negative',
  overflow: 'hidden',
  textOverflow: 'ellipsis',
  whiteSpace: 'nowrap',
  flexGrow: 1,
  minWidth: 0,
});

export function SourcesPane({
  totals,
  rssAvailable,
  canSubscribe,
  isLoadingFeeds,
  subscribedSources,
  otherSources,
  isDrawer = false,
  onCloseDrawer,
  onRefreshFeed,
  onCopyFeedUrl,
}: SourcesPaneProps) {
  const scope = useReaderStore((state) => state.scope);
  const setScope = useReaderStore((state) => state.setScope);
  const setDialog = useReaderStore((state) => state.setDialog);
  const feedErrors = useReaderStore((state) => state.feedErrors);
  const refreshingFeeds = useReaderStore((state) => state.refreshingFeeds);

  const selectScope = (next: ReaderScope) => {
    setScope(next);
    if (isDrawer) {
      onCloseDrawer?.();
    }
  };

  const handleFeedMenuAction = (feed: Feed, key: Key) => {
    switch (key) {
      case 'refresh':
        onRefreshFeed(feed.name);
        break;
      case 'rename':
        setDialog({ kind: 'rename-feed', feed });
        break;
      case 'copy':
        onCopyFeedUrl(feed);
        break;
      case 'unsubscribe':
        setDialog({ kind: 'unsubscribe-feed', feed });
        break;
    }
  };

  const smartViews: {
    id: string;
    label: string;
    scope: ReaderScope;
    count: number;
    icon: React.ReactNode;
  }[] = [
    {
      id: 'unread',
      label: 'Unread',
      scope: { kind: 'unread' },
      count: totals.unread,
      icon: <Email />,
    },
    {
      id: 'today',
      label: 'Today',
      scope: { kind: 'today' },
      count: totals.today,
      icon: <CalendarDay />,
    },
    {
      id: 'all',
      label: 'All articles',
      scope: { kind: 'all' },
      count: totals.all,
      icon: <ListBulleted />,
    },
  ];

  return (
    <aside className={paneRoot} aria-label="Sources and smart views">
      <div className={paneHeader}>
        <h2 className={paneTitle}>Reader</h2>
        {isDrawer && onCloseDrawer ? (
          <ActionButton isQuiet size="S" aria-label="Close sources" onPress={onCloseDrawer}>
            <Close />
          </ActionButton>
        ) : null}
      </div>

      <div className={scrollBody}>
        <nav className={sectionGroup} aria-label="Smart views">
          {smartViews.map((item) => {
            const active = isSameScope(scope, item.scope);
            return (
              <button
                key={item.id}
                type="button"
                className="lth-reader-nav-row"
                data-active={active || undefined}
                aria-current={active ? 'page' : undefined}
                onClick={() => selectScope(item.scope)}
              >
                <span className="lth-reader-nav-icon" aria-hidden="true">
                  {item.icon}
                </span>
                <span className="lth-reader-nav-label">{item.label}</span>
                {item.count > 0 ? (
                  <span className={`${countText} lth-reader-tabular`}>{item.count}</span>
                ) : null}
              </button>
            );
          })}
        </nav>

        <section className={sectionGroup} aria-label="Subscriptions">
          <div className={sectionHeaderRow}>
            <span className={sectionLabel}>Subscriptions</span>
            {rssAvailable && canSubscribe ? (
              <ActionButton
                isQuiet
                size="XS"
                aria-label="Add feed"
                onPress={() => setDialog({ kind: 'add-feed' })}
              >
                <Add />
              </ActionButton>
            ) : null}
          </div>

          {!rssAvailable ? (
            <div className={style({ paddingX: 4, paddingY: 4 })}>
              <InlineAlert variant="informative" fillStyle="subtleFill">
                <Heading>RSS inactive</Heading>
                <Content>RSS plugin is inactive; existing articles remain readable.</Content>
              </InlineAlert>
            </div>
          ) : isLoadingFeeds && subscribedSources.length === 0 ? (
            <div className={mutedNotice}>Loading subscriptions…</div>
          ) : subscribedSources.length === 0 ? (
            <div className={emptySubsWrap}>
              <span className={style({ font: 'body-xs', color: 'neutral-subdued' })}>
                No feeds yet.
              </span>
              {canSubscribe ? (
                <Button
                  variant="secondary"
                  size="S"
                  onPress={() => setDialog({ kind: 'add-feed' })}
                >
                  <Add />
                  <Text>Add feed</Text>
                </Button>
              ) : null}
            </div>
          ) : (
            subscribedSources.map((entry) => {
              const entryScope: ReaderScope = { kind: 'source', source: entry.source };
              const active = isSameScope(scope, entryScope);
              const errorMessage = feedErrors[entry.source];
              const isRefreshing = Boolean(refreshingFeeds[entry.source]);
              const feed = entry.feed;

              return (
                <div key={entry.source} className="lth-reader-source-block">
                  <div className="lth-reader-source-row" data-active={active || undefined}>
                    <button
                      type="button"
                      className="lth-reader-source-btn"
                      aria-current={active ? 'page' : undefined}
                      title={entry.uri ? `${entry.label} (${entry.uri})` : entry.label}
                      onClick={() => selectScope(entryScope)}
                    >
                      <span className="lth-reader-nav-icon" aria-hidden="true">
                        {isRefreshing ? (
                          <ProgressCircle size="S" isIndeterminate aria-label="Refreshing feed" />
                        ) : errorMessage ? (
                          <span className="lth-reader-error-icon" title={errorMessage}>
                            <AlertTriangle />
                          </span>
                        ) : (
                          <GlobeGrid />
                        )}
                      </span>
                      <span className="lth-reader-nav-label">{entry.label}</span>
                      {entry.unreadCount > 0 ? (
                        <span className={`${countText} lth-reader-tabular`}>
                          {entry.unreadCount}
                        </span>
                      ) : null}
                    </button>

                    {feed ? (
                      <div className="lth-reader-source-menu">
                        <MenuTrigger align="end">
                          <ActionButton isQuiet size="XS" aria-label={`Actions for ${entry.label}`}>
                            <More />
                          </ActionButton>
                          <Menu
                            size="S"
                            onAction={(key) => handleFeedMenuAction(feed, key)}
                            disabledKeys={[
                              ...(!feed.canManage || isRefreshing ? ['refresh'] : []),
                              ...(!feed.canManage ? ['rename', 'unsubscribe'] : []),
                            ]}
                          >
                            <MenuItem id="refresh">
                              <Refresh />
                              <Text>Refresh</Text>
                            </MenuItem>
                            <MenuItem id="rename">
                              <Edit />
                              <Text>Rename…</Text>
                            </MenuItem>
                            <MenuItem id="copy">
                              <Copy />
                              <Text>Copy Feed URL</Text>
                            </MenuItem>
                            <MenuItem id="unsubscribe">
                              <Delete />
                              <Text>Unsubscribe…</Text>
                            </MenuItem>
                          </Menu>
                        </MenuTrigger>
                      </div>
                    ) : null}
                  </div>

                  {errorMessage ? (
                    <div className={feedErrorBox}>
                      <span className={feedErrorText} title={errorMessage}>
                        {errorMessage}
                      </span>
                      <ActionButton
                        isQuiet
                        size="XS"
                        isDisabled={isRefreshing}
                        onPress={() => onRefreshFeed(entry.source)}
                      >
                        Retry
                      </ActionButton>
                    </div>
                  ) : null}
                </div>
              );
            })
          )}
        </section>

        {otherSources.length > 0 ? (
          <section className={sectionGroup} aria-label="Other sources">
            <div className={sectionHeaderRow}>
              <span className={sectionLabel}>Other sources</span>
            </div>
            {otherSources.map((entry) => {
              const entryScope: ReaderScope = { kind: 'source', source: entry.source };
              const active = isSameScope(scope, entryScope);
              return (
                <button
                  key={entry.source}
                  type="button"
                  className="lth-reader-nav-row"
                  data-active={active || undefined}
                  aria-current={active ? 'page' : undefined}
                  title={entry.source}
                  onClick={() => selectScope(entryScope)}
                >
                  <span className="lth-reader-nav-icon" aria-hidden="true">
                    <GlobeGrid />
                  </span>
                  <span className="lth-reader-nav-label">{entry.label}</span>
                  {entry.unreadCount > 0 ? (
                    <span className={`${countText} lth-reader-tabular`}>{entry.unreadCount}</span>
                  ) : null}
                </button>
              );
            })}
          </section>
        ) : null}
      </div>
    </aside>
  );
}
