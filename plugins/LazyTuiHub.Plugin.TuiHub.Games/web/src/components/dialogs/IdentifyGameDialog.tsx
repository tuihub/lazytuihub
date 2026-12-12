import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  SearchField,
  Tab,
  TabList,
  TabPanel,
  Tabs,
  Text,
} from '@react-spectrum/s2';
import LinkIcon from '@react-spectrum/s2/icons/Link';
import RefreshIcon from '@react-spectrum/s2/icons/Refresh';
import SearchIcon from '@react-spectrum/s2/icons/Search';
import UnLinkIcon from '@react-spectrum/s2/icons/UnLink';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useRef, useState } from 'react';
import type { GamesApi } from '../../api';
import { formatProviderName } from '../../format';
import { formatGamesError, useGamesI18n } from '../../i18n';
import type { GameDetail, GameMetadata, GamesOverview } from '../../types';
import { CatalogResultRow } from './CatalogResultRow';

interface IdentifyGameDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly gameId: string;
  readonly onClose: () => void;
}

const CANONICAL_PROVIDERS = ['steam', 'bangumi', 'vndb'] as const;

const sectionHeadingStyle = style({
  margin: 0,
  font: 'heading-xs',
  color: 'heading',
});

const sectionStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const searchRowStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  marginTop: 12,
});

function buildProviderTabs(catalogProviders: readonly string[]): string[] {
  const seen = new Set<string>();
  const tabs: string[] = [];
  for (const canonical of CANONICAL_PROVIDERS) {
    seen.add(canonical);
    tabs.push(canonical);
  }
  for (const extra of catalogProviders) {
    if (!seen.has(extra)) {
      seen.add(extra);
      tabs.push(extra);
    }
  }
  return tabs;
}

export function IdentifyGameDialog({
  api,
  context,
  overview,
  gameId,
  onClose,
}: IdentifyGameDialogProps) {
  const { t } = useGamesI18n();
  const queryClient = useQueryClient();
  const catalogProviders = overview?.catalogProviders;
  const availableProviders = useMemo(() => new Set(catalogProviders ?? []), [catalogProviders]);
  const providerTabs = useMemo(() => buildProviderTabs(catalogProviders ?? []), [catalogProviders]);
  const defaultTab =
    providerTabs.find((prov) => availableProviders.has(prov)) ?? providerTabs[0] ?? 'steam';

  const [activeProvider, setActiveProvider] = useState<string>(defaultTab);
  const [searchText, setSearchText] = useState('');
  const [submittedSearch, setSubmittedSearch] = useState<{
    provider: string;
    query: string;
  } | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const prefilledRef = useRef(false);

  const detailQuery = useQuery({
    queryKey: ['game', gameId],
    queryFn: ({ signal }) => api.getGame(gameId, signal),
  });

  const candidatesQuery = useQuery({
    queryKey: ['game-candidates', gameId],
    queryFn: ({ signal }) => api.getCandidates(gameId, signal),
  });

  useEffect(() => {
    const title = detailQuery.data?.entry.title;
    if (title && !prefilledRef.current) {
      prefilledRef.current = true;
      setSearchText(title);
      if (availableProviders.size === 0 || availableProviders.has(defaultTab)) {
        setSubmittedSearch({ provider: defaultTab, query: title });
      }
    }
  }, [availableProviders, defaultTab, detailQuery.data?.entry.title]);

  const searchQuery = useQuery({
    queryKey: ['catalog-search', submittedSearch?.provider, submittedSearch?.query],
    queryFn: ({ signal }) => {
      if (!submittedSearch) return Promise.resolve<GameMetadata[]>([]);
      return api.searchCatalog(submittedSearch.provider, submittedSearch.query, signal);
    },
    enabled: Boolean(submittedSearch && submittedSearch.query.trim().length > 0),
    retry: false,
  });

  const syncAfterMutation = async (updated: GameDetail) => {
    queryClient.setQueryData(['game', gameId], updated);
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['game-candidates', gameId] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
    ]);
  };

  const linkMutation = useMutation({
    mutationFn: ({ provider, sourceId }: { provider: string; sourceId: string }) =>
      api.linkCatalog(gameId, provider, sourceId),
    onMutate: () => setActionError(null),
    onSuccess: async (updated, { provider, sourceId }) => {
      await syncAfterMutation(updated);
      context.notify({
        tone: 'positive',
        title: t('games.identify.toastLinkedTitle', {
          provider: formatProviderName(provider, t),
          sourceId,
        }),
        description: t('games.identify.toastLinkedDesc'),
      });
    },
    onError: (error) => {
      setActionError(formatGamesError(error, t, t('games.identify.linkErrorFallback')));
    },
  });

  const unlinkMutation = useMutation({
    mutationFn: ({ provider, sourceId }: { provider: string; sourceId: string }) =>
      api.unlinkCatalog(gameId, provider, sourceId),
    onMutate: () => setActionError(null),
    onSuccess: async (updated, { provider, sourceId }) => {
      await syncAfterMutation(updated);
      context.notify({
        tone: 'info',
        title: t('games.identify.toastUnlinkedTitle', {
          provider: formatProviderName(provider, t),
          sourceId,
        }),
      });
    },
    onError: (error) => {
      setActionError(formatGamesError(error, t, t('games.identify.unlinkErrorFallback')));
    },
  });

  const busyKey =
    linkMutation.isPending && linkMutation.variables
      ? `${linkMutation.variables.provider}:${linkMutation.variables.sourceId}`
      : unlinkMutation.isPending && unlinkMutation.variables
        ? `${unlinkMutation.variables.provider}:${unlinkMutation.variables.sourceId}`
        : null;

  const detail = detailQuery.data;
  const linkedKeys = new Set(
    (detail?.sources ?? []).map((source) => `${source.provider}:${source.externalId}`),
  );

  const runSearch = (provider = activeProvider, query = searchText) => {
    const trimmed = query.trim();
    if (!trimmed) return;
    setActionError(null);
    setSubmittedSearch({ provider, query: trimmed });
  };

  const handleTabChange = (nextProvider: string) => {
    setActiveProvider(nextProvider);
    const trimmed = searchText.trim();
    if (trimmed && (availableProviders.size === 0 || availableProviders.has(nextProvider))) {
      setSubmittedSearch({ provider: nextProvider, query: trimmed });
    }
  };

  return (
    <Dialog size="XL">
      <Heading slot="title">
        {detail
          ? t('games.identify.titleWithGame', { title: detail.entry.title })
          : t('games.identify.title')}
      </Heading>
      <Content>
        {detailQuery.isPending ? (
          <div className="games-dialog-loading">
            <ProgressCircle aria-label={t('games.identify.loadingAria')} isIndeterminate size="S" />
            <Text>{t('games.identify.loadingText')}</Text>
          </div>
        ) : detailQuery.isError || !detail ? (
          <InlineAlert variant="negative">
            <Heading>{t('games.identify.loadErrorHeading')}</Heading>
            <Text>
              {formatGamesError(detailQuery.error, t, t('games.identify.loadErrorFallback'))}
            </Text>
          </InlineAlert>
        ) : (
          <div className={sectionStackStyle}>
            {actionError ? (
              <InlineAlert variant="negative">
                <Heading>{t('games.identify.actionFailedHeading')}</Heading>
                <Text>{actionError}</Text>
              </InlineAlert>
            ) : null}

            <section className="games-dialog-section">
              <div className="games-dialog-section-header">
                <h4 className={sectionHeadingStyle}>{t('games.identify.cluesHeading')}</h4>
                {candidatesQuery.isFetching ? (
                  <ProgressCircle
                    aria-label={t('games.identify.candidatesLoadingAria')}
                    isIndeterminate
                    size="S"
                  />
                ) : null}
              </div>

              {detail.availability.length > 0 ? (
                <div className="games-clue-strip">
                  {detail.availability.map((item) => {
                    const clueKey = `${item.origin}:${item.location ?? item.sourceId}`;
                    const evidence = item.installation;
                    return (
                      <div key={clueKey} className="games-clue-pill">
                        <Badge variant="neutral" fillStyle="subtle" size="S">
                          {formatProviderName(item.provider, t)}
                        </Badge>
                        <span className="games-mono">
                          {item.location ?? `${item.label} (${item.sourceId})`}
                        </span>
                        {evidence?.engine ? <span>· {evidence.engine}</span> : null}
                        {evidence?.store ? (
                          <span>
                            ·{' '}
                            {t('games.identify.storePrefix', {
                              store: formatProviderName(evidence.store, t),
                            })}
                          </span>
                        ) : null}
                      </div>
                    );
                  })}
                </div>
              ) : (
                <p className="games-inspector-empty">{t('games.identify.noAnchors')}</p>
              )}

              {candidatesQuery.isError ? (
                <InlineAlert variant="notice">
                  <Heading>{t('games.identify.candidatesErrorHeading')}</Heading>
                  <Text>{formatGamesError(candidatesQuery.error, t)}</Text>
                </InlineAlert>
              ) : candidatesQuery.data && candidatesQuery.data.length > 0 ? (
                <div className="games-candidate-list">
                  {candidatesQuery.data.map((candidate) => {
                    const key = `${candidate.provider}:${candidate.id}`;
                    const isLinked = linkedKeys.has(key);
                    const isBusy = busyKey === key;
                    return (
                      <div key={key} className="games-candidate-row">
                        <div className="games-candidate-info">
                          <Badge variant="informative" fillStyle="subtle" size="S">
                            {formatProviderName(candidate.provider, t)}
                          </Badge>
                          <span className="games-mono">{candidate.id}</span>
                          {isLinked ? (
                            <Badge variant="positive" fillStyle="subtle" size="S">
                              {t('games.identify.linkedBadge')}
                            </Badge>
                          ) : null}
                        </div>
                        {isLinked ? (
                          <div className="games-chip-row">
                            <ActionButton
                              size="S"
                              isDisabled={Boolean(busyKey)}
                              onPress={() =>
                                linkMutation.mutate({
                                  provider: candidate.provider,
                                  sourceId: candidate.id,
                                })
                              }
                            >
                              <RefreshIcon />
                              <Text>
                                {isBusy ? t('games.common.refreshing') : t('games.common.refresh')}
                              </Text>
                            </ActionButton>
                            <ActionButton
                              size="S"
                              isDisabled={Boolean(busyKey)}
                              onPress={() =>
                                unlinkMutation.mutate({
                                  provider: candidate.provider,
                                  sourceId: candidate.id,
                                })
                              }
                            >
                              <UnLinkIcon />
                              <Text>{t('games.identify.unlinkButton')}</Text>
                            </ActionButton>
                          </div>
                        ) : (
                          <Button
                            size="S"
                            variant="accent"
                            isDisabled={Boolean(busyKey)}
                            onPress={() =>
                              linkMutation.mutate({
                                provider: candidate.provider,
                                sourceId: candidate.id,
                              })
                            }
                          >
                            <LinkIcon />
                            <Text>
                              {isBusy
                                ? t('games.identify.linking')
                                : t('games.identify.linkButton')}
                            </Text>
                          </Button>
                        )}
                      </div>
                    );
                  })}
                </div>
              ) : !candidatesQuery.isPending ? (
                <p className="games-inspector-empty">{t('games.identify.noCandidates')}</p>
              ) : null}
            </section>

            {detail.sources.length > 0 ? (
              <>
                <Divider size="S" />
                <section className="games-dialog-section">
                  <h4 className={sectionHeadingStyle}>
                    {t('games.identify.linkedSourcesHeading')}
                  </h4>
                  <div className="games-candidate-list">
                    {detail.sources.map((source) => {
                      const key = `${source.provider}:${source.externalId}`;
                      const isBusy = busyKey === key;
                      return (
                        <div key={key} className="games-candidate-row">
                          <div className="games-candidate-info">
                            <Badge variant="positive" fillStyle="subtle" size="S">
                              {formatProviderName(source.provider, t)}
                            </Badge>
                            <span className="games-mono">{source.externalId}</span>
                            <span>{source.title}</span>
                          </div>
                          <div className="games-chip-row">
                            <ActionButton
                              size="S"
                              isDisabled={Boolean(busyKey)}
                              onPress={() =>
                                linkMutation.mutate({
                                  provider: source.provider,
                                  sourceId: source.externalId,
                                })
                              }
                            >
                              <RefreshIcon />
                              <Text>
                                {isBusy ? t('games.common.refreshing') : t('games.common.refresh')}
                              </Text>
                            </ActionButton>
                            <ActionButton
                              size="S"
                              isDisabled={Boolean(busyKey)}
                              onPress={() =>
                                unlinkMutation.mutate({
                                  provider: source.provider,
                                  sourceId: source.externalId,
                                })
                              }
                            >
                              <UnLinkIcon />
                              <Text>{t('games.identify.unlinkButton')}</Text>
                            </ActionButton>
                          </div>
                        </div>
                      );
                    })}
                  </div>
                </section>
              </>
            ) : null}

            <Divider size="S" />

            <section className="games-dialog-section">
              <h4 className={sectionHeadingStyle}>{t('games.identify.searchHeading')}</h4>
              <Tabs
                aria-label={t('games.identify.providerTabsAria')}
                selectedKey={activeProvider}
                onSelectionChange={(key) => handleTabChange(String(key))}
              >
                <TabList>
                  {providerTabs.map((prov) => (
                    <Tab
                      key={prov}
                      id={prov}
                      isDisabled={availableProviders.size > 0 && !availableProviders.has(prov)}
                    >
                      {formatProviderName(prov, t)}
                    </Tab>
                  ))}
                </TabList>
                {providerTabs.map((prov) => {
                  const providerName = formatProviderName(prov, t);
                  return (
                    <TabPanel key={prov} id={prov}>
                      <div className={searchRowStyle}>
                        <SearchField
                          aria-label={t('games.identify.searchAria', { provider: providerName })}
                          placeholder={t('games.identify.searchPlaceholder', {
                            provider: providerName,
                          })}
                          value={searchText}
                          onChange={setSearchText}
                          onSubmit={() => runSearch(prov, searchText)}
                          styles={style({ flexGrow: 1 })}
                        />
                        <Button
                          variant="secondary"
                          isDisabled={!searchText.trim() || searchQuery.isFetching}
                          onPress={() => runSearch(prov, searchText)}
                        >
                          <SearchIcon />
                          <Text>{t('games.common.search')}</Text>
                        </Button>
                      </div>

                      <div className="games-dialog-search-body">
                        {searchQuery.isFetching ? (
                          <div className="games-dialog-loading">
                            <ProgressCircle
                              aria-label={t('games.add.searchingAria')}
                              isIndeterminate
                              size="S"
                            />
                            <Text>
                              {t('games.add.searchingProvider', { provider: providerName })}
                            </Text>
                          </div>
                        ) : searchQuery.isError ? (
                          <InlineAlert variant="notice">
                            <Heading>
                              {t('games.identify.searchUnavailableHeading', {
                                provider: providerName,
                              })}
                            </Heading>
                            <Text>{formatGamesError(searchQuery.error, t)}</Text>
                          </InlineAlert>
                        ) : searchQuery.data && searchQuery.data.length > 0 ? (
                          <ul
                            className="games-catalog-results"
                            aria-label={t('games.add.catalogResultsAria')}
                          >
                            {searchQuery.data.map((item) => {
                              const key = `${item.provider}:${item.externalId}`;
                              const isLinked = linkedKeys.has(key);
                              const isBusy = busyKey === key;
                              return (
                                <CatalogResultRow
                                  key={key}
                                  item={item}
                                  action={
                                    isLinked ? (
                                      <ActionButton
                                        size="S"
                                        isDisabled={Boolean(busyKey)}
                                        onPress={() =>
                                          unlinkMutation.mutate({
                                            provider: item.provider,
                                            sourceId: item.externalId,
                                          })
                                        }
                                      >
                                        <UnLinkIcon />
                                        <Text>
                                          {isBusy
                                            ? t('games.identify.unlinking')
                                            : t('games.identify.unlinkButton')}
                                        </Text>
                                      </ActionButton>
                                    ) : (
                                      <Button
                                        size="S"
                                        variant="accent"
                                        isDisabled={Boolean(busyKey)}
                                        onPress={() =>
                                          linkMutation.mutate({
                                            provider: item.provider,
                                            sourceId: item.externalId,
                                          })
                                        }
                                      >
                                        <LinkIcon />
                                        <Text>
                                          {isBusy
                                            ? t('games.identify.linking')
                                            : t('games.identify.linkButton')}
                                        </Text>
                                      </Button>
                                    )
                                  }
                                />
                              );
                            })}
                          </ul>
                        ) : submittedSearch?.provider === prov ? (
                          <p className="games-inspector-empty">
                            {t('games.identify.noSearchMatches', {
                              query: submittedSearch.query,
                            })}
                          </p>
                        ) : null}
                      </div>
                    </TabPanel>
                  );
                })}
              </Tabs>
            </section>
          </div>
        )}
      </Content>
      <ButtonGroup>
        <Button variant="primary" onPress={onClose}>
          {t('games.common.done')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
