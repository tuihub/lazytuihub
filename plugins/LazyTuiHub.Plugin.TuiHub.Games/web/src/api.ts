import type { PluginApiClient } from '@lazytuihub/plugin-contract';
import type {
  CatalogCandidate,
  ConnectionAttemptResponse,
  GameActivity,
  GameAvailability,
  GameDetail,
  GameEntry,
  GameFieldView,
  GameMetadata,
  GameOriginBasic,
  GameOriginView,
  GameSession,
  GameShelfItem,
  GamesOverview,
  InstallationEvidence,
  OfflineCatalogInfo,
  PendingConnectionStatus,
  ProviderInfo,
  ScannerInfo,
  ScanSummary,
  ShelfQueryParams,
} from './types';

type ProtoInt64 = number | string | null | undefined;

interface RawOriginBasic {
  id?: string;
  provider?: string;
  externalId?: string;
  label?: string;
  local?: boolean;
  connected?: boolean;
  lastSyncTime?: string;
  revision?: ProtoInt64;
}

interface RawOriginView extends RawOriginBasic {
  gameCount?: number;
  hasNews?: boolean;
}

interface RawLibraryResponse {
  permissions?: {
    canAdd?: boolean;
    canViewSources?: boolean;
    canManageSources?: boolean;
  };
  providers?: Array<{
    id?: string;
    usesToken?: boolean;
    autoSync?: boolean;
    credentialLabel?: string;
    loginUri?: string;
  }>;
  catalogProviders?: string[];
  offlineCatalogs?: Array<{
    providerId?: string;
    databasePath?: string;
    available?: boolean;
  }>;
  scanners?: Array<{
    id?: string;
    displayName?: string;
    description?: string;
  }>;
  origins?: RawOriginView[];
  categories?: string[];
  providerFilters?: string[];
  scopeCounts?: {
    allCount?: number;
    installedCount?: number;
    onlineCount?: number;
    needsMatchCount?: number;
  };
  editableFields?: string[];
}

interface RawShelfItem {
  id?: string;
  title?: string;
  accountCount?: number;
  installationCount?: number;
  coverUri?: string;
  iconUri?: string;
  totalMinutes?: ProtoInt64;
  lastPlayTime?: string;
  aliases?: string[];
  categories?: string[];
  providers?: string[];
  released?: string;
  developers?: string;
  needsMatch?: boolean;
  summary?: string;
}

interface RawGameEntry {
  id?: string;
  title?: string;
  categories?: string[];
}

interface RawGameMetadata {
  provider?: string;
  externalId?: string;
  title?: string;
  uri?: string;
  description?: string;
  imageUri?: string;
  released?: string;
  alternativeTitle?: string;
  developers?: string[];
  publishers?: string[];
  sourceKind?: string;
  otherTitles?: string[];
}

interface RawGameActivity {
  totalMinutes?: ProtoInt64;
  recentMinutes?: ProtoInt64;
  lastPlayTime?: string;
  platformMinutes?: Record<string, ProtoInt64>;
  iconUri?: string;
}

interface RawInstallationEvidence {
  store?: string;
  engine?: string;
  signals?: string[];
  entries?: string[];
  titleFile?: string;
  rule?: string;
  hints?: Record<string, string>;
}

interface RawGameAvailability {
  origin?: string;
  provider?: string;
  label?: string;
  sourceId?: string;
  status?: string;
  location?: string;
  activity?: RawGameActivity;
  installation?: RawInstallationEvidence;
}

interface RawGameDetail {
  entry?: RawGameEntry;
  canEdit?: boolean;
  hasNews?: boolean;
  fields?: Array<{ field?: string; value?: string; source?: string }>;
  overrides?: Record<string, string>;
  sources?: RawGameMetadata[];
  sessions?: Array<{ device?: string; startTime?: string; duration?: string }>;
  availability?: RawGameAvailability[];
}

function toNumber(value: ProtoInt64, fallback = 0): number {
  if (value === undefined || value === null || value === '') {
    return fallback;
  }
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : fallback;
}

function toOptionalNumber(value: ProtoInt64): number | null {
  if (value === undefined || value === null || value === '') {
    return null;
  }
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : null;
}

function toStringArray(values: readonly string[] | undefined): string[] {
  return Array.isArray(values) ? [...values] : [];
}

function normalizeOriginBasic(raw: RawOriginBasic | undefined): GameOriginBasic {
  return {
    id: raw?.id ?? '',
    provider: raw?.provider ?? '',
    externalId: raw?.externalId ?? '',
    label: raw?.label ?? '',
    local: Boolean(raw?.local),
    connected: Boolean(raw?.connected),
    lastSyncTime: raw?.lastSyncTime || null,
    revision: toNumber(raw?.revision, 0),
  };
}

function normalizeOriginView(raw: RawOriginView | undefined): GameOriginView {
  return {
    ...normalizeOriginBasic(raw),
    gameCount: Number(raw?.gameCount ?? 0),
    hasNews: Boolean(raw?.hasNews),
  };
}

function normalizeLibrary(raw: RawLibraryResponse | undefined): GamesOverview {
  const providers: ProviderInfo[] = (raw?.providers ?? []).map((provider) => ({
    id: provider.id ?? '',
    usesToken: Boolean(provider.usesToken),
    autoSync: Boolean(provider.autoSync),
    credentialLabel: provider.credentialLabel ?? '',
    loginUri: provider.loginUri ?? '',
  }));

  const offlineCatalogs: OfflineCatalogInfo[] = (raw?.offlineCatalogs ?? []).map((catalog) => ({
    providerId: catalog.providerId ?? '',
    databasePath: catalog.databasePath ?? '',
    available: Boolean(catalog.available),
  }));

  const scanners: ScannerInfo[] = (raw?.scanners ?? []).map((scanner) => ({
    id: scanner.id ?? '',
    displayName: scanner.displayName ?? '',
    description: scanner.description ?? '',
  }));

  return {
    permissions: {
      canAdd: Boolean(raw?.permissions?.canAdd),
      canViewSources: Boolean(raw?.permissions?.canViewSources),
      canManageSources: Boolean(raw?.permissions?.canManageSources),
    },
    providers,
    catalogProviders: toStringArray(raw?.catalogProviders),
    offlineCatalogs,
    scanners,
    origins: (raw?.origins ?? []).map(normalizeOriginView),
    categories: toStringArray(raw?.categories),
    providerFilters: toStringArray(raw?.providerFilters),
    scopeCounts: {
      allCount: Number(raw?.scopeCounts?.allCount ?? 0),
      installedCount: Number(raw?.scopeCounts?.installedCount ?? 0),
      onlineCount: Number(raw?.scopeCounts?.onlineCount ?? 0),
      needsMatchCount: Number(raw?.scopeCounts?.needsMatchCount ?? 0),
    },
    editableFields: toStringArray(raw?.editableFields),
  };
}

function normalizeShelfItem(raw: RawShelfItem | undefined): GameShelfItem {
  return {
    id: raw?.id ?? '',
    title: raw?.title ?? '',
    accountCount: Number(raw?.accountCount ?? 0),
    installationCount: Number(raw?.installationCount ?? 0),
    coverUri: raw?.coverUri || null,
    iconUri: raw?.iconUri || null,
    totalMinutes: toOptionalNumber(raw?.totalMinutes),
    lastPlayTime: raw?.lastPlayTime || null,
    aliases: toStringArray(raw?.aliases),
    categories: toStringArray(raw?.categories),
    providers: toStringArray(raw?.providers),
    released: raw?.released ?? '',
    developers: raw?.developers ?? '',
    needsMatch: Boolean(raw?.needsMatch),
    summary: raw?.summary ?? '',
  };
}

function normalizeGameEntry(raw: RawGameEntry | undefined): GameEntry {
  return {
    id: raw?.id ?? '',
    title: raw?.title ?? '',
    categories: toStringArray(raw?.categories),
  };
}

function normalizeGameMetadata(raw: RawGameMetadata | undefined): GameMetadata {
  return {
    provider: raw?.provider ?? '',
    externalId: raw?.externalId ?? '',
    title: raw?.title ?? '',
    uri: raw?.uri ?? '',
    description: raw?.description || null,
    imageUri: raw?.imageUri || null,
    released: raw?.released || null,
    alternativeTitle: raw?.alternativeTitle || null,
    developers: toStringArray(raw?.developers),
    publishers: toStringArray(raw?.publishers),
    sourceKind: raw?.sourceKind || null,
    otherTitles: toStringArray(raw?.otherTitles),
  };
}

function normalizeGameActivity(raw: RawGameActivity | undefined): GameActivity | null {
  if (!raw) {
    return null;
  }
  const platformMinutes: Record<string, number> = {};
  if (raw.platformMinutes && typeof raw.platformMinutes === 'object') {
    for (const [platform, mins] of Object.entries(raw.platformMinutes)) {
      platformMinutes[platform] = toNumber(mins, 0);
    }
  }
  return {
    totalMinutes: toOptionalNumber(raw.totalMinutes),
    recentMinutes: toOptionalNumber(raw.recentMinutes),
    lastPlayTime: raw.lastPlayTime || null,
    platformMinutes,
    iconUri: raw.iconUri || null,
  };
}

function normalizeInstallationEvidence(
  raw: RawInstallationEvidence | undefined,
): InstallationEvidence | null {
  if (!raw) {
    return null;
  }
  return {
    store: raw.store || null,
    engine: raw.engine || null,
    signals: toStringArray(raw.signals),
    entries: toStringArray(raw.entries),
    titleFile: raw.titleFile || null,
    rule: raw.rule || null,
    hints: raw.hints && typeof raw.hints === 'object' ? { ...raw.hints } : {},
  };
}

function normalizeGameDetail(raw: RawGameDetail | undefined): GameDetail {
  const fields: GameFieldView[] = (raw?.fields ?? []).map((item) => ({
    field: item.field ?? '',
    value: item.value ?? '',
    source: item.source ?? '',
  }));

  const sessions: GameSession[] = (raw?.sessions ?? []).map((session) => ({
    device: session.device ?? '',
    startTime: session.startTime ?? '',
    duration: session.duration ?? '',
  }));

  const availability: GameAvailability[] = (raw?.availability ?? []).map((item) => ({
    origin: item.origin ?? '',
    provider: item.provider ?? '',
    label: item.label ?? '',
    sourceId: item.sourceId ?? '',
    status: item.status ?? '',
    location: item.location || null,
    activity: normalizeGameActivity(item.activity),
    installation: normalizeInstallationEvidence(item.installation),
  }));

  return {
    entry: normalizeGameEntry(raw?.entry),
    canEdit: Boolean(raw?.canEdit),
    hasNews: Boolean(raw?.hasNews),
    fields,
    overrides: raw?.overrides && typeof raw.overrides === 'object' ? { ...raw.overrides } : {},
    sources: (raw?.sources ?? []).map(normalizeGameMetadata),
    sessions,
    availability,
  };
}

export function getErrorMessage(error: unknown, fallback = 'Request failed.'): string {
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message;
  }
  return fallback;
}

function postJsonInit(body: unknown = {}, signal?: AbortSignal): RequestInit {
  return {
    method: 'POST',
    signal,
    body: JSON.stringify(body),
  };
}

export function createGamesApi(api: PluginApiClient) {
  return {
    async getOverview(signal?: AbortSignal): Promise<GamesOverview> {
      const raw = await api.fetchJson<RawLibraryResponse>('v1/library:inspect', { signal });
      return normalizeLibrary(raw);
    },

    async getShelf(params: ShelfQueryParams, signal?: AbortSignal): Promise<GameShelfItem[]> {
      const search = new URLSearchParams();
      if (params.query.trim()) search.set('query', params.query.trim());
      if (params.category) search.set('category', params.category);
      if (params.provider) search.set('provider', params.provider);
      search.set('scope', params.scope);
      search.set('sort', params.sort);
      if (params.connection) search.set('connection', params.connection);
      const raw = await api.fetchJson<{ items?: RawShelfItem[] }>(
        `v1/shelf:query?${search.toString()}`,
        { signal },
      );
      return (raw?.items ?? []).map(normalizeShelfItem);
    },

    async getGame(id: string, signal?: AbortSignal): Promise<GameDetail> {
      const raw = await api.fetchJson<{ game?: RawGameDetail }>(
        `v1/games/${encodeURIComponent(id)}:inspectGame`,
        { signal },
      );
      return normalizeGameDetail(raw?.game);
    },

    async addGame(title: string): Promise<GameEntry> {
      const raw = await api.fetchJson<{ entry?: RawGameEntry }>(
        'v1/games:addGame',
        postJsonInit({ title }),
      );
      return normalizeGameEntry(raw?.entry);
    },

    async searchCatalog(
      provider: string,
      query: string,
      signal?: AbortSignal,
    ): Promise<GameMetadata[]> {
      const search = new URLSearchParams({ provider, query });
      const raw = await api.fetchJson<{ items?: RawGameMetadata[] }>(
        `v1/catalog:search?${search.toString()}`,
        { signal },
      );
      return (raw?.items ?? []).map(normalizeGameMetadata);
    },

    async importCatalog(provider: string, sourceId: string, gameId?: string): Promise<GameEntry> {
      const raw = await api.fetchJson<{ entry?: RawGameEntry }>(
        'v1/catalog:importCatalogEntry',
        postJsonInit({ provider, sourceId, ...(gameId ? { gameId } : {}) }),
      );
      return normalizeGameEntry(raw?.entry);
    },

    async bindConnection(
      provider: string,
      personalToken?: string,
    ): Promise<ConnectionAttemptResponse> {
      const raw = await api.fetchJson<{
        status?: string;
        origin?: RawOriginBasic;
        pendingId?: string;
        authorizationUri?: string;
      }>(
        'v1/connections:connectAccount',
        postJsonInit({ provider, ...(personalToken ? { personalToken } : {}) }),
      );
      return {
        status: raw?.status === 'pending' ? 'pending' : 'connected',
        origin: raw?.origin ? normalizeOriginBasic(raw.origin) : null,
        pendingId: raw?.pendingId || null,
        authorizationUri: raw?.authorizationUri || null,
      };
    },

    async getPendingConnection(
      pendingId: string,
      signal?: AbortSignal,
    ): Promise<PendingConnectionStatus> {
      const raw = await api.fetchJson<{
        status?: string;
        origin?: RawOriginBasic;
        error?: string;
      }>(`v1/pendingConnections/${encodeURIComponent(pendingId)}:inspectPendingConnection`, {
        signal,
      });
      const status =
        raw?.status === 'connected' ? 'connected' : raw?.status === 'failed' ? 'failed' : 'pending';
      return {
        status,
        origin: raw?.origin ? normalizeOriginBasic(raw.origin) : null,
        error: raw?.error || null,
      };
    },

    async syncConnection(id: string): Promise<{ connectionId: string; syncedCount: number }> {
      const raw = await api.fetchJson<{ connectionId?: string; syncedCount?: number }>(
        `v1/connections/${encodeURIComponent(id)}:syncConnection`,
        postJsonInit(),
      );
      return {
        connectionId: raw?.connectionId || id,
        syncedCount: Number(raw?.syncedCount ?? 0),
      };
    },

    async disconnectConnection(
      id: string,
    ): Promise<{ connectionId: string; disconnected: boolean }> {
      const raw = await api.fetchJson<{ connectionId?: string; disconnected?: boolean }>(
        `v1/connections/${encodeURIComponent(id)}:disconnectConnection`,
        postJsonInit(),
      );
      return {
        connectionId: raw?.connectionId || id,
        disconnected: Boolean(raw?.disconnected),
      };
    },

    async followLibraryNews(
      id: string,
      refresh = true,
    ): Promise<{ connectionId: string; followedCount: number }> {
      const raw = await api.fetchJson<{ connectionId?: string; followedCount?: number }>(
        `v1/connections/${encodeURIComponent(id)}:followConnectionNews`,
        postJsonInit({ refresh }),
      );
      return {
        connectionId: raw?.connectionId || id,
        followedCount: Number(raw?.followedCount ?? 0),
      };
    },

    async scanDirectory(scanner: string, root: string): Promise<ScanSummary> {
      const raw = await api.fetchJson<{ foundCount?: number; unreadable?: string[] }>(
        'v1/installations:scan',
        postJsonInit({ scanner, root }),
      );
      return {
        foundCount: Number(raw?.foundCount ?? 0),
        unreadable: toStringArray(raw?.unreadable),
      };
    },

    async getCandidates(gameId: string, signal?: AbortSignal): Promise<CatalogCandidate[]> {
      const raw = await api.fetchJson<{ candidates?: Array<{ provider?: string; id?: string }> }>(
        `v1/games/${encodeURIComponent(gameId)}:suggestCandidates`,
        { signal },
      );
      return (raw?.candidates ?? []).map((candidate) => ({
        provider: candidate.provider ?? '',
        id: candidate.id ?? '',
      }));
    },

    async linkCatalog(gameId: string, provider: string, sourceId: string): Promise<GameDetail> {
      const raw = await api.fetchJson<{ game?: RawGameDetail }>(
        `v1/games/${encodeURIComponent(gameId)}:linkCatalog`,
        postJsonInit({ provider, sourceId }),
      );
      return normalizeGameDetail(raw?.game);
    },

    async unlinkCatalog(gameId: string, provider: string, sourceId: string): Promise<GameDetail> {
      const raw = await api.fetchJson<{ game?: RawGameDetail }>(
        `v1/games/${encodeURIComponent(gameId)}:unlinkCatalog`,
        postJsonInit({ provider, sourceId }),
      );
      return normalizeGameDetail(raw?.game);
    },

    async fillMetadata(
      gameId: string,
    ): Promise<{ gameId: string; linkedCount: number; game: GameDetail }> {
      const raw = await api.fetchJson<{
        gameId?: string;
        linkedCount?: number;
        game?: RawGameDetail;
      }>(`v1/games/${encodeURIComponent(gameId)}:fillGameMetadata`, postJsonInit());
      return {
        gameId: raw?.gameId || gameId,
        linkedCount: Number(raw?.linkedCount ?? 0),
        game: normalizeGameDetail(raw?.game),
      };
    },

    async patchFields(
      gameId: string,
      payload: {
        title?: string;
        categories?: string[];
        fields?: Record<string, string | null>;
      },
    ): Promise<GameDetail> {
      const setFields: Record<string, string> = {};
      const clearFields: string[] = [];
      if (payload.fields) {
        for (const [key, value] of Object.entries(payload.fields)) {
          if (value === null) {
            clearFields.push(key);
          } else {
            setFields[key] = value;
          }
        }
      }

      const body: Record<string, unknown> = {};
      if (payload.title !== undefined) {
        body.title = payload.title;
      }
      if (payload.categories !== undefined) {
        body.replaceCategories = true;
        body.categories = payload.categories;
      }
      if (Object.keys(setFields).length > 0) {
        body.setFields = setFields;
      }
      if (clearFields.length > 0) {
        body.clearFields = clearFields;
      }

      const raw = await api.fetchJson<{ game?: RawGameDetail }>(
        `v1/games/${encodeURIComponent(gameId)}:editGameMetadata`,
        postJsonInit(body),
      );
      return normalizeGameDetail(raw?.game);
    },

    async assignObservation(
      connection: string,
      evidence: string,
      gameId: string,
    ): Promise<{ assigned: boolean }> {
      const raw = await api.fetchJson<{ assigned?: boolean }>(
        'v1/observations:assignObservation',
        postJsonInit({ connection, evidence, gameId }),
      );
      return { assigned: Boolean(raw?.assigned) };
    },

    async splitObservation(
      connection: string,
      evidence: string,
      title: string,
    ): Promise<GameEntry> {
      const raw = await api.fetchJson<{ entry?: RawGameEntry }>(
        'v1/observations:splitObservation',
        postJsonInit({ connection, evidence, title }),
      );
      return normalizeGameEntry(raw?.entry);
    },

    async followGameNews(gameId: string): Promise<{ gameId: string; feeds: string[] }> {
      const raw = await api.fetchJson<{ gameId?: string; feeds?: string[] }>(
        `v1/games/${encodeURIComponent(gameId)}:followGameNews`,
        postJsonInit(),
      );
      return {
        gameId: raw?.gameId || gameId,
        feeds: toStringArray(raw?.feeds),
      };
    },
  };
}

export type GamesApi = ReturnType<typeof createGamesApi>;
