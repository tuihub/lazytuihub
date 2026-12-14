import type { PluginApiClient } from '@lazytuihub/plugin-contract';
import type {
  GalleryAssetView,
  GalleryCatalogHit,
  GalleryItemDetail,
  GalleryItemSummary,
  GalleryOriginInfo,
  GalleryOverview,
  GalleryQueryParams,
  GalleryScanResult,
  GameChoiceOption,
} from './types';

function toNumber(value: number | string | null | undefined): number {
  if (typeof value === 'number' && Number.isFinite(value)) {
    return value;
  }
  if (typeof value === 'string') {
    const parsed = Number(value);
    if (Number.isFinite(parsed)) {
      return parsed;
    }
  }
  return 0;
}

interface RawOrigin {
  id?: string;
  scanner?: string;
  rootPath?: string;
  label?: string;
  lastSyncTime?: string | null;
  assetCount?: number;
  local?: boolean;
  connected?: boolean;
  externalId?: string;
}

interface RawSummary {
  id?: string;
  category?: string;
  title?: string;
  creator?: string;
  sourceUri?: string;
  gameId?: string;
  gameTitle?: string;
  externalHint?: string;
  tags?: string[];
  favorite?: boolean;
  rating?: number;
  pageCount?: number;
  width?: number;
  height?: number;
  aspectBucket?: string;
  format?: string;
  sizeBytes?: number | string;
  dominantColor?: string;
  thumbnailUri?: string;
  originalUri?: string;
  captureTime?: string | null;
  createTime?: string;
  present?: boolean;
  matchedPageIndex?: number;
  hasLocal?: boolean;
  hasOnline?: boolean;
  needsMatch?: boolean;
}

interface RawAsset {
  id?: string;
  pageIndex?: number;
  sha256?: string;
  md5?: string;
  width?: number;
  height?: number;
  aspectBucket?: string;
  format?: string;
  sizeBytes?: number | string;
  dominantColor?: string;
  caption?: string;
  thumbnailUri?: string;
  originalUri?: string;
  captureTime?: string | null;
  observations?: Array<{
    originId?: string;
    device?: string;
    path?: string;
    present?: boolean;
    provider?: string;
    externalId?: string;
  }>;
}

interface RawDetail {
  summary?: RawSummary;
  notes?: string;
  canEdit?: boolean;
  pages?: RawAsset[];
  catalogLinks?: Array<{
    provider?: string;
    externalId?: string;
    title?: string;
    creator?: string;
    category?: string;
    sourceUri?: string;
    tags?: string[];
    summary?: string;
    importTime?: string | null;
  }>;
  accountObservations?: Array<{
    connectionId?: string;
    provider?: string;
    externalId?: string;
    status?: string;
    label?: string;
    sourceUri?: string;
    present?: boolean;
  }>;
  overriddenFields?: string[];
}

function mapOrigin(raw: RawOrigin): GalleryOriginInfo {
  return {
    id: raw.id ?? '',
    scanner: raw.scanner ?? 'discover',
    rootPath: raw.rootPath ?? '',
    label: raw.label ?? '',
    lastSyncTime: raw.lastSyncTime ?? null,
    assetCount: raw.assetCount ?? 0,
    local: raw.local ?? true,
    connected: raw.connected ?? true,
    externalId: raw.externalId ?? '',
  };
}

function mapSummary(raw: RawSummary): GalleryItemSummary {
  return {
    id: raw.id ?? '',
    category: raw.category ?? 'Artwork',
    title: raw.title ?? '',
    creator: raw.creator ?? '',
    sourceUri: raw.sourceUri ?? '',
    gameId: raw.gameId ?? '',
    gameTitle: raw.gameTitle ?? '',
    externalHint: raw.externalHint ?? '',
    tags: raw.tags ?? [],
    favorite: Boolean(raw.favorite),
    rating: raw.rating ?? 0,
    pageCount: raw.pageCount ?? 0,
    width: raw.width ?? 0,
    height: raw.height ?? 0,
    aspectBucket: raw.aspectBucket ?? 'square',
    format: raw.format ?? '',
    sizeBytes: toNumber(raw.sizeBytes),
    dominantColor: raw.dominantColor || '#2E3440',
    thumbnailUri: raw.thumbnailUri ?? '',
    originalUri: raw.originalUri ?? '',
    captureTime: raw.captureTime ?? null,
    createTime: raw.createTime ?? '',
    present: Boolean(raw.present),
    matchedPageIndex: raw.matchedPageIndex ?? 0,
    hasLocal: Boolean(raw.hasLocal),
    hasOnline: Boolean(raw.hasOnline),
    needsMatch: raw.needsMatch ?? true,
  };
}

function mapAsset(raw: RawAsset): GalleryAssetView {
  return {
    id: raw.id ?? '',
    pageIndex: raw.pageIndex ?? 0,
    sha256: raw.sha256 ?? '',
    md5: raw.md5 ?? '',
    width: raw.width ?? 0,
    height: raw.height ?? 0,
    aspectBucket: raw.aspectBucket ?? 'square',
    format: raw.format ?? '',
    sizeBytes: toNumber(raw.sizeBytes),
    dominantColor: raw.dominantColor || '#2E3440',
    caption: raw.caption ?? '',
    thumbnailUri: raw.thumbnailUri ?? '',
    originalUri: raw.originalUri ?? '',
    captureTime: raw.captureTime ?? null,
    observations: (raw.observations ?? []).map((obs) => ({
      originId: obs.originId ?? '',
      device: obs.device ?? '',
      path: obs.path ?? '',
      present: Boolean(obs.present),
      provider: obs.provider ?? '',
      externalId: obs.externalId ?? '',
    })),
  };
}

function mapDetail(raw: RawDetail): GalleryItemDetail {
  return {
    summary: mapSummary(raw.summary ?? {}),
    notes: raw.notes ?? '',
    canEdit: Boolean(raw.canEdit),
    pages: (raw.pages ?? []).map(mapAsset),
    catalogLinks: (raw.catalogLinks ?? []).map((link) => ({
      provider: link.provider ?? '',
      externalId: link.externalId ?? '',
      title: link.title ?? '',
      creator: link.creator ?? '',
      category: link.category ?? '',
      sourceUri: link.sourceUri ?? '',
      tags: link.tags ?? [],
      summary: link.summary ?? '',
      importTime: link.importTime ?? null,
    })),
    accountObservations: (raw.accountObservations ?? []).map((obs) => ({
      connectionId: obs.connectionId ?? '',
      provider: obs.provider ?? '',
      externalId: obs.externalId ?? '',
      status: obs.status ?? '',
      label: obs.label ?? '',
      sourceUri: obs.sourceUri ?? '',
      present: Boolean(obs.present),
    })),
    overriddenFields: raw.overriddenFields ?? [],
  };
}

export interface EditGalleryItemInput {
  readonly itemId: string;
  readonly title?: string;
  readonly category?: string;
  readonly creator?: string;
  readonly sourceUri?: string;
  readonly updateGameLink?: boolean;
  readonly gameId?: string;
  readonly gameTitle?: string;
  readonly updateTags?: boolean;
  readonly tags?: readonly string[];
  readonly updateFavorite?: boolean;
  readonly favorite?: boolean;
  readonly updateRating?: boolean;
  readonly rating?: number;
  readonly updateNotes?: boolean;
  readonly notes?: string;
}

export function createGalleryApi(api: PluginApiClient) {
  return {
    async inspectGallery(): Promise<GalleryOverview> {
      const data = await api.fetchJson<{
        permissions?: { canEdit?: boolean; canManageOrigins?: boolean };
        scanners?: Array<{ id?: string; displayName?: string; description?: string }>;
        origins?: RawOrigin[];
        accountProviders?: Array<{
          id?: string;
          displayName?: string;
          loginUri?: string;
          usesToken?: boolean;
          credentialLabel?: string;
        }>;
        catalogs?: Array<{
          id?: string;
          displayName?: string;
          available?: boolean;
          supportsHashLookup?: boolean;
          statusText?: string;
        }>;
        scopeCounts?: {
          all?: number;
          local?: number;
          online?: number;
          sets?: number;
          needsMatch?: number;
          favorites?: number;
        };
        categories?: string[];
        creators?: string[];
        tags?: string[];
        linkedGames?: Array<{ gameId?: string; gameTitle?: string; itemCount?: number }>;
      }>('v1/gallery:inspect');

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
        accountProviders: (data.accountProviders ?? []).map((p) => ({
          id: p.id ?? '',
          displayName: p.displayName ?? '',
          signInPage: p.loginUri ?? '',
          usesToken: Boolean(p.usesToken),
          credentialLabel: p.credentialLabel ?? '',
        })),
        catalogs: (data.catalogs ?? []).map((c) => ({
          id: c.id ?? '',
          displayName: c.displayName ?? '',
          available: Boolean(c.available),
          supportsHashLookup: Boolean(c.supportsHashLookup),
          statusText: c.statusText ?? '',
        })),
        scopeCounts: {
          all: data.scopeCounts?.all ?? 0,
          local: data.scopeCounts?.local ?? 0,
          online: data.scopeCounts?.online ?? 0,
          sets: data.scopeCounts?.sets ?? 0,
          needsMatch: data.scopeCounts?.needsMatch ?? 0,
          favorites: data.scopeCounts?.favorites ?? 0,
        },
        categories: data.categories ?? [],
        creators: data.creators ?? [],
        tags: data.tags ?? [],
        linkedGames: (data.linkedGames ?? []).map((g) => ({
          gameId: g.gameId ?? '',
          gameTitle: g.gameTitle ?? '',
          itemCount: g.itemCount ?? 0,
        })),
      };
    },

    async queryItems(params: GalleryQueryParams): Promise<GalleryItemSummary[]> {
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
      if (params.creator) {
        search.set('creator', params.creator);
      }
      if (params.tag) {
        search.set('tag', params.tag);
      }
      if (params.aspectBucket) {
        search.set('aspect_bucket', params.aspectBucket);
      }
      if (params.gameId) {
        search.set('game_id', params.gameId);
      }
      if (params.originId) {
        search.set('origin_id', params.originId);
      }
      if (params.colorGrid) {
        search.set('color_grid', params.colorGrid);
      }
      search.set('sort', params.sort);
      const data = await api.fetchJson<{ items?: RawSummary[] }>(
        `v1/items:query?${search.toString()}`,
      );
      return (data.items ?? []).map(mapSummary);
    },

    async inspectItem(itemId: string): Promise<GalleryItemDetail> {
      const data = await api.fetchJson<{ detail?: RawDetail }>(
        `v1/items/${encodeURIComponent(itemId)}:inspectGalleryItem`,
      );
      return mapDetail(data.detail ?? {});
    },

    async scanOrigin(scanner: string, rootPath: string, label: string): Promise<GalleryScanResult> {
      const data = await api.fetchJson<{
        origin?: RawOrigin;
        scannedFiles?: number;
        itemsAffected?: number;
        unreadablePaths?: string[];
      }>('v1/origins:scanGalleryOrigin', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ scanner, rootPath, label }),
      });
      return {
        origin: mapOrigin(data.origin ?? {}),
        scannedFiles: data.scannedFiles ?? 0,
        itemsAffected: data.itemsAffected ?? 0,
        unreadablePaths: data.unreadablePaths ?? [],
      };
    },

    async removeOrigin(originId: string): Promise<void> {
      await api.fetchJson(`v1/origins/${encodeURIComponent(originId)}:removeGalleryOrigin`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({}),
      });
    },

    async connectAccount(
      provider: string,
      secret: string,
    ): Promise<{ connection: GalleryOriginInfo; syncedCount: number }> {
      const data = await api.fetchJson<{ connection?: RawOrigin; syncedCount?: number }>(
        'v1/connections:connectGalleryAccount',
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ provider, secret }),
        },
      );
      return {
        connection: mapOrigin(data.connection ?? {}),
        syncedCount: data.syncedCount ?? 0,
      };
    },

    async syncConnection(
      connectionId: string,
    ): Promise<{ connection: GalleryOriginInfo; syncedCount: number }> {
      const data = await api.fetchJson<{ connection?: RawOrigin; syncedCount?: number }>(
        `v1/connections/${encodeURIComponent(connectionId)}:syncGalleryConnection`,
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

    async disconnectConnection(connectionId: string): Promise<GalleryOriginInfo> {
      const data = await api.fetchJson<{ connection?: RawOrigin }>(
        `v1/connections/${encodeURIComponent(connectionId)}:disconnectGalleryConnection`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({}),
        },
      );
      return mapOrigin(data.connection ?? {});
    },

    async searchCatalog(provider: string, query: string): Promise<GalleryCatalogHit[]> {
      const search = new URLSearchParams({ provider, query });
      const data = await api.fetchJson<{
        hits?: Array<{
          provider?: string;
          externalId?: string;
          title?: string;
          creator?: string;
          category?: string;
          sourceUri?: string;
          tags?: string[];
          summary?: string;
          captureTime?: string | null;
          contentMd5?: string;
        }>;
      }>(`v1/galleryCatalog:search?${search.toString()}`);
      return (data.hits ?? []).map((hit) => ({
        provider: hit.provider ?? provider,
        externalId: hit.externalId ?? '',
        title: hit.title ?? '',
        creator: hit.creator ?? '',
        category: hit.category ?? '',
        sourceUri: hit.sourceUri ?? '',
        tags: hit.tags ?? [],
        summary: hit.summary ?? '',
        captureTime: hit.captureTime ?? null,
        contentMd5: hit.contentMd5 ?? '',
      }));
    },

    async linkCatalog(
      itemId: string,
      provider: string,
      externalId: string,
    ): Promise<GalleryItemDetail> {
      const data = await api.fetchJson<{ detail?: RawDetail }>(
        `v1/items/${encodeURIComponent(itemId)}:linkGalleryCatalog`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ provider, externalId }),
        },
      );
      return mapDetail(data.detail ?? {});
    },

    async unlinkCatalog(itemId: string, provider: string): Promise<GalleryItemDetail> {
      const data = await api.fetchJson<{ detail?: RawDetail }>(
        `v1/items/${encodeURIComponent(itemId)}:unlinkGalleryCatalog`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ provider }),
        },
      );
      return mapDetail(data.detail ?? {});
    },

    async fillItem(itemId: string): Promise<{ detail: GalleryItemDetail; linkedCount: number }> {
      const data = await api.fetchJson<{ detail?: RawDetail; linkedCount?: number }>(
        `v1/items/${encodeURIComponent(itemId)}:fillGalleryItem`,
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

    async editItem(input: EditGalleryItemInput): Promise<GalleryItemDetail> {
      const body: Record<string, unknown> = {};
      if (input.title !== undefined) {
        body.title = input.title;
      }
      if (input.category !== undefined) {
        body.category = input.category;
      }
      if (input.creator !== undefined) {
        body.creator = input.creator;
      }
      if (input.sourceUri !== undefined) {
        body.sourceUri = input.sourceUri;
      }
      if (input.updateGameLink) {
        body.updateGameLink = true;
        body.gameId = input.gameId ?? '';
        body.gameTitle = input.gameTitle ?? '';
      }
      if (input.updateTags) {
        body.updateTags = true;
        body.tags = [...(input.tags ?? [])];
      }
      if (input.updateFavorite) {
        body.updateFavorite = true;
        body.favorite = Boolean(input.favorite);
      }
      if (input.updateRating) {
        body.updateRating = true;
        body.rating = input.rating ?? 0;
      }
      if (input.updateNotes) {
        body.updateNotes = true;
        body.notes = input.notes ?? '';
      }

      const data = await api.fetchJson<{ detail?: RawDetail }>(
        `v1/items/${encodeURIComponent(input.itemId)}:editGalleryItem`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(body),
        },
      );
      return mapDetail(data.detail ?? {});
    },

    async groupItems(itemIds: readonly string[], title: string): Promise<GalleryItemDetail> {
      const data = await api.fetchJson<{ detail?: RawDetail }>('v1/items:group', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ itemIds: [...itemIds], title }),
      });
      return mapDetail(data.detail ?? {});
    },

    async splitItem(itemId: string): Promise<GalleryItemSummary[]> {
      const data = await api.fetchJson<{ items?: RawSummary[] }>(
        `v1/items/${encodeURIComponent(itemId)}:splitGalleryItem`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({}),
        },
      );
      return (data.items ?? []).map(mapSummary);
    },

    async listGamesForLink(): Promise<GameChoiceOption[]> {
      try {
        const data = await api.fetchJson<{ items?: Array<{ id?: string; title?: string }> }>(
          '/api/plugins/lazytuihub.plugin.tuihub.games/v1/shelf:query?scope=All&sort=Title',
        );
        return (data.items ?? [])
          .filter((item) => item.id && item.title)
          .map((item) => ({ id: item.id as string, title: item.title as string }));
      } catch {
        return [];
      }
    },
  };
}
