import type { PluginApiClient } from '@lazytuihub/plugin-contract';
import type {
  AudioAttachmentView,
  AudioCatalogCandidate,
  AudioCatalogLinkView,
  AudioConnectionSyncResult,
  AudioFillResult,
  AudioOriginInfo,
  AudioOverview,
  AudioPlaylistInfo,
  AudioProgressView,
  AudioQueryParams,
  AudioScanResult,
  AudioTrackView,
  AudioVariantView,
  AudioWorkDetail,
  AudioWorkObservationView,
  AudioWorkSummary,
  InspectedScript,
} from './types';

export function parseProtoDurationSec(value: string | number | null | undefined): number {
  if (typeof value === 'number' && Number.isFinite(value)) {
    return Math.max(0, value);
  }
  if (typeof value === 'string') {
    const trimmed = value.trim().replace(/s$/i, '');
    const parsed = Number.parseFloat(trimmed);
    if (Number.isFinite(parsed)) {
      return Math.max(0, parsed);
    }
  }
  return 0;
}

export function formatProtoDuration(seconds: number): string {
  const safe = Number.isFinite(seconds) && seconds > 0 ? seconds : 0;
  return `${safe.toFixed(3)}s`;
}

export function formatTimeClock(seconds: number): string {
  const safe = Number.isFinite(seconds) && seconds > 0 ? Math.floor(seconds) : 0;
  const hrs = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  const secs = safe % 60;
  if (hrs > 0) {
    return `${hrs}:${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
  }
  return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
}

interface RawOrigin {
  id?: string;
  scanner?: string;
  rootPath?: string;
  label?: string;
  lastSyncTime?: string | null;
  workCount?: number;
  local?: boolean;
  connected?: boolean;
  externalId?: string;
}

interface RawPlaylist {
  id?: string;
  displayName?: string;
  description?: string;
  trackIds?: string[];
  updateTime?: string;
}

interface RawProgress {
  trackId?: string;
  variantKey?: string;
  position?: string;
  completed?: boolean;
  lastPlayTime?: string;
}

interface RawWorkSummary {
  id?: string;
  category?: string;
  title?: string;
  altTitle?: string;
  releaseCode?: string;
  circle?: string;
  composer?: string;
  voiceActors?: string[];
  released?: string;
  tags?: string[];
  favorite?: boolean;
  rating?: number;
  preferredVariant?: string;
  variants?: string[];
  trackCount?: number;
  totalDuration?: string;
  hasLossless?: boolean;
  hasScript?: boolean;
  coverUri?: string;
  progress?: RawProgress | null;
  present?: boolean;
  createTime?: string;
  gameId?: string;
  gameTitle?: string;
  hasLocal?: boolean;
  hasOnline?: boolean;
  needsMatch?: boolean;
}

interface RawWorkDetail {
  summary?: RawWorkSummary;
  notes?: string;
  rootPath?: string;
  canEdit?: boolean;
  variants?: Array<{
    key?: string;
    label?: string;
    trackCount?: number;
    totalDuration?: string;
    lossless?: boolean;
  }>;
  tracks?: Array<{
    id?: string;
    variantKey?: string;
    discNumber?: number;
    trackNumber?: number;
    title?: string;
    artist?: string;
    format?: string;
    bitrateKbps?: number;
    sampleRateHz?: number;
    lossless?: boolean;
    duration?: string;
    isCueVirtual?: boolean;
    clipStart?: string;
    clipEnd?: string;
    filePath?: string;
    scriptAttachmentId?: string;
    streamUri?: string;
  }>;
  attachments?: Array<{
    id?: string;
    kind?: string;
    title?: string;
    format?: string;
    trackId?: string;
    sizeBytes?: number | string;
    fileUri?: string;
  }>;
  catalogLinks?: Array<{
    providerId?: string;
    externalId?: string;
    title?: string;
    sourceUri?: string;
    released?: string;
  }>;
  observations?: Array<{
    connectionId?: string;
    local?: boolean;
    provider?: string;
    externalId?: string;
    rootPath?: string;
    status?: string;
    label?: string;
    present?: boolean;
  }>;
  overriddenFields?: string[];
}

function mapOrigin(raw: RawOrigin): AudioOriginInfo {
  return {
    id: raw.id ?? '',
    scanner: raw.scanner ?? 'discover',
    rootPath: raw.rootPath ?? '',
    label: raw.label ?? '',
    lastSyncTime: raw.lastSyncTime ?? null,
    workCount: raw.workCount ?? 0,
    local: raw.local ?? true,
    connected: raw.connected ?? true,
    externalId: raw.externalId ?? '',
  };
}

function mapPlaylist(raw: RawPlaylist): AudioPlaylistInfo {
  return {
    id: raw.id ?? '',
    displayName: raw.displayName ?? '',
    description: raw.description ?? '',
    trackIds: raw.trackIds ?? [],
    updateTime: raw.updateTime ?? '',
  };
}

function mapProgress(raw: RawProgress | null | undefined): AudioProgressView | null {
  if (!raw?.trackId) {
    return null;
  }
  return {
    trackId: raw.trackId,
    variantKey: raw.variantKey ?? 'default',
    positionSec: parseProtoDurationSec(raw.position),
    completed: Boolean(raw.completed),
    lastPlayTime: raw.lastPlayTime ?? '',
  };
}

function mapSummary(raw: RawWorkSummary): AudioWorkSummary {
  return {
    id: raw.id ?? '',
    category: raw.category ?? '',
    title: raw.title ?? '',
    altTitle: raw.altTitle ?? '',
    releaseCode: raw.releaseCode ?? '',
    circle: raw.circle ?? '',
    composer: raw.composer ?? '',
    voiceActors: raw.voiceActors ?? [],
    released: raw.released ?? '',
    tags: raw.tags ?? [],
    favorite: Boolean(raw.favorite),
    rating: raw.rating ?? 0,
    preferredVariant: raw.preferredVariant ?? 'default',
    variants: raw.variants ?? [],
    trackCount: raw.trackCount ?? 0,
    totalDurationSec: parseProtoDurationSec(raw.totalDuration),
    hasLossless: Boolean(raw.hasLossless),
    hasScript: Boolean(raw.hasScript),
    coverUri: raw.coverUri ?? '',
    progress: mapProgress(raw.progress),
    present: Boolean(raw.present),
    createTime: raw.createTime ?? '',
    gameId: raw.gameId ?? '',
    gameTitle: raw.gameTitle ?? '',
    hasLocal: Boolean(raw.hasLocal),
    hasOnline: Boolean(raw.hasOnline),
    needsMatch: Boolean(raw.needsMatch),
  };
}

function mapDetail(raw: RawWorkDetail): AudioWorkDetail {
  const variants: AudioVariantView[] = (raw.variants ?? []).map((v) => ({
    key: v.key ?? 'default',
    label: v.label ?? 'Default',
    trackCount: v.trackCount ?? 0,
    totalDurationSec: parseProtoDurationSec(v.totalDuration),
    lossless: Boolean(v.lossless),
  }));
  const tracks: AudioTrackView[] = (raw.tracks ?? []).map((t) => ({
    id: t.id ?? '',
    variantKey: t.variantKey ?? 'default',
    discNumber: t.discNumber ?? 1,
    trackNumber: t.trackNumber ?? 1,
    title: t.title ?? '',
    artist: t.artist ?? '',
    format: t.format ?? '',
    bitrateKbps: t.bitrateKbps ?? 0,
    sampleRateHz: t.sampleRateHz ?? 0,
    lossless: Boolean(t.lossless),
    durationSec: parseProtoDurationSec(t.duration),
    isCueVirtual: Boolean(t.isCueVirtual),
    clipStartSec: parseProtoDurationSec(t.clipStart),
    clipEndSec: parseProtoDurationSec(t.clipEnd),
    filePath: t.filePath ?? '',
    scriptAttachmentId: t.scriptAttachmentId ?? '',
    streamUri: t.streamUri ?? '',
  }));
  const attachments: AudioAttachmentView[] = (raw.attachments ?? []).map((a) => ({
    id: a.id ?? '',
    kind: a.kind ?? 'booklet',
    title: a.title ?? '',
    format: a.format ?? '',
    trackId: a.trackId ?? '',
    sizeBytes: typeof a.sizeBytes === 'number' ? a.sizeBytes : Number(a.sizeBytes ?? 0) || 0,
    fileUri: a.fileUri ?? '',
  }));
  const catalogLinks: AudioCatalogLinkView[] = (raw.catalogLinks ?? []).map((c) => ({
    providerId: c.providerId ?? '',
    externalId: c.externalId ?? '',
    title: c.title ?? '',
    sourceUri: c.sourceUri ?? '',
    released: c.released ?? '',
  }));
  const observations: AudioWorkObservationView[] = (raw.observations ?? []).map((o) => ({
    connectionId: o.connectionId ?? '',
    local: Boolean(o.local),
    provider: o.provider ?? '',
    externalId: o.externalId ?? '',
    rootPath: o.rootPath ?? '',
    status: o.status ?? '',
    label: o.label ?? '',
    present: Boolean(o.present),
  }));

  return {
    summary: mapSummary(raw.summary ?? {}),
    notes: raw.notes ?? '',
    rootPath: raw.rootPath ?? '',
    canEdit: Boolean(raw.canEdit),
    variants,
    tracks,
    attachments,
    catalogLinks,
    observations,
    overriddenFields: raw.overriddenFields ?? [],
  };
}

export interface EditAudioWorkInput {
  readonly workId: string;
  readonly title?: string;
  readonly altTitle?: string;
  readonly category?: string;
  readonly releaseCode?: string;
  readonly circle?: string;
  readonly composer?: string;
  readonly released?: string;
  readonly updateVoiceActors?: boolean;
  readonly voiceActors?: readonly string[];
  readonly updateTags?: boolean;
  readonly tags?: readonly string[];
  readonly favorite?: boolean;
  readonly rating?: number;
  readonly preferredVariant?: string;
  readonly notes?: string;
  readonly updateGameLink?: boolean;
  readonly gameId?: string;
  readonly gameTitle?: string;
}

export function createAudioApi(api: PluginApiClient) {
  return {
    async inspectLibrary(): Promise<AudioOverview> {
      const data = await api.fetchJson<{
        permissions?: { canEdit?: boolean; canManageOrigins?: boolean };
        scanners?: Array<{ id?: string; displayName?: string; description?: string }>;
        origins?: RawOrigin[];
        catalogs?: Array<{
          providerId?: string;
          displayName?: string;
          available?: boolean;
          detail?: string;
          supportsCodeLookup?: boolean;
        }>;
        accountProviders?: Array<{
          id?: string;
          displayName?: string;
          loginUri?: string;
          usesToken?: boolean;
          credentialLabel?: string;
        }>;
        playlists?: RawPlaylist[];
        scopeCounts?: {
          all?: number;
          continueListening?: number;
          local?: number;
          online?: number;
          needsMatch?: number;
          favorites?: number;
        };
        categories?: string[];
        circles?: string[];
        voiceActors?: string[];
        tags?: string[];
      }>('v1/audio:inspect');

      return {
        permissions: {
          canEdit: Boolean(data.permissions?.canEdit),
          canManageOrigins: Boolean(data.permissions?.canManageOrigins),
        },
        scanners: (data.scanners ?? []).map((s) => ({
          id: s.id ?? '',
          displayName: s.displayName ?? '',
          description: s.description ?? '',
        })),
        origins: (data.origins ?? []).map(mapOrigin),
        catalogs: (data.catalogs ?? []).map((c) => ({
          providerId: c.providerId ?? '',
          displayName: c.displayName ?? '',
          available: Boolean(c.available),
          detail: c.detail ?? '',
          supportsCodeLookup: Boolean(c.supportsCodeLookup),
        })),
        accountProviders: (data.accountProviders ?? []).map((p) => ({
          id: p.id ?? '',
          displayName: p.displayName ?? '',
          signInPage: p.loginUri ?? '',
          usesToken: Boolean(p.usesToken),
          credentialLabel: p.credentialLabel ?? '',
        })),
        playlists: (data.playlists ?? []).map(mapPlaylist),
        scopeCounts: {
          all: data.scopeCounts?.all ?? 0,
          continueListening: data.scopeCounts?.continueListening ?? 0,
          local: data.scopeCounts?.local ?? 0,
          online: data.scopeCounts?.online ?? 0,
          needsMatch: data.scopeCounts?.needsMatch ?? 0,
          favorites: data.scopeCounts?.favorites ?? 0,
        },
        categories: data.categories ?? [],
        circles: data.circles ?? [],
        voiceActors: data.voiceActors ?? [],
        tags: data.tags ?? [],
      };
    },

    async queryWorks(params: AudioQueryParams): Promise<AudioWorkSummary[]> {
      const search = new URLSearchParams();
      if (params.query.trim()) {
        search.set('query', params.query.trim());
      }
      if (params.scope !== 'origins') {
        search.set('scope', params.scope);
      }
      if (params.category) {
        search.set('category', params.category);
      }
      if (params.circle) {
        search.set('circle', params.circle);
      }
      if (params.voiceActor) {
        search.set('voice_actor', params.voiceActor);
      }
      if (params.tag) {
        search.set('tag', params.tag);
      }
      if (params.originId) {
        search.set('origin_id', params.originId);
      }
      if (params.gameId) {
        search.set('game_id', params.gameId);
      }
      if (params.playlistId) {
        search.set('playlist_id', params.playlistId);
      }
      search.set('sort', params.sort);
      const data = await api.fetchJson<{ works?: RawWorkSummary[] }>(
        `v1/works:query?${search.toString()}`,
      );
      return (data.works ?? []).map(mapSummary);
    },

    async inspectWork(workId: string): Promise<AudioWorkDetail> {
      const data = await api.fetchJson<{ detail?: RawWorkDetail }>(
        `v1/works/${encodeURIComponent(workId)}:inspectAudioWork`,
      );
      return mapDetail(data.detail ?? {});
    },

    async scanOrigin(scanner: string, rootPath: string, label: string): Promise<AudioScanResult> {
      const data = await api.fetchJson<{
        origin?: RawOrigin;
        worksAffected?: number;
        tracksIndexed?: number;
        unreadablePaths?: string[];
      }>('v1/origins:scanAudioOrigin', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ scanner, rootPath, label }),
      });
      return {
        origin: mapOrigin(data.origin ?? {}),
        worksAffected: data.worksAffected ?? 0,
        tracksIndexed: data.tracksIndexed ?? 0,
        unreadablePaths: data.unreadablePaths ?? [],
      };
    },

    async removeOrigin(originId: string): Promise<void> {
      await api.fetchJson(`v1/origins/${encodeURIComponent(originId)}:removeAudioOrigin`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({}),
      });
    },

    async connectAccount(providerId: string, secret: string): Promise<AudioConnectionSyncResult> {
      const data = await api.fetchJson<{ connection?: RawOrigin; syncedCount?: number }>(
        'v1/connections:connectAudioAccount',
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ providerId, secret }),
        },
      );
      return {
        connection: mapOrigin(data.connection ?? {}),
        syncedCount: data.syncedCount ?? 0,
      };
    },

    async syncConnection(connectionId: string): Promise<AudioConnectionSyncResult> {
      const data = await api.fetchJson<{ connection?: RawOrigin; syncedCount?: number }>(
        `v1/connections/${encodeURIComponent(connectionId)}:syncAudioConnection`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({}),
        },
      );
      return {
        connection: mapOrigin(data.connection ?? {}),
        syncedCount: data.syncedCount ?? 0,
      };
    },

    async disconnectConnection(connectionId: string): Promise<AudioOriginInfo> {
      const data = await api.fetchJson<{ connection?: RawOrigin }>(
        `v1/connections/${encodeURIComponent(connectionId)}:disconnectAudioConnection`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({}),
        },
      );
      return mapOrigin(data.connection ?? {});
    },

    async editWork(input: EditAudioWorkInput): Promise<AudioWorkDetail> {
      const body: Record<string, unknown> = {};
      if (input.title !== undefined) {
        body.title = input.title;
      }
      if (input.altTitle !== undefined) {
        body.altTitle = input.altTitle;
      }
      if (input.category !== undefined) {
        body.category = input.category;
      }
      if (input.releaseCode !== undefined) {
        body.releaseCode = input.releaseCode;
      }
      if (input.circle !== undefined) {
        body.circle = input.circle;
      }
      if (input.composer !== undefined) {
        body.composer = input.composer;
      }
      if (input.released !== undefined) {
        body.released = input.released;
      }
      if (input.updateVoiceActors) {
        body.updateVoiceActors = true;
        body.voiceActors = [...(input.voiceActors ?? [])];
      }
      if (input.updateTags) {
        body.updateTags = true;
        body.tags = [...(input.tags ?? [])];
      }
      if (input.favorite !== undefined) {
        body.favorite = input.favorite;
      }
      if (input.rating !== undefined) {
        body.rating = input.rating;
      }
      if (input.preferredVariant !== undefined) {
        body.preferredVariant = input.preferredVariant;
      }
      if (input.notes !== undefined) {
        body.notes = input.notes;
      }
      if (input.updateGameLink) {
        body.updateGameLink = true;
        body.gameId = input.gameId ?? '';
        body.gameTitle = input.gameTitle ?? '';
      }

      const data = await api.fetchJson<{ detail?: RawWorkDetail }>(
        `v1/works/${encodeURIComponent(input.workId)}:editAudioWork`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(body),
        },
      );
      return mapDetail(data.detail ?? {});
    },

    async recordProgress(
      workId: string,
      trackId: string,
      variantKey: string,
      positionSec: number,
      completed: boolean,
    ): Promise<void> {
      await api.fetchJson(`v1/works/${encodeURIComponent(workId)}:recordAudioProgress`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          trackId,
          variantKey,
          position: formatProtoDuration(positionSec),
          completed,
        }),
      });
    },

    async searchCatalog(providerId: string, query: string): Promise<AudioCatalogCandidate[]> {
      const search = new URLSearchParams({ provider_id: providerId, query });
      const data = await api.fetchJson<{
        candidates?: Array<{
          providerId?: string;
          externalId?: string;
          title?: string;
          altTitle?: string;
          sourceUri?: string;
          summary?: string;
          released?: string;
          category?: string;
          releaseCode?: string;
          circle?: string;
          composer?: string;
        }>;
      }>(`v1/audioCatalog:search?${search.toString()}`);

      return (data.candidates ?? []).map((c) => ({
        providerId: c.providerId ?? providerId,
        externalId: c.externalId ?? '',
        title: c.title ?? '',
        altTitle: c.altTitle ?? '',
        sourceUri: c.sourceUri ?? '',
        summary: c.summary ?? '',
        released: c.released ?? '',
        category: c.category ?? '',
        releaseCode: c.releaseCode ?? '',
        circle: c.circle ?? '',
        composer: c.composer ?? '',
      }));
    },

    async linkCatalog(
      workId: string,
      providerId: string,
      externalId: string,
    ): Promise<AudioWorkDetail> {
      const data = await api.fetchJson<{ detail?: RawWorkDetail }>(
        `v1/works/${encodeURIComponent(workId)}:linkAudioCatalog`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ providerId, externalId }),
        },
      );
      return mapDetail(data.detail ?? {});
    },

    async unlinkCatalog(
      workId: string,
      providerId: string,
      externalId: string,
    ): Promise<AudioWorkDetail> {
      const data = await api.fetchJson<{ detail?: RawWorkDetail }>(
        `v1/works/${encodeURIComponent(workId)}:unlinkAudioCatalog`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ providerId, externalId }),
        },
      );
      return mapDetail(data.detail ?? {});
    },

    async fillWork(workId: string): Promise<AudioFillResult> {
      const data = await api.fetchJson<{ detail?: RawWorkDetail; linkedCount?: number }>(
        `v1/works/${encodeURIComponent(workId)}:fillAudioWork`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({}),
        },
      );
      return {
        detail: mapDetail(data.detail ?? {}),
        linkedCount: data.linkedCount ?? 0,
      };
    },

    async inspectScript(attachmentId: string): Promise<InspectedScript> {
      const data = await api.fetchJson<{
        attachmentId?: string;
        title?: string;
        format?: string;
        timed?: boolean;
        cues?: Array<{ cueStart?: string; cueEnd?: string | null; text?: string }>;
      }>(`v1/attachments/${encodeURIComponent(attachmentId)}:inspectAudioScript`);

      return {
        attachmentId: data.attachmentId ?? attachmentId,
        title: data.title ?? '',
        format: data.format ?? 'txt',
        timed: Boolean(data.timed),
        cues: (data.cues ?? []).map((cue) => ({
          cueStartSec: parseProtoDurationSec(cue.cueStart),
          cueEndSec: cue.cueEnd ? parseProtoDurationSec(cue.cueEnd) : null,
          text: cue.text ?? '',
        })),
      };
    },

    async savePlaylist(
      playlistId: string | null,
      displayName: string,
      description: string,
      trackIds: readonly string[],
    ): Promise<AudioPlaylistInfo> {
      const data = await api.fetchJson<{ playlist?: RawPlaylist }>(
        'v1/playlists:saveAudioPlaylist',
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            playlistId: playlistId ?? '',
            displayName,
            description,
            trackIds: [...trackIds],
          }),
        },
      );
      return mapPlaylist(data.playlist ?? {});
    },

    async removePlaylist(playlistId: string): Promise<void> {
      await api.fetchJson(`v1/playlists/${encodeURIComponent(playlistId)}:removeAudioPlaylist`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({}),
      });
    },
  };
}
