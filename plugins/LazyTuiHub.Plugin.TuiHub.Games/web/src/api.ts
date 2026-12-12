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

export const GAMES_API_BASE = '/api/plugins/lazytuihub.plugin.tuihub.games';

export class GamesApiError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = 'GamesApiError';
    this.status = status;
  }
}

export function getErrorMessage(error: unknown, fallback = 'Request failed.'): string {
  if (error instanceof Error && error.message.trim().length > 0) {
    return error.message;
  }
  return fallback;
}

async function parseErrorMessage(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as { error?: unknown; message?: unknown } | null;
    if (body && typeof body.error === 'string' && body.error.trim().length > 0) {
      return body.error;
    }
    if (body && typeof body.message === 'string' && body.message.trim().length > 0) {
      return body.message;
    }
  } catch {
    // Non-JSON error body; fall through to status text.
  }
  return response.statusText || `HTTP ${response.status}`;
}

async function requestJson<T>(api: PluginApiClient, path: string, init?: RequestInit): Promise<T> {
  const response = await api.fetch(`${GAMES_API_BASE}${path}`, init);
  if (!response.ok) {
    const message = await parseErrorMessage(response);
    throw new GamesApiError(message, response.status);
  }
  return (await response.json()) as T;
}

function jsonInit(method: string, body?: unknown, signal?: AbortSignal): RequestInit {
  const init: RequestInit = {
    method,
    signal,
  };
  if (body !== undefined) {
    init.headers = { 'Content-Type': 'application/json' };
    init.body = JSON.stringify(body);
  }
  return init;
}

export function createGamesApi(api: PluginApiClient) {
  return {
    getOverview(signal?: AbortSignal): Promise<GamesOverview> {
      return requestJson<GamesOverview>(api, '/overview', { signal });
    },

    async getShelf(params: ShelfQueryParams, signal?: AbortSignal): Promise<GameShelfItem[]> {
      const search = new URLSearchParams();
      if (params.query.trim()) search.set('query', params.query.trim());
      if (params.category) search.set('category', params.category);
      if (params.provider) search.set('provider', params.provider);
      search.set('scope', params.scope);
      search.set('sort', params.sort);
      if (params.connection) search.set('connection', params.connection);
      const data = await requestJson<{ items: GameShelfItem[] }>(
        api,
        `/shelf?${search.toString()}`,
        { signal },
      );
      return data.items;
    },

    getGame(id: string, signal?: AbortSignal): Promise<GameDetail> {
      return requestJson<GameDetail>(api, `/games/${encodeURIComponent(id)}`, { signal });
    },

    addGame(title: string): Promise<GameEntry> {
      return requestJson<GameEntry>(api, '/games', jsonInit('POST', { title }));
    },

    async searchCatalog(
      provider: string,
      query: string,
      signal?: AbortSignal,
    ): Promise<GameMetadata[]> {
      const search = new URLSearchParams({ provider, query });
      const data = await requestJson<{ items: GameMetadata[] }>(
        api,
        `/catalog/search?${search.toString()}`,
        { signal },
      );
      return data.items;
    },

    importCatalog(provider: string, sourceId: string, gameId?: string): Promise<GameEntry> {
      return requestJson<GameEntry>(
        api,
        '/catalog/import',
        jsonInit('POST', { provider, sourceId, ...(gameId ? { gameId } : {}) }),
      );
    },

    bindConnection(provider: string, personalToken?: string): Promise<ConnectionAttemptResponse> {
      return requestJson<ConnectionAttemptResponse>(
        api,
        '/connections',
        jsonInit('POST', { provider, ...(personalToken ? { personalToken } : {}) }),
      );
    },

    getPendingConnection(
      pendingId: string,
      signal?: AbortSignal,
    ): Promise<PendingConnectionStatus> {
      return requestJson<PendingConnectionStatus>(
        api,
        `/connections/pending/${encodeURIComponent(pendingId)}`,
        { signal },
      );
    },

    syncConnection(id: string): Promise<{ connectionId: string; syncedCount: number }> {
      return requestJson<{ connectionId: string; syncedCount: number }>(
        api,
        `/connections/${encodeURIComponent(id)}/sync`,
        jsonInit('POST'),
      );
    },

    disconnectConnection(id: string): Promise<{ connectionId: string; disconnected: boolean }> {
      return requestJson<{ connectionId: string; disconnected: boolean }>(
        api,
        `/connections/${encodeURIComponent(id)}`,
        jsonInit('DELETE'),
      );
    },

    followLibraryNews(
      id: string,
      refresh = true,
    ): Promise<{ connectionId: string; followedCount: number }> {
      return requestJson<{ connectionId: string; followedCount: number }>(
        api,
        `/connections/${encodeURIComponent(id)}/news`,
        jsonInit('POST', { refresh }),
      );
    },

    scanDirectory(scanner: string, root: string): Promise<ScanSummary> {
      return requestJson<ScanSummary>(api, '/scan', jsonInit('POST', { scanner, root }));
    },

    async getCandidates(gameId: string, signal?: AbortSignal): Promise<CatalogCandidate[]> {
      const data = await requestJson<{ candidates: CatalogCandidate[] }>(
        api,
        `/games/${encodeURIComponent(gameId)}/candidates`,
        { signal },
      );
      return data.candidates;
    },

    linkCatalog(gameId: string, provider: string, sourceId: string): Promise<GameDetail> {
      return requestJson<GameDetail>(
        api,
        `/games/${encodeURIComponent(gameId)}/link`,
        jsonInit('POST', { provider, sourceId }),
      );
    },

    unlinkCatalog(gameId: string, provider: string, sourceId: string): Promise<GameDetail> {
      const search = new URLSearchParams({ provider, sourceId });
      return requestJson<GameDetail>(
        api,
        `/games/${encodeURIComponent(gameId)}/link?${search.toString()}`,
        jsonInit('DELETE'),
      );
    },

    fillMetadata(
      gameId: string,
    ): Promise<{ gameId: string; linkedCount: number; game: GameDetail }> {
      return requestJson<{ gameId: string; linkedCount: number; game: GameDetail }>(
        api,
        `/games/${encodeURIComponent(gameId)}/fill`,
        jsonInit('POST'),
      );
    },

    patchFields(
      gameId: string,
      payload: {
        field?: string;
        value?: string | null;
        fields?: Record<string, string | null>;
        title?: string;
        categories?: string[];
      },
    ): Promise<GameDetail> {
      return requestJson<GameDetail>(
        api,
        `/games/${encodeURIComponent(gameId)}/fields`,
        jsonInit('PATCH', payload),
      );
    },

    assignObservation(
      connection: string,
      evidence: string,
      gameId: string,
    ): Promise<{ assigned: boolean }> {
      return requestJson<{ assigned: boolean }>(
        api,
        '/observations/assign',
        jsonInit('POST', { connection, evidence, gameId }),
      );
    },

    splitObservation(connection: string, evidence: string, title: string): Promise<GameEntry> {
      return requestJson<GameEntry>(
        api,
        '/observations/split',
        jsonInit('POST', { connection, evidence, title }),
      );
    },

    followGameNews(gameId: string): Promise<{ gameId: string; feeds: string[] }> {
      return requestJson<{ gameId: string; feeds: string[] }>(
        api,
        `/games/${encodeURIComponent(gameId)}/news`,
        jsonInit('POST'),
      );
    },
  };
}

export type GamesApi = ReturnType<typeof createGamesApi>;
