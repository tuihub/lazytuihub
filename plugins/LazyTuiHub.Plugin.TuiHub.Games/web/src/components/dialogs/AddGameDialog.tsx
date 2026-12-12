import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Badge,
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
import { type GamesApi, getErrorMessage } from '../../api';
import { formatProviderName } from '../../format';
import { useGamesStore } from '../../store';
import type { GameMetadata, GamesOverview } from '../../types';
import { CoverArt } from '../CoverArt';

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
  const [importingId, setImportingId] = useState<string | null>(null);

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
        title: `Added "${entry.title}"`,
        description: 'You can now identify a catalog match or edit metadata in the inspector.',
      });
      onClose();
    },
    onError: (error) => {
      setManualError(getErrorMessage(error, 'Failed to create game entry.'));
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
      setCatalogError(getErrorMessage(error, 'Catalog search failed.'));
    },
  });

  const importMutation = useMutation({
    mutationFn: ({ prov, sourceId }: { prov: string; sourceId: string }) => {
      setImportingId(sourceId);
      setCatalogError(null);
      return api.importCatalog(prov, sourceId);
    },
    onSuccess: async (entry) => {
      await refreshLibrary(entry.id);
      context.notify({
        tone: 'positive',
        title: `Imported "${entry.title}"`,
        description: `Linked metadata from ${formatProviderName(provider)}.`,
      });
      onClose();
    },
    onError: (error) => {
      setCatalogError(getErrorMessage(error, 'Failed to import catalog entry.'));
    },
    onSettled: () => setImportingId(null),
  });

  const handleManualSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    const trimmed = title.trim();
    if (!trimmed) {
      setManualError('Enter a game title to create an entry.');
      return;
    }
    setManualError(null);
    addManualMutation.mutate(trimmed);
  };

  const handleCatalogSearch = () => {
    const trimmed = catalogQuery.trim();
    if (!provider || !trimmed) {
      setCatalogError('Choose a catalog provider and enter a search query.');
      return;
    }
    setCatalogError(null);
    searchMutation.mutate({ prov: provider, q: trimmed });
  };

  return (
    <Dialog size="L">
      <Heading slot="title">Add Game</Heading>
      <Content>
        <Tabs
          aria-label="Add game mode"
          selectedKey={tab}
          onSelectionChange={(key) => setTab(String(key) as 'manual' | 'catalog')}
        >
          <TabList>
            <Tab id="manual">Manual Entry</Tab>
            <Tab id="catalog" isDisabled={catalogProviders.length === 0}>
              Import from Catalog
            </Tab>
          </TabList>

          <TabPanel id="manual">
            <form onSubmit={handleManualSubmit} className={formStackStyle}>
              <Text>
                Create a game entry in your personal library. You can link catalog metadata or local
                installations afterward.
              </Text>
              <TextField
                label="Game title"
                placeholder="e.g., Hollow Knight"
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
                  <Heading>Could not add game</Heading>
                  <Text>{manualError}</Text>
                </InlineAlert>
              ) : null}
            </form>
          </TabPanel>

          <TabPanel id="catalog">
            <div className={formStackStyle}>
              <Text>
                Search an active catalog provider and import a game directly with its metadata
                attached.
              </Text>
              <div className={searchRowStyle}>
                <Picker
                  label="Catalog provider"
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
                      {formatProviderName(prov)}
                    </PickerItem>
                  ))}
                </Picker>
                <SearchField
                  label="Search catalog"
                  placeholder="Title, original name, or keyword…"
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
                  <Text>{searchMutation.isPending ? 'Searching…' : 'Search'}</Text>
                </Button>
              </div>

              {catalogError ? (
                <InlineAlert variant="negative">
                  <Heading>Catalog error</Heading>
                  <Text>{catalogError}</Text>
                </InlineAlert>
              ) : null}

              {searchMutation.isPending ? (
                <div className="games-dialog-loading">
                  <ProgressCircle aria-label="Searching catalog" isIndeterminate size="S" />
                  <Text>Searching {formatProviderName(provider)}…</Text>
                </div>
              ) : catalogResults.length > 0 ? (
                <ul className="games-catalog-results" aria-label="Catalog search results">
                  {catalogResults.map((item) => {
                    const isImporting = importingId === item.externalId;
                    const devLine = item.developers?.join(', ');
                    return (
                      <li
                        key={`${item.provider}:${item.externalId}`}
                        className="games-catalog-result-row"
                      >
                        <CoverArt
                          src={item.imageUrl}
                          title={item.title}
                          compact
                          className="games-catalog-thumb"
                        />
                        <div className="games-catalog-result-info">
                          <div className="games-catalog-result-title">{item.title}</div>
                          {item.alternativeTitle && item.alternativeTitle !== item.title ? (
                            <div className="games-catalog-result-alt">{item.alternativeTitle}</div>
                          ) : null}
                          <div className="games-catalog-result-meta">
                            <Badge variant="neutral" fillStyle="subtle" size="S">
                              {item.externalId}
                            </Badge>
                            {item.releaseDate ? <span>{item.releaseDate}</span> : null}
                            {devLine ? <span>{devLine}</span> : null}
                          </div>
                        </div>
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
                          <Text>{isImporting ? 'Importing…' : 'Import'}</Text>
                        </Button>
                      </li>
                    );
                  })}
                </ul>
              ) : hasSearched && !catalogError ? (
                <p className="games-inspector-empty">
                  No results found in {formatProviderName(provider)} for "{catalogQuery.trim()}".
                </p>
              ) : null}
            </div>
          </TabPanel>
        </Tabs>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          Cancel
        </Button>
        {tab === 'manual' ? (
          <Button
            variant="accent"
            isDisabled={addManualMutation.isPending || !title.trim()}
            onPress={() => handleManualSubmit()}
          >
            <AddIcon />
            <Text>{addManualMutation.isPending ? 'Adding…' : 'Add Game'}</Text>
          </Button>
        ) : null}
      </ButtonGroup>
    </Dialog>
  );
}
