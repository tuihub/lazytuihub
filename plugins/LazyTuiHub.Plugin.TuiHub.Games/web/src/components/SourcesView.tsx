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
import { type GamesApi, getErrorMessage } from '../api';
import {
  extractOriginRootPath,
  formatProviderName,
  formatScannerLabel,
  formatSyncTime,
} from '../format';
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
  const queryClient = useQueryClient();
  const openDialog = useGamesStore((state) => state.openDialog);
  const selectConnection = useGamesStore((state) => state.selectConnection);

  const [pendingDisconnect, setPendingDisconnect] = useState<GameOriginView | null>(null);
  const [busyOriginId, setBusyOriginId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const canManage = overview.permissions.canManageSources;
  const accountOrigins = overview.origins.filter((origin) => !origin.local);
  const folderOrigins = overview.origins.filter((origin) => origin.local);

  const invalidateLibrary = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['game'] }),
    ]);
  };

  const syncMutation = useMutation({
    mutationFn: async (origin: GameOriginView) => {
      setActionError(null);
      setBusyOriginId(origin.id);
      return api.syncConnection(origin.id);
    },
    onSuccess: async (result, origin) => {
      await invalidateLibrary();
      context.notify({
        tone: 'positive',
        title: `Synced ${origin.label}`,
        description: `Updated ${result.syncedCount} library entries.`,
      });
    },
    onError: (error) => {
      const message = getErrorMessage(error, 'Failed to synchronize account.');
      setActionError(message);
      context.notify({ tone: 'negative', title: 'Sync failed', description: message });
    },
    onSettled: () => setBusyOriginId(null),
  });

  const followNewsMutation = useMutation({
    mutationFn: async (origin: GameOriginView) => {
      setActionError(null);
      setBusyOriginId(origin.id);
      return api.followLibraryNews(origin.id, true);
    },
    onSuccess: (result, origin) => {
      context.notify({
        tone: 'positive',
        title: `Following news for ${origin.label}`,
        description: `Subscribed to ${result.followedCount} game news feeds in Reader.`,
      });
    },
    onError: (error) => {
      const message = getErrorMessage(error, 'Failed to follow news feeds.');
      setActionError(message);
      context.notify({ tone: 'negative', title: 'Follow news failed', description: message });
    },
    onSettled: () => setBusyOriginId(null),
  });

  const rescanMutation = useMutation({
    mutationFn: async (origin: GameOriginView) => {
      setActionError(null);
      setBusyOriginId(origin.id);
      const root = extractOriginRootPath(origin.externalId);
      return api.scanDirectory(origin.provider, root);
    },
    onSuccess: async (summary, origin) => {
      await invalidateLibrary();
      const unreadableCount = summary.unreadable.length;
      context.notify({
        tone: unreadableCount > 0 ? 'notice' : 'positive',
        title: `Re-scanned ${origin.label}`,
        description:
          unreadableCount > 0
            ? `Found ${summary.found} games (${unreadableCount} unreadable paths skipped).`
            : `Found ${summary.found} games.`,
      });
    },
    onError: (error) => {
      const message = getErrorMessage(error, 'Folder scan failed.');
      setActionError(message);
      context.notify({ tone: 'negative', title: 'Re-scan failed', description: message });
    },
    onSettled: () => setBusyOriginId(null),
  });

  const disconnectMutation = useMutation({
    mutationFn: async (origin: GameOriginView) => {
      setActionError(null);
      setBusyOriginId(origin.id);
      return api.disconnectConnection(origin.id);
    },
    onSuccess: async (_result, origin) => {
      setPendingDisconnect(null);
      await invalidateLibrary();
      context.notify({
        tone: 'info',
        title: origin.local ? `Removed ${origin.label}` : `Disconnected ${origin.label}`,
        description: 'Existing library snapshot and metadata were preserved.',
      });
    },
    onError: (error) => {
      const message = getErrorMessage(error, 'Failed to disconnect source.');
      setActionError(message);
      context.notify({ tone: 'negative', title: 'Disconnect failed', description: message });
    },
    onSettled: () => setBusyOriginId(null),
  });

  return (
    <div className="games-sources-view">
      <div className={headerStyle}>
        <div>
          <Heading level={2}>Sources &amp; Folders</Heading>
          <Text>
            Manage connected platform accounts, local installation scanners, and offline SQLite
            metadata catalogs.
          </Text>
        </div>
        {canManage ? (
          <div className={actionRowStyle}>
            <Button
              variant="accent"
              isDisabled={overview.providers.length === 0}
              onPress={() => openDialog({ type: 'connect-account' })}
            >
              <UserAddIcon />
              <Text>Connect Account</Text>
            </Button>
            <Button
              variant="secondary"
              isDisabled={overview.scanners.length === 0}
              onPress={() => openDialog({ type: 'scan-directory' })}
            >
              <FolderSearchIcon />
              <Text>Scan Folder</Text>
            </Button>
          </div>
        ) : null}
      </div>

      {actionError ? (
        <InlineAlert variant="negative" styles={style({ marginBottom: 16 })}>
          <Heading>Source action failed</Heading>
          <Text>{actionError}</Text>
        </InlineAlert>
      ) : null}

      <section className="games-sources-section" aria-label="Connected accounts">
        <div className={sectionTitleStyle}>
          <CloudIcon />
          <Heading level={3}>Connected Accounts</Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {accountOrigins.length}
          </Badge>
        </div>

        {accountOrigins.length === 0 ? (
          <div className="games-source-empty-card">
            <Text>
              No online accounts connected yet. Connect Steam, Bangumi, or VNDB to sync your owned
              library and playtime.
            </Text>
            {canManage && overview.providers.length > 0 ? (
              <Button
                variant="secondary"
                size="S"
                onPress={() => openDialog({ type: 'connect-account' })}
              >
                <UserAddIcon />
                <Text>Connect Account</Text>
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
                        {formatProviderName(origin.provider)}
                      </Badge>
                      <span className="games-source-card-title">{origin.label}</span>
                      <StatusLight variant={origin.connected ? 'positive' : 'neutral'} size="S">
                        {origin.connected ? 'Connected' : 'Disconnected (snapshot kept)'}
                      </StatusLight>
                    </div>
                    <div className="games-source-card-meta">
                      <span className="games-mono">{origin.externalId}</span>
                      <span>·</span>
                      <span className="games-tabular">{origin.count} games</span>
                      <span>·</span>
                      <span>Last sync: {formatSyncTime(origin.lastSync, context.locale)}</span>
                    </div>
                  </div>
                  <div className={actionRowStyle}>
                    <ActionButton
                      size="S"
                      onPress={() => selectConnection(origin.id)}
                      isDisabled={isBusy}
                    >
                      <Text>View Games</Text>
                    </ActionButton>
                    {canManage ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy || !origin.connected}
                        onPress={() => syncMutation.mutate(origin)}
                      >
                        <RefreshIcon />
                        <Text>{isBusy && syncMutation.isPending ? 'Syncing…' : 'Sync'}</Text>
                      </ActionButton>
                    ) : null}
                    {origin.hasNews && isRssActive ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => followNewsMutation.mutate(origin)}
                      >
                        <GlobeGridIcon />
                        <Text>Follow News</Text>
                      </ActionButton>
                    ) : null}
                    {canManage && origin.connected ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => setPendingDisconnect(origin)}
                      >
                        <DeleteIcon />
                        <Text>Disconnect</Text>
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
                        <Text>Reconnect</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </section>

      <section className="games-sources-section" aria-label="Scanned local folders">
        <div className={sectionTitleStyle}>
          <FolderSearchIcon />
          <Heading level={3}>Scanned Folders</Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {folderOrigins.length}
          </Badge>
        </div>

        {folderOrigins.length === 0 ? (
          <div className="games-source-empty-card">
            <Text>
              No local folders scanned yet. Scan a local directory or Steam library to detect
              installed games.
            </Text>
            {canManage && overview.scanners.length > 0 ? (
              <Button
                variant="secondary"
                size="S"
                onPress={() => openDialog({ type: 'scan-directory' })}
              >
                <FolderSearchIcon />
                <Text>Scan Folder</Text>
              </Button>
            ) : null}
          </div>
        ) : (
          <div className="games-source-list">
            {folderOrigins.map((origin) => {
              const isBusy = busyOriginId === origin.id;
              const rootPath = extractOriginRootPath(origin.externalId);
              return (
                <article key={origin.id} className="games-source-card">
                  <div className="games-source-card-main">
                    <div className="games-source-card-title-row">
                      <Badge variant="neutral" fillStyle="subtle">
                        {formatScannerLabel(origin.provider)}
                      </Badge>
                      <span className="games-source-card-title">{origin.label}</span>
                      <StatusLight variant={origin.connected ? 'positive' : 'neutral'} size="S">
                        {origin.connected ? 'Active' : 'Removed (snapshot kept)'}
                      </StatusLight>
                    </div>
                    <div className="games-source-card-meta">
                      <span className="games-mono">{rootPath}</span>
                      <span>·</span>
                      <span className="games-tabular">{origin.count} games</span>
                      <span>·</span>
                      <span>Last scan: {formatSyncTime(origin.lastSync, context.locale)}</span>
                    </div>
                  </div>
                  <div className={actionRowStyle}>
                    <ActionButton
                      size="S"
                      onPress={() => selectConnection(origin.id)}
                      isDisabled={isBusy}
                    >
                      <Text>View Games</Text>
                    </ActionButton>
                    {canManage ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => rescanMutation.mutate(origin)}
                      >
                        <RefreshIcon />
                        <Text>{isBusy && rescanMutation.isPending ? 'Scanning…' : 'Re-scan'}</Text>
                      </ActionButton>
                    ) : null}
                    {origin.hasNews && isRssActive ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => followNewsMutation.mutate(origin)}
                      >
                        <GlobeGridIcon />
                        <Text>Follow News</Text>
                      </ActionButton>
                    ) : null}
                    {canManage && origin.connected ? (
                      <ActionButton
                        size="S"
                        isDisabled={isBusy}
                        onPress={() => setPendingDisconnect(origin)}
                      >
                        <DeleteIcon />
                        <Text>Remove</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </section>

      <section className="games-sources-section" aria-label="Offline SQLite catalogs">
        <div className={sectionTitleStyle}>
          <DataIcon />
          <Heading level={3}>Offline SQLite Catalogs</Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {overview.offlineCatalogs.filter((item) => item.available).length} /{' '}
            {overview.offlineCatalogs.length}
          </Badge>
        </div>

        {overview.offlineCatalogs.length === 0 ? (
          <div className="games-source-empty-card">
            <Text>No offline catalog providers are active in this workspace.</Text>
          </div>
        ) : (
          <div className="games-source-list">
            {overview.offlineCatalogs.map((catalog) => (
              <article key={catalog.providerId} className="games-source-card">
                <div className="games-source-card-main">
                  <div className="games-source-card-title-row">
                    <span className="games-source-card-title">
                      {formatProviderName(catalog.providerId)}
                    </span>
                    <StatusLight variant={catalog.available ? 'positive' : 'notice'} size="S">
                      {catalog.available ? 'Available' : 'Database file not found'}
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
                ? `Remove "${pendingDisconnect.label}"?`
                : `Disconnect "${pendingDisconnect.label}"?`
            }
            primaryActionLabel={pendingDisconnect.local ? 'Remove' : 'Disconnect'}
            cancelLabel="Cancel"
            onCancel={() => setPendingDisconnect(null)}
            onPrimaryAction={() => disconnectMutation.mutate(pendingDisconnect)}
          >
            {pendingDisconnect.local
              ? 'This disables automatic tracking for this folder while keeping your existing game library snapshot and manual edits intact.'
              : 'Stored account credentials will be cleared, while your existing synced game snapshot, playtime history, and manual edits stay preserved.'}
          </AlertDialog>
        ) : null}
      </DialogContainer>
    </div>
  );
}
