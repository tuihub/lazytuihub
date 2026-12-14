export type GalleryScope =
  | 'all'
  | 'local'
  | 'online'
  | 'sets'
  | 'needs-match'
  | 'favorites'
  | 'origins';

export type GalleryViewMode = 'waterfall' | 'grid' | 'table';
export type GallerySortKey = 'recent' | 'captured' | 'title' | 'rating' | 'size';
export type GalleryAspectBucket = 'landscape' | 'ultrawide' | 'portrait' | 'square';

export interface GalleryPermissions {
  readonly canEdit: boolean;
  readonly canManageOrigins: boolean;
}

export interface GalleryScannerInfo {
  readonly id: string;
  readonly displayName: string;
  readonly description: string;
}

export interface GalleryAccountProviderInfo {
  readonly id: string;
  readonly displayName: string;
  readonly signInPage: string;
  readonly usesToken: boolean;
  readonly credentialLabel: string;
}

export interface GalleryCatalogInfo {
  readonly id: string;
  readonly displayName: string;
  readonly available: boolean;
  readonly supportsHashLookup: boolean;
  readonly statusText: string;
}

export interface GalleryOriginInfo {
  readonly id: string;
  readonly scanner: string;
  readonly rootPath: string;
  readonly label: string;
  readonly lastSyncTime: string | null;
  readonly assetCount: number;
  readonly local: boolean;
  readonly connected: boolean;
  readonly externalId: string;
}

export interface GalleryScopeCounts {
  readonly all: number;
  readonly local: number;
  readonly online: number;
  readonly sets: number;
  readonly needsMatch: number;
  readonly favorites: number;
}

export interface LinkedGameFacet {
  readonly gameId: string;
  readonly gameTitle: string;
  readonly itemCount: number;
}

export interface GalleryOverview {
  readonly permissions: GalleryPermissions;
  readonly scanners: readonly GalleryScannerInfo[];
  readonly origins: readonly GalleryOriginInfo[];
  readonly accountProviders: readonly GalleryAccountProviderInfo[];
  readonly catalogs: readonly GalleryCatalogInfo[];
  readonly scopeCounts: GalleryScopeCounts;
  readonly categories: readonly string[];
  readonly creators: readonly string[];
  readonly tags: readonly string[];
  readonly linkedGames: readonly LinkedGameFacet[];
}

export interface GalleryItemSummary {
  readonly id: string;
  readonly category: string;
  readonly title: string;
  readonly creator: string;
  readonly sourceUri: string;
  readonly gameId: string;
  readonly gameTitle: string;
  readonly externalHint: string;
  readonly tags: readonly string[];
  readonly favorite: boolean;
  readonly rating: number;
  readonly pageCount: number;
  readonly width: number;
  readonly height: number;
  readonly aspectBucket: string;
  readonly format: string;
  readonly sizeBytes: number;
  readonly dominantColor: string;
  readonly thumbnailUri: string;
  readonly originalUri: string;
  readonly captureTime: string | null;
  readonly createTime: string;
  readonly present: boolean;
  readonly matchedPageIndex: number;
  readonly hasLocal: boolean;
  readonly hasOnline: boolean;
  readonly needsMatch: boolean;
}

export interface GalleryObservationView {
  readonly originId: string;
  readonly device: string;
  readonly path: string;
  readonly present: boolean;
  readonly provider: string;
  readonly externalId: string;
}

export interface GalleryCatalogLinkView {
  readonly provider: string;
  readonly externalId: string;
  readonly title: string;
  readonly creator: string;
  readonly category: string;
  readonly sourceUri: string;
  readonly tags: readonly string[];
  readonly summary: string;
  readonly importTime: string | null;
}

export interface GalleryAccountObservationView {
  readonly connectionId: string;
  readonly provider: string;
  readonly externalId: string;
  readonly status: string;
  readonly label: string;
  readonly sourceUri: string;
  readonly present: boolean;
}

export interface GalleryCatalogHit {
  readonly provider: string;
  readonly externalId: string;
  readonly title: string;
  readonly creator: string;
  readonly category: string;
  readonly sourceUri: string;
  readonly tags: readonly string[];
  readonly summary: string;
  readonly captureTime: string | null;
  readonly contentMd5: string;
}

export interface GalleryAssetView {
  readonly id: string;
  readonly pageIndex: number;
  readonly sha256: string;
  readonly md5: string;
  readonly width: number;
  readonly height: number;
  readonly aspectBucket: string;
  readonly format: string;
  readonly sizeBytes: number;
  readonly dominantColor: string;
  readonly caption: string;
  readonly thumbnailUri: string;
  readonly originalUri: string;
  readonly captureTime: string | null;
  readonly observations: readonly GalleryObservationView[];
}

export interface GalleryItemDetail {
  readonly summary: GalleryItemSummary;
  readonly notes: string;
  readonly canEdit: boolean;
  readonly pages: readonly GalleryAssetView[];
  readonly catalogLinks: readonly GalleryCatalogLinkView[];
  readonly accountObservations: readonly GalleryAccountObservationView[];
  readonly overriddenFields: readonly string[];
}

export interface GalleryScanResult {
  readonly origin: GalleryOriginInfo;
  readonly scannedFiles: number;
  readonly itemsAffected: number;
  readonly unreadablePaths: readonly string[];
}

export interface GalleryQueryParams {
  readonly query: string;
  readonly scope: GalleryScope;
  readonly category: string | null;
  readonly creator: string | null;
  readonly tag: string | null;
  readonly aspectBucket: string | null;
  readonly gameId: string | null;
  readonly originId: string | null;
  readonly sort: GallerySortKey;
  readonly colorGrid: string;
}

export interface GameChoiceOption {
  readonly id: string;
  readonly title: string;
}
