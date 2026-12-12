import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Badge,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  ProgressCircle,
  SearchField,
  Tab,
  TabList,
  TabPanel,
  Tabs,
  Text,
  TextField,
} from '@react-spectrum/s2';
import MoveIcon from '@react-spectrum/s2/icons/Move';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useState } from 'react';
import { type GamesApi, getErrorMessage } from '../../api';
import { extractObservationEvidence, formatProviderName, suggestSplitTitle } from '../../format';
import { useGamesStore } from '../../store';
import type { GameAvailability } from '../../types';
import { CoverArt } from '../CoverArt';

interface ReassignObservationDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly gameId: string;
  readonly gameTitle: string;
  readonly observation: GameAvailability;
  readonly onClose: () => void;
}

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  paddingTop: 12,
});

export function ReassignObservationDialog({
  api,
  context,
  gameId,
  gameTitle,
  observation,
  onClose,
}: ReassignObservationDialogProps) {
  const queryClient = useQueryClient();
  const selectGame = useGamesStore((state) => state.selectGame);

  const connection = observation.origin;
  const evidence = extractObservationEvidence(observation);

  const [mode, setMode] = useState<'assign' | 'split'>('assign');
  const [targetQuery, setTargetQuery] = useState('');
  const [selectedTargetId, setSelectedTargetId] = useState<string | null>(null);
  const [splitTitle, setSplitTitle] = useState(() => suggestSplitTitle(observation, gameTitle));
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const candidatesQuery = useQuery({
    queryKey: ['reassign-targets', targetQuery],
    queryFn: ({ signal }) =>
      api.getShelf(
        {
          query: targetQuery,
          category: null,
          provider: null,
          scope: 'All',
          sort: 'Title',
          connection: null,
        },
        signal,
      ),
    enabled: mode === 'assign',
  });

  const targetGames = (candidatesQuery.data ?? []).filter((item) => item.id !== gameId);

  const invalidateAfterMove = async (nextGameId: string) => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['game', gameId] }),
      queryClient.invalidateQueries({ queryKey: ['game', nextGameId] }),
    ]);
  };

  const assignMutation = useMutation({
    mutationFn: (targetId: string) => api.assignObservation(connection, evidence, targetId),
    onSuccess: async (_result, targetId) => {
      await invalidateAfterMove(targetId);
      const targetName = targetGames.find((g) => g.id === targetId)?.title ?? 'selected game';
      selectGame(targetId, true);
      context.notify({
        tone: 'positive',
        title: `Moved observation to "${targetName}"`,
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(getErrorMessage(error, 'Failed to reassign observation.'));
    },
  });

  const splitMutation = useMutation({
    mutationFn: (title: string) => api.splitObservation(connection, evidence, title),
    onSuccess: async (entry) => {
      await invalidateAfterMove(entry.id);
      selectGame(entry.id, true);
      context.notify({
        tone: 'positive',
        title: `Split into "${entry.title}"`,
        description: 'Created a standalone game for this observation.',
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(getErrorMessage(error, 'Failed to split observation.'));
    },
  });

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    setErrorMessage(null);
    if (mode === 'assign') {
      if (!selectedTargetId) {
        setErrorMessage('Choose an existing game to receive this observation.');
        return;
      }
      assignMutation.mutate(selectedTargetId);
      return;
    }

    const trimmed = splitTitle.trim();
    if (!trimmed) {
      setErrorMessage('Enter a title for the new standalone game.');
      return;
    }
    splitMutation.mutate(trimmed);
  };

  const isSubmitting = assignMutation.isPending || splitMutation.isPending;

  return (
    <Dialog size="L">
      <Heading slot="title">Reassign or Split Observation</Heading>
      <Content>
        <div className="games-obs-banner">
          <div className="games-obs-title-group">
            <Badge variant="informative" fillStyle="subtle" size="S">
              {formatProviderName(observation.provider)}
            </Badge>
            <span className="games-obs-label">{observation.label}</span>
            <Badge variant="neutral" fillStyle="outline" size="S">
              {observation.location ? 'Local installation' : 'Online account record'}
            </Badge>
          </div>
          <div className="games-obs-path games-mono">{evidence}</div>
          <span className="games-field-hint">
            Currently attached to "{gameTitle}". Changes apply only to this record.
          </span>
        </div>

        <Tabs
          aria-label="Reassign mode"
          selectedKey={mode}
          onSelectionChange={(key) => {
            setMode(String(key) as 'assign' | 'split');
            setErrorMessage(null);
          }}
          styles={style({ marginTop: 12 })}
        >
          <TabList>
            <Tab id="assign">Assign to Existing Game</Tab>
            <Tab id="split">Split into New Game</Tab>
          </TabList>

          <TabPanel id="assign">
            <div className={formStackStyle}>
              <SearchField
                aria-label="Search target games"
                placeholder="Filter existing library games…"
                value={targetQuery}
                onChange={setTargetQuery}
              />

              {candidatesQuery.isPending ? (
                <div className="games-dialog-loading">
                  <ProgressCircle aria-label="Loading games" isIndeterminate size="S" />
                  <Text>Loading games…</Text>
                </div>
              ) : targetGames.length === 0 ? (
                <p className="games-inspector-empty">
                  No other games match your search. Switch to "Split into New Game" to create a
                  separate entry.
                </p>
              ) : (
                <div className="games-target-list" role="listbox" aria-label="Target games">
                  {targetGames.map((item) => {
                    const selected = selectedTargetId === item.id;
                    return (
                      <button
                        key={item.id}
                        type="button"
                        role="option"
                        aria-selected={selected}
                        className={`games-target-row ${selected ? 'games-target-row-selected' : ''}`}
                        onClick={() => {
                          setSelectedTargetId(item.id);
                          if (errorMessage) setErrorMessage(null);
                        }}
                      >
                        <CoverArt
                          src={item.coverUri}
                          title={item.title}
                          compact
                          className="games-table-thumb"
                        />
                        <div className="games-target-info">
                          <span className="games-target-title">{item.title}</span>
                          <span className="games-target-meta">
                            {item.providers.length > 0
                              ? item.providers.map(formatProviderName).join(' · ')
                              : item.summary}
                          </span>
                        </div>
                      </button>
                    );
                  })}
                </div>
              )}
            </div>
          </TabPanel>

          <TabPanel id="split">
            <form onSubmit={handleSubmit} className={formStackStyle}>
              <Text>
                Move this observation into its own standalone game entry without modifying other
                records on "{gameTitle}".
              </Text>
              <TextField
                label="New game title"
                isRequired
                value={splitTitle}
                onChange={(next) => {
                  setSplitTitle(next);
                  if (errorMessage) setErrorMessage(null);
                }}
              />
            </form>
          </TabPanel>
        </Tabs>

        {errorMessage ? (
          <InlineAlert variant="negative" styles={style({ marginTop: 12 })}>
            <Heading>Action failed</Heading>
            <Text>{errorMessage}</Text>
          </InlineAlert>
        ) : null}
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          Cancel
        </Button>
        <Button
          variant="accent"
          isDisabled={isSubmitting || (mode === 'assign' ? !selectedTargetId : !splitTitle.trim())}
          onPress={() => handleSubmit()}
        >
          <MoveIcon />
          <Text>
            {isSubmitting
              ? 'Applying…'
              : mode === 'assign'
                ? 'Assign Observation'
                : 'Split into New Game'}
          </Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
