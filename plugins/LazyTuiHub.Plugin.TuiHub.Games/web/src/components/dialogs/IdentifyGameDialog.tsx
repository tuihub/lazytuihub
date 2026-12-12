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
import { useEffect, useRef, useState } from 'react';
import { type GamesApi, getErrorMessage } from '../../api';
import { formatProviderName } from '../../format';
import type { GameDetail, GameMetadata, GamesOverview } from '../../types';
import { CoverArt } from '../CoverArt';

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
  const queryClient = useQueryClient();
  const availableProviders = new Set(overview?.catalogProviders ?? []);
  const providerTabs = buildProviderTabs(overview?.catalogProviders ?? []);
  const defaultTab =
    providerTabs.find((prov) => availableProviders.has(prov)) ?? providerTabs[0] ?? 'steam';

  const [activeProvider, setActiveProvider] = useState<string>(defaultTab);
  const [searchText, setSearchText] = useState('');
  const [submittedSearch, setSubmittedSearch] = useState<{
    provider: string;
    query: string;
  } | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [busyKey, setBusyKey] = useState<string | null>(null);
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
    mutationFn: ({ provider, sourceId }: { provider: string; sourceId: string }) => {
      setActionError(null);
      setBusyKey(`${provider}:${sourceId}`);
      return api.linkCatalog(gameId, provider, sourceId);
    },
    onSuccess: async (updated, { provider, sourceId }) => {
      await syncAfterMutation(updated);
      context.notify({
        tone: 'positive',
        title: `Linked ${formatProviderName(provider)}:${sourceId}`,
        description: 'Metadata snapshot refreshed from catalog.',
      });
    },
    onError: (error) => {
      setActionError(getErrorMessage(error, 'Failed to link catalog entry.'));
    },
    onSettled: () => setBusyKey(null),
  });

  const unlinkMutation = useMutation({
    mutationFn: ({ provider, sourceId }: { provider: string; sourceId: string }) => {
      setActionError(null);
      setBusyKey(`${provider}:${sourceId}`);
      return api.unlinkCatalog(gameId, provider, sourceId);
    },
    onSuccess: async (updated, { provider, sourceId }) => {
      await syncAfterMutation(updated);
      context.notify({
        tone: 'info',
        title: `Unlinked ${formatProviderName(provider)}:${sourceId}`,
      });
    },
    onError: (error) => {
      setActionError(getErrorMessage(error, 'Failed to unlink catalog entry.'));
    },
    onSettled: () => setBusyKey(null),
  });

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
      <Heading slot="title">Identify / Match{detail ? ` — ${detail.entry.title}` : ''}</Heading>
      <Content>
        {detailQuery.isPending ? (
          <div className="games-dialog-loading">
            <ProgressCircle aria-label="Loading game details" isIndeterminate size="S" />
            <Text>Loading game details…</Text>
          </div>
        ) : detailQuery.isError || !detail ? (
          <InlineAlert variant="negative">
            <Heading>Could not load game</Heading>
            <Text>{getErrorMessage(detailQuery.error, 'Game details unavailable.')}</Text>
          </InlineAlert>
        ) : (
          <div className={sectionStackStyle}>
            {actionError ? (
              <InlineAlert variant="negative">
                <Heading>Catalog action failed</Heading>
                <Text>{actionError}</Text>
              </InlineAlert>
            ) : null}

            <section className="games-dialog-section">
              <div className="games-dialog-section-header">
                <h4 className={sectionHeadingStyle}>Local Clues &amp; Suggested Candidates</h4>
                {candidatesQuery.isFetching ? (
                  <ProgressCircle aria-label="Finding candidates" isIndeterminate size="S" />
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
                          {formatProviderName(item.provider)}
                        </Badge>
                        <span className="games-mono">
                          {item.location ?? `${item.label} (${item.sourceId})`}
                        </span>
                        {evidence?.engine ? <span>· {evidence.engine}</span> : null}
                        {evidence?.store ? (
                          <span>· Store: {formatProviderName(evidence.store)}</span>
                        ) : null}
                      </div>
                    );
                  })}
                </div>
              ) : (
                <p className="games-inspector-empty">
                  No local installations or online account anchors attached yet. Search a catalog
                  provider below.
                </p>
              )}

              {candidatesQuery.isError ? (
                <InlineAlert variant="notice">
                  <Heading>Could not fetch candidates</Heading>
                  <Text>{getErrorMessage(candidatesQuery.error)}</Text>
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
                            {formatProviderName(candidate.provider)}
                          </Badge>
                          <span className="games-mono">{candidate.id}</span>
                          {isLinked ? (
                            <Badge variant="positive" fillStyle="subtle" size="S">
                              Linked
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
                              <Text>{isBusy ? 'Refreshing…' : 'Refresh'}</Text>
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
                              <Text>Unlink</Text>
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
                            <Text>{isBusy ? 'Linking…' : 'Link'}</Text>
                          </Button>
                        )}
                      </div>
                    );
                  })}
                </div>
              ) : !candidatesQuery.isPending ? (
                <p className="games-inspector-empty">
                  No automatic cross-catalog candidates found from current anchors.
                </p>
              ) : null}
            </section>

            {detail.sources.length > 0 ? (
              <>
                <Divider size="S" />
                <section className="games-dialog-section">
                  <h4 className={sectionHeadingStyle}>Currently Linked Sources</h4>
                  <div className="games-candidate-list">
                    {detail.sources.map((source) => {
                      const key = `${source.provider}:${source.externalId}`;
                      const isBusy = busyKey === key;
                      return (
                        <div key={key} className="games-candidate-row">
                          <div className="games-candidate-info">
                            <Badge variant="positive" fillStyle="subtle" size="S">
                              {formatProviderName(source.provider)}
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
                              <Text>{isBusy ? 'Refreshing…' : 'Refresh'}</Text>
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
                              <Text>Unlink</Text>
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
              <h4 className={sectionHeadingStyle}>Search Provider Catalogs</h4>
              <Tabs
                aria-label="Catalog provider tabs"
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
                      {formatProviderName(prov)}
                    </Tab>
                  ))}
                </TabList>
                {providerTabs.map((prov) => (
                  <TabPanel key={prov} id={prov}>
                    <div className={searchRowStyle}>
                      <SearchField
                        aria-label={`Search ${formatProviderName(prov)}`}
                        placeholder={`Search ${formatProviderName(prov)} by title…`}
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
                        <Text>Search</Text>
                      </Button>
                    </div>

                    <div className="games-dialog-search-body">
                      {searchQuery.isFetching ? (
                        <div className="games-dialog-loading">
                          <ProgressCircle aria-label="Searching catalog" isIndeterminate size="S" />
                          <Text>Searching {formatProviderName(prov)}…</Text>
                        </div>
                      ) : searchQuery.isError ? (
                        <InlineAlert variant="notice">
                          <Heading>{formatProviderName(prov)} search unavailable</Heading>
                          <Text>{getErrorMessage(searchQuery.error)}</Text>
                        </InlineAlert>
                      ) : searchQuery.data && searchQuery.data.length > 0 ? (
                        <ul className="games-catalog-results" aria-label="Catalog search results">
                          {searchQuery.data.map((item) => {
                            const key = `${item.provider}:${item.externalId}`;
                            const isLinked = linkedKeys.has(key);
                            const isBusy = busyKey === key;
                            const devLine = item.developers?.join(', ');
                            return (
                              <li key={key} className="games-catalog-result-row">
                                <CoverArt
                                  src={item.imageUrl}
                                  title={item.title}
                                  compact
                                  className="games-catalog-thumb"
                                />
                                <div className="games-catalog-result-info">
                                  <div className="games-catalog-result-title">{item.title}</div>
                                  {item.alternativeTitle && item.alternativeTitle !== item.title ? (
                                    <div className="games-catalog-result-alt">
                                      {item.alternativeTitle}
                                    </div>
                                  ) : null}
                                  <div className="games-catalog-result-meta">
                                    <Badge variant="neutral" fillStyle="subtle" size="S">
                                      {item.externalId}
                                    </Badge>
                                    {item.releaseDate ? <span>{item.releaseDate}</span> : null}
                                    {devLine ? <span>{devLine}</span> : null}
                                  </div>
                                </div>
                                {isLinked ? (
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
                                    <Text>{isBusy ? 'Unlinking…' : 'Unlink'}</Text>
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
                                    <Text>{isBusy ? 'Linking…' : 'Link'}</Text>
                                  </Button>
                                )}
                              </li>
                            );
                          })}
                        </ul>
                      ) : submittedSearch?.provider === prov ? (
                        <p className="games-inspector-empty">
                          No catalog entries matched "{submittedSearch.query}".
                        </p>
                      ) : null}
                    </div>
                  </TabPanel>
                ))}
              </Tabs>
            </section>
          </div>
        )}
      </Content>
      <ButtonGroup>
        <Button variant="primary" onPress={onClose}>
          Done
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
