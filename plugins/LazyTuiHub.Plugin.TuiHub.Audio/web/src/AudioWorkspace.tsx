import type {
  ColorScheme,
  PluginMediaTrack,
  PluginMountContext,
} from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Button,
  DialogContainer,
  Picker,
  PickerItem,
  SearchField,
  SegmentedControl,
  SegmentedControlItem,
  Text,
} from '@react-spectrum/s2';
import Add from '@react-spectrum/s2/icons/Add';
import AudioWave from '@react-spectrum/s2/icons/AudioWave';
import Cloud from '@react-spectrum/s2/icons/Cloud';
import Delete from '@react-spectrum/s2/icons/Delete';
import Edit from '@react-spectrum/s2/icons/Edit';
import FolderAdd from '@react-spectrum/s2/icons/FolderAdd';
import Heart from '@react-spectrum/s2/icons/Heart';
import HeartFilled from '@react-spectrum/s2/icons/HeartFilled';
import Link from '@react-spectrum/s2/icons/Link';
import MagicWand from '@react-spectrum/s2/icons/MagicWand';
import Play from '@react-spectrum/s2/icons/Play';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useDeferredValue, useEffect, useMemo, useState, useSyncExternalStore } from 'react';
import { createAudioApi, type EditAudioWorkInput, formatTimeClock } from './api';
import {
  CatalogMatchDialog,
  ConnectAudioAccountDialog,
  EditAudioWorkDialog,
  NewPlaylistDialog,
  ScanAudioDialog,
} from './components/AudioDialogs';
import { ScriptReaderPane } from './components/ScriptReaderPane';
import { formatAudioError, useAudioI18n } from './i18n';
import { buildAudioHref, parseAudioRoute } from './routing';
import { useAudioStore } from './store';
import type {
  AudioPlaylistInfo,
  AudioScope,
  AudioSortKey,
  AudioTrackView,
  AudioWorkDetail,
} from './types';

interface AudioWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

export function AudioWorkspace({ context, colorScheme }: AudioWorkspaceProps) {
  const { t } = useAudioI18n();
  const queryClient = useQueryClient();
  const api = useMemo(() => createAudioApi(context.api), [context.api]);

  const navSnapshot = useSyncExternalStore(
    (listener) => context.navigation.subscribe(listener),
    () => `${context.navigation.path}?${context.navigation.searchParams.toString()}`,
  );
  const route = useMemo(() => {
    const queryIdx = navSnapshot.indexOf('?');
    const pathPart = queryIdx >= 0 ? navSnapshot.slice(0, queryIdx) : navSnapshot;
    const queryPart = queryIdx >= 0 ? navSnapshot.slice(queryIdx + 1) : '';
    return parseAudioRoute(pathPart, new URLSearchParams(queryPart));
  }, [navSnapshot]);

  const mediaSnapshot = useSyncExternalStore(
    (listener) => context.media.state.subscribe(listener),
    () => context.media.state.get(),
  );

  const sort = useAudioStore((s) => s.sort);
  const setSort = useAudioStore((s) => s.setSort);

  const [searchText, setSearchText] = useState('');
  const deferredSearch = useDeferredValue(searchText);
  const [categoryFilter, setCategoryFilter] = useState<string | null>(null);
  const [circleFilter, setCircleFilter] = useState<string | null>(null);
  const [actorFilter, setActorFilter] = useState<string | null>(null);
  const [playlistFilter, setPlaylistFilter] = useState<string | null>(null);
  const [selectedVariantByWork, setSelectedVariantByWork] = useState<Record<string, string>>({});

  const [scanOpen, setScanOpen] = useState(false);
  const [connectOpen, setConnectOpen] = useState(false);
  const [editOpen, setEditOpen] = useState(false);
  const [catalogOpen, setCatalogOpen] = useState(false);
  const [playlistOpen, setPlaylistOpen] = useState(false);

  useEffect(() => {
    return context.events.subscribe('audio.changed', () => {
      void queryClient.invalidateQueries({ queryKey: ['audio-overview'] });
      void queryClient.invalidateQueries({ queryKey: ['audio-works'] });
      void queryClient.invalidateQueries({ queryKey: ['audio-detail'] });
    });
  }, [context.events, queryClient]);

  const overviewQuery = useQuery({
    queryKey: ['audio-overview'],
    queryFn: () => api.inspectLibrary(),
  });

  const worksQuery = useQuery({
    queryKey: [
      'audio-works',
      route.scope,
      deferredSearch,
      categoryFilter,
      circleFilter,
      actorFilter,
      playlistFilter,
      sort,
    ],
    enabled: route.scope !== 'origins',
    queryFn: () =>
      api.queryWorks({
        query: deferredSearch,
        scope: route.scope,
        category: categoryFilter,
        circle: circleFilter,
        voiceActor: actorFilter,
        tag: null,
        originId: null,
        gameId: null,
        playlistId: playlistFilter,
        sort,
      }),
  });

  const works = worksQuery.data ?? [];
  const activeWorkId = route.workId ?? works[0]?.id ?? null;

  const detailQuery = useQuery({
    queryKey: ['audio-detail', activeWorkId],
    enabled: Boolean(activeWorkId) && route.scope !== 'origins',
    queryFn: () => api.inspectWork(activeWorkId as string),
  });

  const detail = detailQuery.data ?? null;
  const activeVariantKey = detail
    ? (selectedVariantByWork[detail.summary.id] ??
      detail.summary.preferredVariant ??
      detail.variants[0]?.key ??
      'default')
    : 'default';

  const visibleTracks = useMemo(() => {
    if (!detail) {
      return [];
    }
    const matching = detail.tracks.filter((track) => track.variantKey === activeVariantKey);
    return matching.length > 0 ? matching : detail.tracks;
  }, [detail, activeVariantKey]);

  const tracksByDisc = useMemo(() => {
    const map = new Map<number, AudioTrackView[]>();
    for (const track of visibleTracks) {
      const list = map.get(track.discNumber) ?? [];
      list.push(track);
      map.set(track.discNumber, list);
    }
    return [...map.entries()].sort((a, b) => a[0] - b[0]);
  }, [visibleTracks]);

  const refreshAll = async () => {
    await queryClient.invalidateQueries({ queryKey: ['audio-overview'] });
    await queryClient.invalidateQueries({ queryKey: ['audio-works'] });
    await queryClient.invalidateQueries({ queryKey: ['audio-detail'] });
  };

  const buildSingleMediaTrack = (
    workDetail: AudioWorkDetail,
    track: AudioTrackView,
    isLastTrack: boolean,
    resumeTrackId?: string,
    resumePosSec?: number,
  ): PluginMediaTrack => {
    const workHref = `/plugins/${context.pluginId}/${context.pageId}/all?work=${encodeURIComponent(workDetail.summary.id)}`;
    const subtitle =
      workDetail.summary.circle || workDetail.summary.composer || workDetail.summary.title;

    return {
      id: track.id,
      title: track.title,
      subtitle: `${workDetail.summary.title} · ${subtitle}`,
      coverUrl: workDetail.summary.coverUri || null,
      streamUrl: track.streamUri,
      startSec: track.isCueVirtual ? track.clipStartSec : undefined,
      endSec:
        track.isCueVirtual && track.clipEndSec > track.clipStartSec ? track.clipEndSec : undefined,
      initialPositionSec:
        resumeTrackId && track.id === resumeTrackId && resumePosSec ? resumePosSec : undefined,
      targetHref: workHref,
      onReportProgress: (positionSec, trackCompleted) => {
        const workCompleted = trackCompleted && isLastTrack;
        void api
          .recordProgress(
            workDetail.summary.id,
            track.id,
            track.variantKey,
            positionSec,
            workCompleted,
          )
          .catch(() => {});
      },
    };
  };

  const buildMediaQueue = (
    workDetail: AudioWorkDetail,
    tracks: readonly AudioTrackView[],
    resumeTrackId?: string,
    resumePosSec?: number,
  ): PluginMediaTrack[] =>
    tracks.map((track, idx) =>
      buildSingleMediaTrack(
        workDetail,
        track,
        idx === tracks.length - 1,
        resumeTrackId,
        resumePosSec,
      ),
    );

  const playFromTrack = (trackIndex: number) => {
    if (!detail || visibleTracks.length === 0) {
      return;
    }
    const queue = buildMediaQueue(detail, visibleTracks);
    context.media.playQueue(queue, trackIndex);
  };

  const resumeWork = () => {
    if (!detail || visibleTracks.length === 0) {
      return;
    }
    const progress = detail.summary.progress;
    if (!progress || progress.completed) {
      playFromTrack(0);
      return;
    }
    const variantTracks = detail.tracks.filter((tr) => tr.variantKey === progress.variantKey);
    const list = variantTracks.length > 0 ? variantTracks : visibleTracks;
    const idx = Math.max(
      0,
      list.findIndex((tr) => tr.id === progress.trackId),
    );
    const queue = buildMediaQueue(detail, list, progress.trackId, progress.positionSec);
    context.media.playQueue(queue, idx);
  };

  const handlePlayPlaylist = async (playlist: AudioPlaylistInfo) => {
    if (playlist.trackIds.length === 0) {
      context.notify({ tone: 'info', title: t('audio.toast.playlistEmpty') });
      return;
    }
    try {
      const matchingWorks = await api.queryWorks({
        query: '',
        scope: 'all',
        category: null,
        circle: null,
        voiceActor: null,
        tag: null,
        originId: null,
        gameId: null,
        playlistId: playlist.id,
        sort: 'recent',
      });
      const details = await Promise.all(matchingWorks.map((w) => api.inspectWork(w.id)));
      const trackLookup = new Map<string, { detail: AudioWorkDetail; track: AudioTrackView }>();
      for (const item of details) {
        for (const tr of item.tracks) {
          trackLookup.set(tr.id, { detail: item, track: tr });
        }
      }
      const orderedEntries = playlist.trackIds
        .map((id) => trackLookup.get(id))
        .filter((entry): entry is { detail: AudioWorkDetail; track: AudioTrackView } =>
          Boolean(entry?.track.streamUri),
        );
      if (orderedEntries.length === 0) {
        context.notify({ tone: 'info', title: t('audio.toast.playlistEmpty') });
        return;
      }
      const queue = orderedEntries.map((entry, idx) =>
        buildSingleMediaTrack(entry.detail, entry.track, idx === orderedEntries.length - 1),
      );
      context.media.playQueue(queue, 0);
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const navigateScope = (nextScope: AudioScope, workId: string | null = null) => {
    setPlaylistFilter(null);
    context.navigation.navigate(buildAudioHref(nextScope, workId));
  };

  const selectWork = (workId: string) => {
    context.navigation.navigate(buildAudioHref(route.scope, workId), { replace: true });
  };

  const handleScan = async (scanner: string, rootPath: string, label: string) => {
    const res = await api.scanOrigin(scanner, rootPath, label);
    await refreshAll();
    context.notify({
      tone: 'positive',
      title: t('audio.toast.scanComplete', {
        works: res.worksAffected,
        tracks: res.tracksIndexed,
      }),
    });
  };

  const handleConnectAccount = async (providerId: string, secret: string) => {
    const res = await api.connectAccount(providerId, secret);
    await refreshAll();
    context.notify({
      tone: 'positive',
      title: t('audio.toast.connected', { count: res.syncedCount }),
    });
  };

  const handleSyncConnection = async (connectionId: string) => {
    try {
      const res = await api.syncConnection(connectionId);
      await refreshAll();
      context.notify({
        tone: 'positive',
        title: t('audio.toast.synced', { count: res.syncedCount }),
      });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const handleDisconnectConnection = async (connectionId: string) => {
    try {
      await api.disconnectConnection(connectionId);
      await refreshAll();
      context.notify({ tone: 'info', title: t('audio.toast.disconnected') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const handleRemoveOrigin = async (originId: string) => {
    try {
      await api.removeOrigin(originId);
      await refreshAll();
      context.notify({ tone: 'info', title: t('audio.toast.originRemoved') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const handleEdit = async (input: EditAudioWorkInput) => {
    await api.editWork(input);
    await refreshAll();
    context.notify({ tone: 'positive', title: t('audio.toast.saved') });
  };

  const handleFillWork = async () => {
    if (!detail) {
      return;
    }
    try {
      const res = await api.fillWork(detail.summary.id);
      await refreshAll();
      context.notify({
        tone: res.linkedCount > 0 ? 'positive' : 'info',
        title:
          res.linkedCount > 0
            ? t('audio.toast.filled', { count: res.linkedCount })
            : t('audio.toast.fillNone'),
      });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const handleToggleFavorite = async () => {
    if (!detail) {
      return;
    }
    try {
      await api.editWork({
        workId: detail.summary.id,
        favorite: !detail.summary.favorite,
      });
      await refreshAll();
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const handleLinkCatalog = async (providerId: string, externalId: string) => {
    if (!detail) {
      return;
    }
    await api.linkCatalog(detail.summary.id, providerId, externalId);
    await refreshAll();
    context.notify({ tone: 'positive', title: t('audio.toast.linked') });
  };

  const handleUnlinkCatalog = async (providerId: string, externalId: string) => {
    if (!detail) {
      return;
    }
    try {
      await api.unlinkCatalog(detail.summary.id, providerId, externalId);
      await refreshAll();
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const handleCreatePlaylist = async (name: string, description: string) => {
    const initialTracks = detail ? visibleTracks.map((tr) => tr.id) : [];
    await api.savePlaylist(null, name, description, initialTracks);
    await refreshAll();
    context.notify({ tone: 'positive', title: t('audio.toast.playlistSaved') });
  };

  const handleDeletePlaylist = async (playlistId: string) => {
    try {
      await api.removePlaylist(playlistId);
      if (playlistFilter === playlistId) {
        setPlaylistFilter(null);
      }
      await refreshAll();
      context.notify({ tone: 'info', title: t('audio.toast.playlistRemoved') });
    } catch (err) {
      context.notify({ tone: 'negative', title: formatAudioError(err, t) });
    }
  };

  const overview = overviewQuery.data;
  const counts = overview?.scopeCounts;
  const localOrigins = useMemo(
    () => (overview?.origins ?? []).filter((o) => o.local),
    [overview?.origins],
  );
  const onlineOrigins = useMemo(
    () => (overview?.origins ?? []).filter((o) => !o.local),
    [overview?.origins],
  );
  const hasFilters = Boolean(
    searchText.trim() || categoryFilter || circleFilter || actorFilter || playlistFilter,
  );

  const scopes: Array<{ id: AudioScope; label: string; count?: number }> = [
    { id: 'all', label: t('audio.scope.all'), count: counts?.all },
    { id: 'continue', label: t('audio.scope.continue'), count: counts?.continueListening },
    { id: 'local', label: t('audio.scope.local'), count: counts?.local },
    { id: 'online', label: t('audio.scope.online'), count: counts?.online },
    { id: 'needs-match', label: t('audio.scope.needsMatch'), count: counts?.needsMatch },
    { id: 'favorites', label: t('audio.scope.favorites'), count: counts?.favorites },
    { id: 'origins', label: t('audio.scope.origins'), count: overview?.origins.length },
  ];

  return (
    <div className="aud-workspace" data-color-scheme={colorScheme}>
      <nav className="aud-sidebar" aria-label={t('audio.title')}>
        <div className="aud-sidebar-scroll">
          <div>
            <div className="aud-section-title">{t('audio.section.library')}</div>
            <div className="aud-nav-list">
              {scopes.map((scope) => (
                <button
                  key={scope.id}
                  type="button"
                  className="aud-nav-item"
                  data-active={route.scope === scope.id && !playlistFilter}
                  onClick={() => navigateScope(scope.id)}
                >
                  <span className="aud-nav-label">{scope.label}</span>
                  {scope.count !== undefined ? (
                    <span className="aud-nav-count">{scope.count}</span>
                  ) : null}
                </button>
              ))}
            </div>
          </div>

          {overview && overview.categories.length > 0 ? (
            <div>
              <div className="aud-section-title">{t('audio.section.categories')}</div>
              <div className="aud-chip-wrap">
                {overview.categories.map((cat) => (
                  <button
                    key={cat}
                    type="button"
                    className="aud-chip"
                    data-active={categoryFilter === cat}
                    onClick={() => setCategoryFilter((prev) => (prev === cat ? null : cat))}
                  >
                    {cat}
                  </button>
                ))}
              </div>
            </div>
          ) : null}

          {overview && overview.playlists.length > 0 ? (
            <div>
              <div className="aud-section-title">{t('audio.section.playlists')}</div>
              <div className="aud-nav-list">
                {overview.playlists.map((pl) => (
                  <div key={pl.id} className="aud-playlist-row">
                    <button
                      type="button"
                      className="aud-nav-item"
                      data-active={playlistFilter === pl.id}
                      onClick={() => setPlaylistFilter((prev) => (prev === pl.id ? null : pl.id))}
                    >
                      <span className="aud-nav-label">{pl.displayName}</span>
                      <span className="aud-nav-count">{pl.trackIds.length}</span>
                    </button>
                    <ActionButton
                      isQuiet
                      size="S"
                      aria-label={t('audio.action.playPlaylist')}
                      onPress={() => void handlePlayPlaylist(pl)}
                    >
                      <Play />
                    </ActionButton>
                    {overview.permissions.canEdit ? (
                      <ActionButton
                        isQuiet
                        size="S"
                        aria-label={t('audio.action.remove')}
                        onPress={() => void handleDeletePlaylist(pl.id)}
                      >
                        <Delete />
                      </ActionButton>
                    ) : null}
                  </div>
                ))}
              </div>
            </div>
          ) : null}

          {overview && overview.circles.length > 0 ? (
            <div>
              <div className="aud-section-title">{t('audio.section.circles')}</div>
              <div className="aud-chip-wrap">
                {overview.circles.map((circle) => (
                  <button
                    key={circle}
                    type="button"
                    className="aud-chip"
                    data-active={circleFilter === circle}
                    onClick={() => setCircleFilter((prev) => (prev === circle ? null : circle))}
                  >
                    {circle}
                  </button>
                ))}
              </div>
            </div>
          ) : null}

          {overview && overview.voiceActors.length > 0 ? (
            <div>
              <div className="aud-section-title">{t('audio.section.cast')}</div>
              <div className="aud-chip-wrap">
                {overview.voiceActors.map((actor) => (
                  <button
                    key={actor}
                    type="button"
                    className="aud-chip"
                    data-active={actorFilter === actor}
                    onClick={() => setActorFilter((prev) => (prev === actor ? null : actor))}
                  >
                    {actor}
                  </button>
                ))}
              </div>
            </div>
          ) : null}
        </div>

        <div className="aud-sidebar-footer">
          {overview?.permissions.canManageOrigins ? (
            <Button variant="accent" onPress={() => setScanOpen(true)}>
              <FolderAdd />
              <Text>{t('audio.action.scanFolder')}</Text>
            </Button>
          ) : null}
          {overview?.permissions.canManageOrigins && overview.accountProviders.length > 0 ? (
            <Button variant="secondary" onPress={() => setConnectOpen(true)}>
              <Cloud />
              <Text>{t('audio.action.connectAccount')}</Text>
            </Button>
          ) : null}
          {overview?.permissions.canEdit ? (
            <Button variant="secondary" onPress={() => setPlaylistOpen(true)}>
              <Add />
              <Text>{t('audio.action.newPlaylist')}</Text>
            </Button>
          ) : null}
        </div>
      </nav>

      <main className="aud-center">
        {route.scope === 'origins' ? (
          <div className="aud-scroll">
            <section className="aud-origin-section">
              <div
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  gap: 10,
                  flexWrap: 'wrap',
                }}
              >
                <h2 style={{ margin: 0, fontSize: 17 }}>{t('audio.section.localFolders')}</h2>
                {overview?.permissions.canManageOrigins ? (
                  <Button variant="accent" size="S" onPress={() => setScanOpen(true)}>
                    <FolderAdd />
                    <Text>{t('audio.action.scanFolder')}</Text>
                  </Button>
                ) : null}
              </div>
              {localOrigins.length > 0 ? (
                localOrigins.map((origin) => (
                  <div key={origin.id} className="aud-origin-card">
                    <div style={{ minWidth: 0 }}>
                      <div style={{ fontWeight: 600, fontSize: 14 }}>{origin.label}</div>
                      <div className="aud-mono" style={{ color: 'var(--aud-muted)' }}>
                        {origin.rootPath}
                      </div>
                      <div style={{ fontSize: 12, color: 'var(--aud-muted)', marginTop: 4 }}>
                        {`${origin.scanner} · ${t('audio.origins.works', { count: origin.workCount })}`}
                      </div>
                    </div>
                    <div style={{ display: 'flex', gap: 6, flexShrink: 0 }}>
                      <ActionButton
                        size="S"
                        onPress={() =>
                          void handleScan(origin.scanner, origin.rootPath, origin.label)
                        }
                      >
                        <Refresh />
                        <Text>{t('audio.action.refresh')}</Text>
                      </ActionButton>
                      <ActionButton size="S" onPress={() => void handleRemoveOrigin(origin.id)}>
                        <Delete />
                        <Text>{t('audio.action.remove')}</Text>
                      </ActionButton>
                    </div>
                  </div>
                ))
              ) : (
                <div style={{ fontSize: 13, color: 'var(--aud-muted)', padding: '6px 2px' }}>
                  {t('audio.origins.empty')}
                </div>
              )}
            </section>

            <section className="aud-origin-section">
              <div
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  gap: 10,
                  flexWrap: 'wrap',
                }}
              >
                <h2 style={{ margin: 0, fontSize: 17 }}>{t('audio.section.onlineAccounts')}</h2>
                {overview?.permissions.canManageOrigins && overview.accountProviders.length > 0 ? (
                  <Button variant="secondary" size="S" onPress={() => setConnectOpen(true)}>
                    <Cloud />
                    <Text>{t('audio.action.connectAccount')}</Text>
                  </Button>
                ) : null}
              </div>
              {onlineOrigins.length > 0 ? (
                onlineOrigins.map((conn) => (
                  <div key={conn.id} className="aud-origin-card">
                    <div style={{ minWidth: 0 }}>
                      <div
                        style={{
                          display: 'flex',
                          alignItems: 'center',
                          gap: 8,
                          flexWrap: 'wrap',
                        }}
                      >
                        <span style={{ fontWeight: 600, fontSize: 14 }}>{conn.label}</span>
                        <Badge variant={conn.connected ? 'positive' : 'neutral'}>
                          {conn.connected
                            ? t('audio.badge.connected')
                            : t('audio.badge.disconnected')}
                        </Badge>
                      </div>
                      <div style={{ fontSize: 12, color: 'var(--aud-muted)', marginTop: 4 }}>
                        {`${conn.scanner}${conn.externalId ? ` (${conn.externalId})` : ''} · ${t('audio.origins.works', { count: conn.workCount })}`}
                      </div>
                    </div>
                    <div style={{ display: 'flex', gap: 6, flexShrink: 0 }}>
                      {conn.connected ? (
                        <>
                          <ActionButton size="S" onPress={() => void handleSyncConnection(conn.id)}>
                            <Refresh />
                            <Text>{t('audio.action.sync')}</Text>
                          </ActionButton>
                          <ActionButton
                            size="S"
                            onPress={() => void handleDisconnectConnection(conn.id)}
                          >
                            <Text>{t('audio.action.disconnect')}</Text>
                          </ActionButton>
                        </>
                      ) : null}
                      <ActionButton size="S" onPress={() => void handleRemoveOrigin(conn.id)}>
                        <Delete />
                        <Text>{t('audio.action.remove')}</Text>
                      </ActionButton>
                    </div>
                  </div>
                ))
              ) : (
                <div style={{ fontSize: 13, color: 'var(--aud-muted)', padding: '6px 2px' }}>
                  {t('audio.origins.accountsEmpty')}
                </div>
              )}
            </section>

            <section className="aud-origin-section">
              <h2 style={{ margin: 0, fontSize: 17 }}>{t('audio.section.catalogs')}</h2>
              {overview && overview.catalogs.length > 0 ? (
                overview.catalogs.map((cat) => (
                  <div key={cat.providerId} className="aud-origin-card">
                    <div style={{ minWidth: 0 }}>
                      <div
                        style={{
                          display: 'flex',
                          alignItems: 'center',
                          gap: 8,
                          flexWrap: 'wrap',
                        }}
                      >
                        <span style={{ fontWeight: 600, fontSize: 14 }}>{cat.displayName}</span>
                        <Badge variant={cat.available ? 'positive' : 'notice'}>
                          {cat.available ? t('audio.badge.ready') : t('audio.badge.unavailable')}
                        </Badge>
                        {cat.supportsCodeLookup ? (
                          <Badge variant="informative">{t('audio.badge.codeLookup')}</Badge>
                        ) : null}
                      </div>
                      {cat.detail ? (
                        <div style={{ fontSize: 12, color: 'var(--aud-muted)', marginTop: 4 }}>
                          {cat.detail}
                        </div>
                      ) : null}
                    </div>
                  </div>
                ))
              ) : (
                <div style={{ fontSize: 13, color: 'var(--aud-muted)', padding: '6px 2px' }}>
                  {t('audio.origins.catalogsEmpty')}
                </div>
              )}
            </section>
          </div>
        ) : (
          <>
            <div className="aud-toolbar">
              <SearchField
                aria-label={t('audio.searchPlaceholder')}
                placeholder={t('audio.searchPlaceholder')}
                value={searchText}
                onChange={setSearchText}
              />
              <Picker
                aria-label="Sort"
                selectedKey={sort}
                onSelectionChange={(key) => {
                  if (typeof key === 'string') {
                    setSort(key as AudioSortKey);
                  }
                }}
              >
                <PickerItem id="recent">{t('audio.sort.recent')}</PickerItem>
                <PickerItem id="played">{t('audio.sort.played')}</PickerItem>
                <PickerItem id="title">{t('audio.sort.title')}</PickerItem>
                <PickerItem id="rating">{t('audio.sort.rating')}</PickerItem>
                <PickerItem id="duration">{t('audio.sort.duration')}</PickerItem>
              </Picker>
              {hasFilters ? (
                <ActionButton
                  isQuiet
                  size="S"
                  onPress={() => {
                    setSearchText('');
                    setCategoryFilter(null);
                    setCircleFilter(null);
                    setActorFilter(null);
                    setPlaylistFilter(null);
                  }}
                >
                  <Text>{t('audio.action.clearFilters')}</Text>
                </ActionButton>
              ) : null}
            </div>

            {works.length === 0 ? (
              <div className="aud-empty">
                <strong style={{ fontSize: 16, color: 'var(--aud-text)' }}>
                  {hasFilters ? t('audio.empty.filteredTitle') : t('audio.empty.title')}
                </strong>
                <span>{hasFilters ? t('audio.empty.filteredBody') : t('audio.empty.body')}</span>
                {hasFilters ? (
                  <Button
                    variant="secondary"
                    onPress={() => {
                      setSearchText('');
                      setCategoryFilter(null);
                      setCircleFilter(null);
                      setActorFilter(null);
                      setPlaylistFilter(null);
                    }}
                  >
                    {t('audio.action.clearFilters')}
                  </Button>
                ) : overview?.permissions.canManageOrigins ? (
                  <Button variant="accent" onPress={() => setScanOpen(true)}>
                    <FolderAdd />
                    <Text>{t('audio.action.scanFolder')}</Text>
                  </Button>
                ) : null}
              </div>
            ) : (
              <div className="aud-split">
                <div className="aud-shelf-pane">
                  <div className="aud-shelf-grid">
                    {works.map((work) => (
                      <button
                        key={work.id}
                        type="button"
                        className="aud-work-card"
                        data-selected={activeWorkId === work.id}
                        onClick={() => selectWork(work.id)}
                      >
                        <div className="aud-cover-square">
                          {work.coverUri ? (
                            <img src={work.coverUri} alt={work.title} loading="lazy" />
                          ) : (
                            <AudioWave />
                          )}
                          <div className="aud-cover-badges">
                            {work.category ? (
                              <span className="aud-pill">{work.category}</span>
                            ) : (
                              <span />
                            )}
                            {work.releaseCode ? (
                              <span className="aud-pill">{work.releaseCode}</span>
                            ) : null}
                          </div>
                        </div>
                        <div className="aud-work-meta">
                          <div className="aud-work-title" title={work.title}>
                            {work.title}
                          </div>
                          <div className="aud-work-sub">
                            <span>
                              {work.circle ||
                                work.composer ||
                                (work.hasLocal
                                  ? `${work.trackCount} tracks`
                                  : t('audio.badge.online'))}
                            </span>
                            <span>
                              {work.totalDurationSec > 0
                                ? formatTimeClock(work.totalDurationSec)
                                : ''}
                            </span>
                          </div>
                        </div>
                      </button>
                    ))}
                  </div>
                </div>

                <div className="aud-detail-pane">
                  {detail ? (
                    <section className="aud-work-detail" aria-label={detail.summary.title}>
                      <div className="aud-hero">
                        <div className="aud-hero-cover">
                          {detail.summary.coverUri ? (
                            <img src={detail.summary.coverUri} alt={detail.summary.title} />
                          ) : (
                            <AudioWave />
                          )}
                        </div>
                        <div className="aud-hero-info">
                          <div
                            style={{
                              display: 'flex',
                              flexWrap: 'wrap',
                              gap: 6,
                              alignItems: 'center',
                            }}
                          >
                            {detail.summary.category ? (
                              <Badge variant="accent">{detail.summary.category}</Badge>
                            ) : null}
                            {detail.summary.releaseCode ? (
                              <Badge variant="neutral">{detail.summary.releaseCode}</Badge>
                            ) : null}
                            {detail.summary.gameTitle ? (
                              <Badge variant="informative">{detail.summary.gameTitle}</Badge>
                            ) : null}
                            {detail.summary.needsMatch ? (
                              <Badge variant="notice">{t('audio.badge.needsMatch')}</Badge>
                            ) : null}
                            {detail.summary.hasLossless ? (
                              <Badge variant="positive">{t('audio.track.lossless')}</Badge>
                            ) : null}
                            {detail.summary.hasScript ? (
                              <Badge variant="informative">{t('audio.track.scriptBadge')}</Badge>
                            ) : null}
                          </div>
                          <h2 style={{ margin: 0, fontSize: 18 }}>{detail.summary.title}</h2>
                          {detail.summary.altTitle ? (
                            <div style={{ fontSize: 13, color: 'var(--aud-muted)' }}>
                              {detail.summary.altTitle}
                            </div>
                          ) : null}
                          <div style={{ fontSize: 12, color: 'var(--aud-muted)' }}>
                            {[
                              detail.summary.circle,
                              detail.summary.composer,
                              detail.summary.released,
                            ]
                              .filter(Boolean)
                              .join(' · ')}
                          </div>
                          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, marginTop: 4 }}>
                            <Button
                              variant="accent"
                              size="S"
                              isDisabled={visibleTracks.length === 0}
                              onPress={() => playFromTrack(0)}
                            >
                              <Play />
                              <Text>{t('audio.action.playWork')}</Text>
                            </Button>
                            {detail.summary.progress &&
                            !detail.summary.progress.completed &&
                            visibleTracks.length > 0 ? (
                              <Button variant="secondary" size="S" onPress={resumeWork}>
                                <Text>
                                  {`${t('audio.action.resume')} (${formatTimeClock(detail.summary.progress.positionSec)})`}
                                </Text>
                              </Button>
                            ) : null}
                            {detail.canEdit ? (
                              <>
                                <ActionButton size="S" onPress={() => void handleToggleFavorite()}>
                                  {detail.summary.favorite ? <HeartFilled /> : <Heart />}
                                  <Text>
                                    {detail.summary.favorite
                                      ? t('audio.action.unfavorite')
                                      : t('audio.action.favorite')}
                                  </Text>
                                </ActionButton>
                                <ActionButton size="S" onPress={() => setEditOpen(true)}>
                                  <Edit />
                                  <Text>{t('audio.action.edit')}</Text>
                                </ActionButton>
                                {overview && overview.catalogs.length > 0 ? (
                                  <>
                                    <ActionButton size="S" onPress={() => void handleFillWork()}>
                                      <MagicWand />
                                      <Text>{t('audio.action.autoFill')}</Text>
                                    </ActionButton>
                                    <ActionButton size="S" onPress={() => setCatalogOpen(true)}>
                                      <Link />
                                      <Text>{t('audio.action.matchCatalog')}</Text>
                                    </ActionButton>
                                  </>
                                ) : null}
                              </>
                            ) : null}
                          </div>
                        </div>
                      </div>

                      {detail.variants.length > 1 ? (
                        <div
                          style={{
                            display: 'flex',
                            alignItems: 'center',
                            gap: 10,
                            flexWrap: 'wrap',
                          }}
                        >
                          <span
                            style={{ fontSize: 12, color: 'var(--aud-muted)', fontWeight: 600 }}
                          >
                            {t('audio.variant.label')}
                          </span>
                          <SegmentedControl
                            selectedKey={activeVariantKey}
                            onSelectionChange={(key) => {
                              if (typeof key === 'string') {
                                setSelectedVariantByWork((prev) => ({
                                  ...prev,
                                  [detail.summary.id]: key,
                                }));
                              }
                            }}
                          >
                            {detail.variants.map((variant) => (
                              <SegmentedControlItem key={variant.key} id={variant.key}>
                                {`${variant.label} (${variant.trackCount})`}
                              </SegmentedControlItem>
                            ))}
                          </SegmentedControl>
                        </div>
                      ) : null}

                      {visibleTracks.length === 0 ? (
                        <div
                          style={{ fontSize: 13, color: 'var(--aud-muted)', padding: '8px 2px' }}
                        >
                          {t('audio.track.onlineOnly')}
                        </div>
                      ) : (
                        <div className="aud-track-list">
                          {tracksByDisc.map(([discNum, discTracks]) => (
                            <div key={discNum}>
                              {tracksByDisc.length > 1 ? (
                                <div className="aud-disc-header">
                                  {t('audio.disc.header', { disc: discNum })}
                                </div>
                              ) : null}
                              {discTracks.map((track) => {
                                const flatIdx = visibleTracks.findIndex((tr) => tr.id === track.id);
                                const isCurrent = mediaSnapshot.currentTrack?.id === track.id;
                                return (
                                  <button
                                    key={track.id}
                                    type="button"
                                    className="aud-track-row"
                                    data-playing={isCurrent}
                                    onClick={() => playFromTrack(Math.max(0, flatIdx))}
                                  >
                                    <span className="aud-track-num">
                                      {isCurrent && mediaSnapshot.playing ? '▶' : track.trackNumber}
                                    </span>
                                    <span className="aud-track-main">
                                      <span className="aud-track-title" title={track.title}>
                                        {track.title}
                                      </span>
                                      <span className="aud-track-badges">
                                        {track.isCueVirtual ? (
                                          <span className="aud-tag-mini">
                                            {t('audio.track.cueBadge')}
                                          </span>
                                        ) : null}
                                        {track.scriptAttachmentId ? (
                                          <span className="aud-tag-mini">
                                            {t('audio.track.scriptBadge')}
                                          </span>
                                        ) : null}
                                        <span className="aud-tag-mini">{track.format}</span>
                                      </span>
                                    </span>
                                    <span className="aud-track-dur">
                                      {formatTimeClock(track.durationSec)}
                                    </span>
                                  </button>
                                );
                              })}
                            </div>
                          ))}
                        </div>
                      )}
                    </section>
                  ) : null}
                </div>
              </div>
            )}
          </>
        )}
      </main>

      {route.scope !== 'origins' ? (
        <ScriptReaderPane
          detail={detail}
          mediaSnapshot={mediaSnapshot}
          onInspectScript={(attachmentId) => api.inspectScript(attachmentId)}
          onSeek={(sec) => context.media.seek(sec)}
          onUnlinkCatalog={(prov, extId) => void handleUnlinkCatalog(prov, extId)}
        />
      ) : null}

      <DialogContainer onDismiss={() => setScanOpen(false)}>
        {scanOpen && overview ? (
          <ScanAudioDialog
            context={context}
            scanners={overview.scanners}
            onSubmit={handleScan}
            onClose={() => setScanOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setConnectOpen(false)}>
        {connectOpen && overview && overview.accountProviders.length > 0 ? (
          <ConnectAudioAccountDialog
            providers={overview.accountProviders}
            onSubmit={handleConnectAccount}
            onClose={() => setConnectOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setEditOpen(false)}>
        {editOpen && detail ? (
          <EditAudioWorkDialog
            detail={detail}
            onSubmit={handleEdit}
            onClose={() => setEditOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setCatalogOpen(false)}>
        {catalogOpen && detail && overview ? (
          <CatalogMatchDialog
            catalogs={overview.catalogs}
            initialQuery={detail.summary.releaseCode || detail.summary.title}
            onSearch={(prov, q) => api.searchCatalog(prov, q)}
            onLink={handleLinkCatalog}
            onClose={() => setCatalogOpen(false)}
          />
        ) : null}
      </DialogContainer>

      <DialogContainer onDismiss={() => setPlaylistOpen(false)}>
        {playlistOpen ? (
          <NewPlaylistDialog
            onSubmit={handleCreatePlaylist}
            onClose={() => setPlaylistOpen(false)}
          />
        ) : null}
      </DialogContainer>
    </div>
  );
}
