import type { PluginApiClient } from '@lazytuihub/plugin-contract';
import type {
  CatalogCandidate,
  ConnectionAttemptResponse,
  GameDetail,
  GameEntry,
  GameMetadata,
  GameShelfItem,
  GamesOverview,
  PendingConnectionStatus,
  ScanSummary,
  ShelfQueryParams,
} from './types';

const API_BASE = '/api/plugins/lazytuihub.plugin.tuihub.games';

export function getErrorMessage(error: unknown, fallback = 'Request failed.'): string {
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message;
  }
  return fallback;
}

function jsonInit(method: string, body?: unknown, signal?: AbortSignal): RequestInit {
  return {
    method,
    signal,
    ...(body !== undefined ? { body: JSON.stringify(body) } : {}),
  };
}

export function createGamesApi(api: PluginApiClient) {
  const fetchGamesJson = <T>(path: string, init?: RequestInit): Promise<T> =>
    api.fetchJson<T>(`${API_BASE}${path}`, init);

  return {
    getOverview(signal?: AbortSignal): Promise<GamesOverview> {
      return fetchGamesJson<GamesOverview>('/overview', { signal });
    },

    async getShelf(params: ShelfQueryParams, signal?: AbortSignal): Promise<GameShelfItem[]> {
      const search = new URLSearchParams();
      if (params.query.trim()) search.set('query', params.query.trim());
      if (params.category) search.set('category', params.category);
      if (params.provider) search.set('provider', params.provider);
      search.set('scope', params.scope);
      search.set('sort', params.sort);
      if (params.connection) search.set('connection', params.connection);
      const data = await fetchGamesJson<{ items: GameShelfItem[] }>(`/shelf?${search.toString()}`, {
        signal,
      });
      return data.items;
    },

    getGame(id: string, signal?: AbortSignal): Promise<GameDetail> {
      return fetchGamesJson<GameDetail>(`/games/${encodeURIComponent(id)}`, { signal });
    },

    addGame(title: string): Promise<GameEntry> {
      return fetchGamesJson<GameEntry>('/games', jsonInit('POST', { title }));
    },

    async searchCatalog(
      provider: string,
      query: string,
      signal?: AbortSignal,
    ): Promise<GameMetadata[]> {
      const search = new URLSearchParams({ provider, query });
      const data = await fetchGamesJson<{ items: GameMetadata[] }>(
        `/catalog/search?${search.toString()}`,
        { signal },
      );
      return data.items;
    },

    importCatalog(provider: string, sourceId: string, gameId?: string): Promise<GameEntry> {
      return fetchGamesJson<GameEntry>(
        '/catalog/import',
        jsonInit('POST', { provider, sourceId, ...(gameId ? { gameId } : {}) }),
      );
    },

    bindConnection(provider: string, personalToken?: string): Promise<ConnectionAttemptResponse> {
      return fetchGamesJson<ConnectionAttemptResponse>(
        '/connections',
        jsonInit('POST', { provider, ...(personalToken ? { personalToken } : {}) }),
      );
    },

    getPendingConnection(
      pendingId: string,
      signal?: AbortSignal,
    ): Promise<PendingConnectionStatus> {
      return fetchGamesJson<PendingConnectionStatus>(
        `/connections/pending/${encodeURIComponent(pendingId)}`,
        { signal },
      );
    },

    syncConnection(id: string): Promise<{ connectionId: string; syncedCount: number }> {
      return fetchGamesJson<{ connectionId: string; syncedCount: number }>(
        `/connections/${encodeURIComponent(id)}/sync`,
        jsonInit('POST'),
      );
    },

    disconnectConnection(id: string): Promise<{ connectionId: string; disconnected: boolean }> {
      return fetchGamesJson<{ connectionId: string; disconnected: boolean }>(
        `/connections/${encodeURIComponent(id)}`,
        jsonInit('DELETE'),
      );
    },

    followLibraryNews(
      id: string,
      refresh = true,
    ): Promise<{ connectionId: string; followedCount: number }> {
      return fetchGamesJson<{ connectionId: string; followedCount: number }>(
        `/connections/${encodeURIComponent(id)}/news`,
        jsonInit('POST', { refresh }),
      );
    },

    scanDirectory(scanner: string, root: string): Promise<ScanSummary> {
      return fetchGamesJson<ScanSummary>('/scan', jsonInit('POST', { scanner, root }));
    },

    async getCandidates(gameId: string, signal?: AbortSignal): Promise<CatalogCandidate[]> {
      const data = await fetchGamesJson<{ candidates: CatalogCandidate[] }>(
        `/games/${encodeURIComponent(gameId)}/candidates`,
        { signal },
      );
      return data.candidates;
    },

    linkCatalog(gameId: string, provider: string, sourceId: string): Promise<GameDetail> {
      return fetchGamesJson<GameDetail>(
        `/games/${encodeURIComponent(gameId)}/link`,
        jsonInit('POST', { provider, sourceId }),
      );
    },

    unlinkCatalog(gameId: string, provider: string, sourceId: string): Promise<GameDetail> {
      const search = new URLSearchParams({ provider, sourceId });
      return fetchGamesJson<GameDetail>(
        `/games/${encodeURIComponent(gameId)}/link?${search.toString()}`,
        jsonInit('DELETE'),
      );
    },

    fillMetadata(
      gameId: string,
    ): Promise<{ gameId: string; linkedCount: number; game: GameDetail }> {
      return fetchGamesJson<{ gameId: string; linkedCount: number; game: GameDetail }>(
        `/games/${encodeURIComponent(gameId)}/fill`,
        jsonInit('POST'),
      );
    },

    patchFields(
      gameId: string,
      payload: {
        title?: string;
        categories?: string[];
        fields?: Record<string, string | null>;
      },
    ): Promise<GameDetail> {
      return fetchGamesJson<GameDetail>(
        `/games/${encodeURIComponent(gameId)}/fields`,
        jsonInit('PATCH', payload),
      );
    },

    assignObservation(
      connection: string,
      evidence: string,
      gameId: string,
    ): Promise<{ assigned: boolean }> {
      return fetchGamesJson<{ assigned: boolean }>(
        '/observations/assign',
        jsonInit('POST', { connection, evidence, gameId }),
      );
    },

    splitObservation(connection: string, evidence: string, title: string): Promise<GameEntry> {
      return fetchGamesJson<GameEntry>(
        '/observations/split',
        jsonInit('POST', { connection, evidence, title }),
      );
    },

    followGameNews(gameId: string): Promise<{ gameId: string; feeds: string[] }> {
      return fetchGamesJson<{ gameId: string; feeds: string[] }>(
        `/games/${encodeURIComponent(gameId)}/news`,
        jsonInit('POST'),
      );
    },
  };
}

export type GamesApi = ReturnType<typeof createGamesApi>;
