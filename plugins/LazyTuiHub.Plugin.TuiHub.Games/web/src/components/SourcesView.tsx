import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  AlertDialog,
  Badge,
  Button,
  DialogContainer,
  Heading,
  InlineAlert,
  StatusLight,
  Text,
} from '@react-spectrum/s2';
import CloudIcon from '@react-spectrum/s2/icons/Cloud';
import DataIcon from '@react-spectrum/s2/icons/Data';
import DeleteIcon from '@react-spectrum/s2/icons/Delete';
import FolderSearchIcon from '@react-spectrum/s2/icons/FolderSearch';
import GlobeGridIcon from '@react-spectrum/s2/icons/GlobeGrid';
import RefreshIcon from '@react-spectrum/s2/icons/Refresh';
import UserAddIcon from '@react-spectrum/s2/icons/UserAdd';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import type { GamesApi } from '../api';
import {
  extractOriginRootPath,
  formatProviderName,
  formatScannerName,
  formatSyncTime,
} from '../format';
import { formatGamesError, useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GameOriginView, GamesOverview } from '../types';

interface SourcesViewProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview;
  readonly isRssActive: boolean;
}

const headerStyle = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  flexWrap: 'wrap',
  gap: 12,
  marginBottom: 20,
});

const actionRowStyle = style({
  display: 'flex',
  alignItems: 'center',
  flexWrap: 'wrap',
  gap: 8,
});

const sectionTitleStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  marginBottom: 12,
});

export function SourcesView({ api, context, overview, isRssActive }: SourcesViewProps) {
  const { locale, t } = useGamesI18n();
  const queryClient = useQueryClient();
  const openDialog = useGamesStore((state) => state.openDialog);
  const selectConnection = useGamesStore((state) => state.selectConnection);

  const [pendingDisconnect, setPendingDisconnect] = useState<GameOriginView | null>(null);
  const [actionError, setActionError] = useState<{ error: unknown; fallback: string } | null>(null);

  const canManage = overview.permissions.canManageSources;
  const accountOrigins = overview.origins.filter((origin) => !origin.local);
  const folderOrigins = overview.origins.filter((origin) => origin.local);
  const scannersById = new Map(overview.scanners.map((scanner) => [scanner.id, scanner]));

  const invalidateLibrary = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['game'] }),
    ]);
  };

  const syncMutation = useMutation({
    mutationFn: (origin: GameOriginView) => api.syncConnection(origin.id),
    onMutate: () => setActionError(null),
    onSuccess: async (result, origin) => {
      await invalidateLibrary();
      context.notify({
        tone: 'positive',
        title: t('games.sources.syncSuccessTitle', { label: origin.label }),
        description: t('games.sources.syncSuccessDesc', { count: result.syncedCount }),
      });
    },
    onError: (error) => {
      const fallback = t('games.sources.syncFailedFallback');
      const message = formatGamesError(error, t, fallback);
      setActionError({ error, fallback });
      context.notify({
        tone: 'negative',
        title: t('games.sources.syncFailedTitle'),
        description: message,
      });
    },
  });

  const followNewsMutation = useMutation({
    mutationFn: (origin: GameOriginView) => api.followLibraryNews(origin.id, true),
    onMutate: () => setActionError(null),
    onSuccess: (result, origin) => {
      context.notify({
        tone: 'positive',
        title: t('games.sources.followNewsSuccessTitle', { label: origin.label }),
        description: t('games.sources.followNewsSuccessDesc', { count: result.followedCount }),
      });
    },
    onError: (error) => {
      const fallback = t('games.sources.followNewsFailedFallback');
      const message = formatGamesError(error, t, fallback);
      setActionError({ error, fallback });
      context.notify({
        tone: 'negative',
        title: t('games.sources.followNewsFailedTitle'),
        description: message,
      });
    },
  });

  const rescanMutation = useMutation({
    mutationFn: (origin: GameOriginView) =>
      api.scanDirectory(origin.provider, extractOriginRootPath(origin.externalId)),
    onMutate: () => setActionError(null),
    onSuccess: async (summary, origin) => {
      await invalidateLibrary();
      const unreadableCount = summary.unreadable.length;
      context.notify({
        tone: unreadableCount > 0 ? 'notice' : 'positive',
        title: t('games.sources.rescanSuccessTitle', { label: origin.label }),
        description:
          unreadableCount > 0
            ? t('games.sources.rescanFoundSkippedDesc', {
                count: summary.foundCount,
                skipped: unreadableCount,
              })
            : t('games.sources.rescanFoundDesc', { count: summary.foundCount }),
      });
    },
    onError: (error) => {
      const fallback = t('games.sources.rescanFailedFallback');
      const message = formatGamesError(error, t, fallback);
      setActionError({ error, fallback });
      context.notify({
        tone: 'negative',
        title: t('games.sources.rescanFailedTitle'),
        description: message,
      });
    },
  });

  const disconnectMutation = useMutation({
    mutationFn: (origin: GameOriginView) => api.disconnectConnection(origin.id),
    onMutate: () => setActionError(null),
    onSuccess: async (_result, origin) => {
      setPendingDisconnect(null);
      await invalidateLibrary();
      context.notify({
        tone: 'info',
        title: origin.local
          ? t('games.sources.toastRemovedTitle', { label: origin.label })
          : t('games.sources.toastDisconnectedTitle', { label: origin.label }),
        description: t('games.sources.toastDisconnectedDesc'),
      });
    },
    onError: (error) => {
      const fallback = t('games.sources.disconnectFailedFallback');
      const message = formatGamesError(error, t, fallback);
      setActionError({ error, fallback });
      context.notify({
        tone: 'negative',
        title: t('games.sources.disconnectFailedTitle'),
        description: message,
      });
    },
  });

  const busyOriginId =
    (syncMutation.isPending && syncMutation.variables?.id) ||
    (followNewsMutation.isPending && followNewsMutation.variables?.id) ||
    (rescanMutation.isPending && rescanMutation.variables?.id) ||
    (disconnectMutation.isPending && disconnectMutation.variables?.id) ||
    null;

  return (
    <div className="games-sources-view">
      <div className={headerStyle}>
        <div>
          <Heading level={2}>{t('games.sources.title')}</Heading>
          <Text>{t('games.sources.subtitle')}</Text>
        </div>
        {canManage ? (
          <div className={actionRowStyle}>
            <Button
              variant="accent"
              isDisabled={overview.providers.length === 0}
              onPress={() => openDialog({ type: 'connect-account' })}
            >
              <UserAddIcon />
              <Text>{t('games.sources.connectButton')}</Text>
            </Button>
            <Button
              variant="secondary"
              isDisabled={overview.scanners.length === 0}
              onPress={() => openDialog({ type: 'scan-directory' })}
            >
              <FolderSearchIcon />
              <Text>{t('games.sources.scanButton')}</Text>
            </Button>
          </div>
        ) : null}
      </div>

      {actionError ? (
        <InlineAlert variant="negative" styles={style({ marginBottom: 16 })}>
          <Heading>{t('games.sources.actionFailedHeading')}</Heading>
          <Text>{formatGamesError(actionError.error, t, actionError.fallback)}</Text>
        </InlineAlert>
      ) : null}

      <section className="games-sources-section" aria-label={t('games.sources.accountsAria')}>
        <div className={sectionTitleStyle}>
          <CloudIcon />
          <Heading level={3}>{t('games.sources.accountsHeading')}</Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {accountOrigins.length}
          </Badge>
        </div>

        {accountOrigins.length === 0 ? (
          <div className="games-source-empty-card">
            <Text>{t('games.sources.accountEmpty')}</Text>
            {canManage && overview.providers.length > 0 ? (
              <Button
                variant="secondary"
                size="S"
                onPress={() => openDialog({ type: 'connect-account' })}
              >
                <UserAddIcon />
                <Text>{t('games.sources.connectButton')}</Text>
              </Button>
            ) : null}
          </div>
        ) : (
          <div className="games-source-list">
            {accountOrigins.map((origin) => {
              const isBusy = busyOriginId === origin.id;
              return (
                <article key={origin.id} className="games-source-card">
                  <div className="games-source-card-main">
                    <div className="games-source-card-title-row">
                      <Badge variant="informative" fillStyle="subtle">
                        {formatProviderName(origin.provider, t)}
                      </Badge>
                      <span className="games-source-card-title">{origin.label}</span>
                      <StatusLight variant={origin.connected ? 'positive' : 'neutral'} size="S">
                        {origin.connected
                          ? t('games.sources.connected')
                          : t('games.sources.disconnectedKept')}
                      </StatusLight>
                    </div>
                    <div className="games-source-card-meta">
                      <span className="games-mono">{origin.externalId}</span>
                      <span>·</span>
                      <span className="games-tabular">
                        {t('games.sources.accountCount', { count: origin.gameCount })}
                      </span>
                      <span>·</span>
                      <span>
                        {t('games.sources.lastSync', {
                          time: formatSyncTime(origin.lastSyncTime, locale, t),
                        })}
                      </span>
                    </div>
                  </div>
                  <div className={actionRowStyle}>
                    <ActionButton
                      size="S"
                      onPress={() => selectConnection(origin.id)}
                      isDisabled={isBusy}
                    >
                      <Text>{t('games.sources.viewGames')}</Text>
                    </ActionButton>
                    {canManage ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy || !origin.connected}
                        onPress={() => syncMutation.mutate(origin)}
                      >
                        <RefreshIcon />
                        <Text>
                          {isBusy && syncMutation.isPending
                            ? t('games.sources.syncing')
                            : t('games.sources.syncAction')}
                        </Text>
                      </ActionButton>
                    ) : null}
                    {origin.hasNews && isRssActive ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => followNewsMutation.mutate(origin)}
                      >
                        <GlobeGridIcon />
                        <Text>{t('games.sources.followNewsAction')}</Text>
                      </ActionButton>
                    ) : null}
                    {canManage && origin.connected ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => setPendingDisconnect(origin)}
                      >
                        <DeleteIcon />
                        <Text>{t('games.sources.disconnectAction')}</Text>
                      </ActionButton>
                    ) : null}
                    {canManage && !origin.connected ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() =>
                          openDialog({ type: 'connect-account', defaultProvider: origin.provider })
                        }
                      >
                        <UserAddIcon />
                        <Text>{t('games.sources.reconnectAction')}</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </section>

      <section className="games-sources-section" aria-label={t('games.sources.foldersAria')}>
        <div className={sectionTitleStyle}>
          <FolderSearchIcon />
          <Heading level={3}>{t('games.sources.foldersHeading')}</Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {folderOrigins.length}
          </Badge>
        </div>

        {folderOrigins.length === 0 ? (
          <div className="games-source-empty-card">
            <Text>{t('games.sources.folderEmpty')}</Text>
            {canManage && overview.scanners.length > 0 ? (
              <Button
                variant="secondary"
                size="S"
                onPress={() => openDialog({ type: 'scan-directory' })}
              >
                <FolderSearchIcon />
                <Text>{t('games.sources.scanButton')}</Text>
              </Button>
            ) : null}
          </div>
        ) : (
          <div className="games-source-list">
            {folderOrigins.map((origin) => {
              const isBusy = busyOriginId === origin.id;
              const rootPath = extractOriginRootPath(origin.externalId);
              const scanner = scannersById.get(origin.provider);
              return (
                <article key={origin.id} className="games-source-card">
                  <div className="games-source-card-main">
                    <div className="games-source-card-title-row">
                      <Badge variant="neutral" fillStyle="subtle">
                        {scanner
                          ? formatScannerName(scanner, t)
                          : formatProviderName(origin.provider, t)}
                      </Badge>
                      <span className="games-source-card-title">{origin.label}</span>
                      <StatusLight variant={origin.connected ? 'positive' : 'neutral'} size="S">
                        {origin.connected
                          ? t('games.sources.active')
                          : t('games.sources.removedKept')}
                      </StatusLight>
                    </div>
                    <div className="games-source-card-meta">
                      <span className="games-mono">{rootPath}</span>
                      <span>·</span>
                      <span className="games-tabular">
                        {t('games.sources.accountCount', { count: origin.gameCount })}
                      </span>
                      <span>·</span>
                      <span>
                        {t('games.sources.lastScan', {
                          time: formatSyncTime(origin.lastSyncTime, locale, t),
                        })}
                      </span>
                    </div>
                  </div>
                  <div className={actionRowStyle}>
                    <ActionButton
                      size="S"
                      onPress={() => selectConnection(origin.id)}
                      isDisabled={isBusy}
                    >
                      <Text>{t('games.sources.viewGames')}</Text>
                    </ActionButton>
                    {canManage ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => rescanMutation.mutate(origin)}
                      >
                        <RefreshIcon />
                        <Text>
                          {isBusy && rescanMutation.isPending
                            ? t('games.sources.scanning')
                            : t('games.sources.rescanAction')}
                        </Text>
                      </ActionButton>
                    ) : null}
                    {origin.hasNews && isRssActive ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => followNewsMutation.mutate(origin)}
                      >
                        <GlobeGridIcon />
                        <Text>{t('games.sources.followNewsAction')}</Text>
                      </ActionButton>
                    ) : null}
                    {canManage && origin.connected ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => setPendingDisconnect(origin)}
                      >
                        <DeleteIcon />
                        <Text>{t('games.sources.removeAction')}</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </section>

      <section className="games-sources-section" aria-label={t('games.sources.offlineAria')}>
        <div className={sectionTitleStyle}>
          <DataIcon />
          <Heading level={3}>{t('games.sources.offlineHeading')}</Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {overview.offlineCatalogs.filter((item) => item.available).length} /{' '}
            {overview.offlineCatalogs.length}
          </Badge>
        </div>

        {overview.offlineCatalogs.length === 0 ? (
          <div className="games-source-empty-card">
            <Text>{t('games.sources.offlineEmpty')}</Text>
          </div>
        ) : (
          <div className="games-source-list">
            {overview.offlineCatalogs.map((catalog) => (
              <article key={catalog.providerId} className="games-source-card">
                <div className="games-source-card-main">
                  <div className="games-source-card-title-row">
                    <span className="games-source-card-title">
                      {formatProviderName(catalog.providerId, t)}
                    </span>
                    <StatusLight variant={catalog.available ? 'positive' : 'notice'} size="S">
                      {catalog.available
                        ? t('games.sources.available')
                        : t('games.sources.dbMissing')}
                    </StatusLight>
                  </div>
                  <div className="games-source-card-meta">
                    <span className="games-mono">{catalog.databasePath}</span>
                  </div>
                </div>
              </article>
            ))}
          </div>
        )}
      </section>

      <DialogContainer onDismiss={() => setPendingDisconnect(null)}>
        {pendingDisconnect ? (
          <AlertDialog
            variant="warning"
            title={
              pendingDisconnect.local
                ? t('games.sources.removeTitle', { label: pendingDisconnect.label })
                : t('games.sources.disconnectTitle', { label: pendingDisconnect.label })
            }
            primaryActionLabel={
              pendingDisconnect.local
                ? t('games.sources.removeAction')
                : t('games.sources.disconnectAction')
            }
            cancelLabel={t('games.common.cancel')}
            onCancel={() => setPendingDisconnect(null)}
            onPrimaryAction={() => disconnectMutation.mutate(pendingDisconnect)}
          >
            {pendingDisconnect.local
              ? t('games.sources.removeBody')
              : t('games.sources.disconnectBody')}
          </AlertDialog>
        ) : null}
      </DialogContainer>
    </div>
  );
}
