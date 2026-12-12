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
import type { GamesApi } from '../../api';
import {
  extractObservationEvidence,
  formatProviderName,
  formatShelfSummary,
  suggestSplitTitle,
} from '../../format';
import { formatGamesError, useGamesI18n } from '../../i18n';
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
  const { t } = useGamesI18n();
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
      const targetName =
        targetGames.find((g) => g.id === targetId)?.title ??
        t('games.reassign.selectedGameFallback');
      selectGame(targetId, true);
      context.notify({
        tone: 'positive',
        title: t('games.reassign.toastMovedTitle', { title: targetName }),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatGamesError(error, t, t('games.reassign.assignErrorFallback')));
    },
  });

  const splitMutation = useMutation({
    mutationFn: (title: string) => api.splitObservation(connection, evidence, title),
    onSuccess: async (entry) => {
      await invalidateAfterMove(entry.id);
      selectGame(entry.id, true);
      context.notify({
        tone: 'positive',
        title: t('games.reassign.toastSplitTitle', { title: entry.title }),
        description: t('games.reassign.toastSplitDesc'),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatGamesError(error, t, t('games.reassign.splitErrorFallback')));
    },
  });

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    setErrorMessage(null);
    if (mode === 'assign') {
      if (!selectedTargetId) {
        setErrorMessage(t('games.reassign.chooseTargetError'));
        return;
      }
      assignMutation.mutate(selectedTargetId);
      return;
    }

    const trimmed = splitTitle.trim();
    if (!trimmed) {
      setErrorMessage(t('games.reassign.enterTitleError'));
      return;
    }
    splitMutation.mutate(trimmed);
  };

  const isSubmitting = assignMutation.isPending || splitMutation.isPending;

  return (
    <Dialog size="L">
      <Heading slot="title">{t('games.reassign.title')}</Heading>
      <Content>
        <div className="games-obs-banner">
          <div className="games-obs-title-group">
            <Badge variant="informative" fillStyle="subtle" size="S">
              {formatProviderName(observation.provider, t)}
            </Badge>
            <span className="games-obs-label">{observation.label}</span>
            <Badge variant="neutral" fillStyle="outline" size="S">
              {observation.location
                ? t('games.reassign.localBadge')
                : t('games.reassign.onlineBadge')}
            </Badge>
          </div>
          <div className="games-obs-path games-mono">{evidence}</div>
          <span className="games-field-hint">
            {t('games.reassign.attachedHint', { title: gameTitle })}
          </span>
        </div>

        <Tabs
          aria-label={t('games.reassign.modeTabsAria')}
          selectedKey={mode}
          onSelectionChange={(key) => {
            setMode(String(key) as 'assign' | 'split');
            setErrorMessage(null);
          }}
          styles={style({ marginTop: 12 })}
        >
          <TabList>
            <Tab id="assign">{t('games.reassign.assignTab')}</Tab>
            <Tab id="split">{t('games.reassign.splitTab')}</Tab>
          </TabList>

          <TabPanel id="assign">
            <div className={formStackStyle}>
              <SearchField
                aria-label={t('games.reassign.searchAria')}
                placeholder={t('games.reassign.filterPlaceholder')}
                value={targetQuery}
                onChange={setTargetQuery}
              />

              {candidatesQuery.isPending ? (
                <div className="games-dialog-loading">
                  <ProgressCircle
                    aria-label={t('games.reassign.loadingAria')}
                    isIndeterminate
                    size="S"
                  />
                  <Text>{t('games.reassign.loadingText')}</Text>
                </div>
              ) : targetGames.length === 0 ? (
                <p className="games-inspector-empty">{t('games.reassign.noTargets')}</p>
              ) : (
                <div
                  className="games-target-list"
                  role="listbox"
                  aria-label={t('games.reassign.targetListAria')}
                >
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
                              ? item.providers
                                  .map((prov) => formatProviderName(prov, t))
                                  .join(' · ')
                              : formatShelfSummary(item, t)}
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
              <Text>{t('games.reassign.splitIntro', { title: gameTitle })}</Text>
              <TextField
                label={t('games.reassign.newTitleLabel')}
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
            <Heading>{t('games.reassign.actionFailedHeading')}</Heading>
            <Text>{errorMessage}</Text>
          </InlineAlert>
        ) : null}
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          {t('games.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isDisabled={isSubmitting || (mode === 'assign' ? !selectedTargetId : !splitTitle.trim())}
          onPress={() => handleSubmit()}
        >
          <MoveIcon />
          <Text>
            {isSubmitting
              ? t('games.reassign.applying')
              : mode === 'assign'
                ? t('games.reassign.assignButton')
                : t('games.reassign.splitButton')}
          </Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
