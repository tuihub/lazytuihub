import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  ProgressCircle,
  SearchField,
  Tab,
  TabList,
  TabPanel,
  Tabs,
  Text,
  TextField,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import DownloadIcon from '@react-spectrum/s2/icons/Download';
import SearchIcon from '@react-spectrum/s2/icons/Search';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useState } from 'react';
import type { GamesApi } from '../../api';
import { formatProviderName } from '../../format';
import { formatGamesError, useGamesI18n } from '../../i18n';
import { useGamesStore } from '../../store';
import type { GameMetadata, GamesOverview } from '../../types';
import { CatalogResultRow } from './CatalogResultRow';

interface AddGameDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly onClose: () => void;
}

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  paddingTop: 12,
});

const searchRowStyle = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
  flexWrap: 'wrap',
});

export function AddGameDialog({ api, context, overview, onClose }: AddGameDialogProps) {
  const { t } = useGamesI18n();
  const queryClient = useQueryClient();
  const selectGame = useGamesStore((state) => state.selectGame);

  const catalogProviders = overview?.catalogProviders ?? [];
  const [tab, setTab] = useState<'manual' | 'catalog'>('manual');
  const [title, setTitle] = useState('');
  const [manualError, setManualError] = useState<string | null>(null);

  const [provider, setProvider] = useState<string>(catalogProviders[0] ?? 'steam');
  const [catalogQuery, setCatalogQuery] = useState('');
  const [catalogResults, setCatalogResults] = useState<readonly GameMetadata[]>([]);
  const [hasSearched, setHasSearched] = useState(false);
  const [catalogError, setCatalogError] = useState<string | null>(null);

  const refreshLibrary = async (gameId: string) => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
    ]);
    selectGame(gameId, true);
  };

  const addManualMutation = useMutation({
    mutationFn: (trimmedTitle: string) => api.addGame(trimmedTitle),
    onSuccess: async (entry) => {
      await refreshLibrary(entry.id);
      context.notify({
        tone: 'positive',
        title: t('games.add.toastAddedTitle', { title: entry.title }),
        description: t('games.add.toastAddedDesc'),
      });
      onClose();
    },
    onError: (error) => {
      setManualError(formatGamesError(error, t, t('games.add.createErrorFallback')));
    },
  });

  const searchMutation = useMutation({
    mutationFn: ({ prov, q }: { prov: string; q: string }) => api.searchCatalog(prov, q),
    onSuccess: (items) => {
      setCatalogError(null);
      setHasSearched(true);
      setCatalogResults(items);
    },
    onError: (error) => {
      setHasSearched(true);
      setCatalogResults([]);
      setCatalogError(formatGamesError(error, t, t('games.add.searchErrorFallback')));
    },
  });

  const importMutation = useMutation({
    mutationFn: ({ prov, sourceId }: { prov: string; sourceId: string }) =>
      api.importCatalog(prov, sourceId),
    onMutate: () => setCatalogError(null),
    onSuccess: async (entry, { prov }) => {
      await refreshLibrary(entry.id);
      context.notify({
        tone: 'positive',
        title: t('games.add.importedTitle', { title: entry.title }),
        description: t('games.add.importedDesc', { provider: formatProviderName(prov, t) }),
      });
      onClose();
    },
    onError: (error) => {
      setCatalogError(formatGamesError(error, t, t('games.add.importErrorFallback')));
    },
  });

  const importingId = importMutation.isPending
    ? (importMutation.variables?.sourceId ?? null)
    : null;

  const handleManualSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    const trimmed = title.trim();
    if (!trimmed) {
      setManualError(t('games.add.enterTitleError'));
      return;
    }
    setManualError(null);
    addManualMutation.mutate(trimmed);
  };

  const handleCatalogSearch = () => {
    const trimmed = catalogQuery.trim();
    if (!provider || !trimmed) {
      setCatalogError(t('games.add.enterQueryError'));
      return;
    }
    setCatalogError(null);
    searchMutation.mutate({ prov: provider, q: trimmed });
  };

  return (
    <Dialog size="L">
      <Heading slot="title">{t('games.add.title')}</Heading>
      <Content>
        <Tabs
          aria-label={t('games.add.modeTabsAria')}
          selectedKey={tab}
          onSelectionChange={(key) => setTab(String(key) as 'manual' | 'catalog')}
        >
          <TabList>
            <Tab id="manual">{t('games.add.manualTab')}</Tab>
            <Tab id="catalog" isDisabled={catalogProviders.length === 0}>
              {t('games.add.catalogTab')}
            </Tab>
          </TabList>

          <TabPanel id="manual">
            <form onSubmit={handleManualSubmit} className={formStackStyle}>
              <Text>{t('games.add.manualIntro')}</Text>
              <TextField
                label={t('games.add.titleLabel')}
                placeholder={t('games.add.titlePlaceholder')}
                isRequired
                autoFocus
                value={title}
                onChange={(next) => {
                  setTitle(next);
                  if (manualError) setManualError(null);
                }}
              />
              {manualError ? (
                <InlineAlert variant="negative">
                  <Heading>{t('games.add.manualErrorHeading')}</Heading>
                  <Text>{manualError}</Text>
                </InlineAlert>
              ) : null}
            </form>
          </TabPanel>

          <TabPanel id="catalog">
            <div className={formStackStyle}>
              <Text>{t('games.add.catalogIntro')}</Text>
              <div className={searchRowStyle}>
                <Picker
                  label={t('games.add.catalogProviderLabel')}
                  selectedKey={provider}
                  onSelectionChange={(key) => {
                    if (key) {
                      setProvider(String(key));
                      setCatalogError(null);
                    }
                  }}
                  styles={style({ width: 168 })}
                >
                  {catalogProviders.map((prov) => (
                    <PickerItem key={prov} id={prov}>
                      {formatProviderName(prov, t)}
                    </PickerItem>
                  ))}
                </Picker>
                <SearchField
                  label={t('games.add.searchLabel')}
                  placeholder={t('games.add.searchPlaceholder')}
                  value={catalogQuery}
                  onChange={setCatalogQuery}
                  onSubmit={handleCatalogSearch}
                  styles={style({ flexGrow: 1, minWidth: 200 })}
                />
                <Button
                  variant="secondary"
                  isDisabled={searchMutation.isPending || !catalogQuery.trim()}
                  onPress={handleCatalogSearch}
                >
                  <SearchIcon />
                  <Text>
                    {searchMutation.isPending
                      ? t('games.common.searching')
                      : t('games.add.searchButton')}
                  </Text>
                </Button>
              </div>

              {catalogError ? (
                <InlineAlert variant="negative">
                  <Heading>{t('games.add.catalogErrorHeading')}</Heading>
                  <Text>{catalogError}</Text>
                </InlineAlert>
              ) : null}

              {searchMutation.isPending ? (
                <div className="games-dialog-loading">
                  <ProgressCircle
                    aria-label={t('games.add.searchingAria')}
                    isIndeterminate
                    size="S"
                  />
                  <Text>
                    {t('games.add.searchingProvider', {
                      provider: formatProviderName(provider, t),
                    })}
                  </Text>
                </div>
              ) : catalogResults.length > 0 ? (
                <ul
                  className="games-catalog-results"
                  aria-label={t('games.add.catalogResultsAria')}
                >
                  {catalogResults.map((item) => {
                    const isImporting = importingId === item.externalId;
                    return (
                      <CatalogResultRow
                        key={`${item.provider}:${item.externalId}`}
                        item={item}
                        action={
                          <Button
                            size="S"
                            variant="accent"
                            isDisabled={importMutation.isPending}
                            onPress={() =>
                              importMutation.mutate({
                                prov: item.provider,
                                sourceId: item.externalId,
                              })
                            }
                          >
                            <DownloadIcon />
                            <Text>
                              {isImporting ? t('games.add.importing') : t('games.add.importButton')}
                            </Text>
                          </Button>
                        }
                      />
                    );
                  })}
                </ul>
              ) : hasSearched && !catalogError ? (
                <p className="games-inspector-empty">
                  {t('games.add.catalogNoResults', {
                    provider: formatProviderName(provider, t),
                    query: catalogQuery.trim(),
                  })}
                </p>
              ) : null}
            </div>
          </TabPanel>
        </Tabs>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          {t('games.common.cancel')}
        </Button>
        {tab === 'manual' ? (
          <Button
            variant="accent"
            isDisabled={addManualMutation.isPending || !title.trim()}
            onPress={() => handleManualSubmit()}
          >
            <AddIcon />
            <Text>
              {addManualMutation.isPending ? t('games.add.adding') : t('games.add.submitButton')}
            </Text>
          </Button>
        ) : null}
      </ButtonGroup>
    </Dialog>
  );
}
