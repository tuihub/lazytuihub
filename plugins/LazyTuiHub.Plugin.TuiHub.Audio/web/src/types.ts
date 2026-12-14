export type AudioScope =
  | 'all'
  | 'continue'
  | 'local'
  | 'online'
  | 'needs-match'
  | 'favorites'
  | 'origins';

export type AudioSortKey = 'recent' | 'played' | 'title' | 'rating' | 'duration';

export interface AudioPermissions {
  readonly canEdit: boolean;
  readonly canManageOrigins: boolean;
}

export interface AudioScannerInfo {
  readonly id: string;
  readonly displayName: string;
  readonly description: string;
}

export interface AudioAccountProviderInfo {
  readonly id: string;
  readonly displayName: string;
  readonly signInPage: string;
  readonly usesToken: boolean;
  readonly credentialLabel: string;
}

export interface AudioOriginInfo {
  readonly id: string;
  readonly scanner: string;
  readonly rootPath: string;
  readonly label: string;
  readonly lastSyncTime: string | null;
  readonly workCount: number;
  readonly local: boolean;
  readonly connected: boolean;
  readonly externalId: string;
}

export interface AudioCatalogInfo {
  readonly providerId: string;
  readonly displayName: string;
  readonly available: boolean;
  readonly detail: string;
  readonly supportsCodeLookup: boolean;
}

export interface AudioPlaylistInfo {
  readonly id: string;
  readonly displayName: string;
  readonly description: string;
  readonly trackIds: readonly string[];
  readonly updateTime: string;
}

export interface AudioScopeCounts {
  readonly all: number;
  readonly continueListening: number;
  readonly local: number;
  readonly online: number;
  readonly needsMatch: number;
  readonly favorites: number;
}

export interface AudioOverview {
  readonly permissions: AudioPermissions;
  readonly scanners: readonly AudioScannerInfo[];
  readonly origins: readonly AudioOriginInfo[];
  readonly catalogs: readonly AudioCatalogInfo[];
  readonly accountProviders: readonly AudioAccountProviderInfo[];
  readonly playlists: readonly AudioPlaylistInfo[];
  readonly scopeCounts: AudioScopeCounts;
  readonly categories: readonly string[];
  readonly circles: readonly string[];
  readonly voiceActors: readonly string[];
  readonly tags: readonly string[];
}

export interface AudioProgressView {
  readonly trackId: string;
  readonly variantKey: string;
  readonly positionSec: number;
  readonly completed: boolean;
  readonly lastPlayTime: string;
}

export interface AudioWorkSummary {
  readonly id: string;
  readonly category: string;
  readonly title: string;
  readonly altTitle: string;
  readonly releaseCode: string;
  readonly circle: string;
  readonly composer: string;
  readonly voiceActors: readonly string[];
  readonly released: string;
  readonly tags: readonly string[];
  readonly favorite: boolean;
  readonly rating: number;
  readonly preferredVariant: string;
  readonly variants: readonly string[];
  readonly trackCount: number;
  readonly totalDurationSec: number;
  readonly hasLossless: boolean;
  readonly hasScript: boolean;
  readonly coverUri: string;
  readonly progress: AudioProgressView | null;
  readonly present: boolean;
  readonly createTime: string;
  readonly gameId: string;
  readonly gameTitle: string;
  readonly hasLocal: boolean;
  readonly hasOnline: boolean;
  readonly needsMatch: boolean;
}

export interface AudioVariantView {
  readonly key: string;
  readonly label: string;
  readonly trackCount: number;
  readonly totalDurationSec: number;
  readonly lossless: boolean;
}

export interface AudioTrackView {
  readonly id: string;
  readonly variantKey: string;
  readonly discNumber: number;
  readonly trackNumber: number;
  readonly title: string;
  readonly artist: string;
  readonly format: string;
  readonly bitrateKbps: number;
  readonly sampleRateHz: number;
  readonly lossless: boolean;
  readonly durationSec: number;
  readonly isCueVirtual: boolean;
  readonly clipStartSec: number;
  readonly clipEndSec: number;
  readonly filePath: string;
  readonly scriptAttachmentId: string;
  readonly streamUri: string;
}

export interface AudioAttachmentView {
  readonly id: string;
  readonly kind: string;
  readonly title: string;
  readonly format: string;
  readonly trackId: string;
  readonly sizeBytes: number;
  readonly fileUri: string;
}

export interface AudioCatalogLinkView {
  readonly providerId: string;
  readonly externalId: string;
  readonly title: string;
  readonly sourceUri: string;
  readonly released: string;
}

export interface AudioWorkObservationView {
  readonly connectionId: string;
  readonly local: boolean;
  readonly provider: string;
  readonly externalId: string;
  readonly rootPath: string;
  readonly status: string;
  readonly label: string;
  readonly present: boolean;
}

export interface AudioWorkDetail {
  readonly summary: AudioWorkSummary;
  readonly notes: string;
  readonly rootPath: string;
  readonly canEdit: boolean;
  readonly variants: readonly AudioVariantView[];
  readonly tracks: readonly AudioTrackView[];
  readonly attachments: readonly AudioAttachmentView[];
  readonly catalogLinks: readonly AudioCatalogLinkView[];
  readonly observations: readonly AudioWorkObservationView[];
  readonly overriddenFields: readonly string[];
}

export interface AudioCatalogCandidate {
  readonly providerId: string;
  readonly externalId: string;
  readonly title: string;
  readonly altTitle: string;
  readonly sourceUri: string;
  readonly summary: string;
  readonly released: string;
  readonly category: string;
  readonly releaseCode: string;
  readonly circle: string;
  readonly composer: string;
}

export interface ScriptCueView {
  readonly cueStartSec: number;
  readonly cueEndSec: number | null;
  readonly text: string;
}

export interface InspectedScript {
  readonly attachmentId: string;
  readonly title: string;
  readonly format: string;
  readonly timed: boolean;
  readonly cues: readonly ScriptCueView[];
}

export interface AudioScanResult {
  readonly origin: AudioOriginInfo;
  readonly worksAffected: number;
  readonly tracksIndexed: number;
  readonly unreadablePaths: readonly string[];
}

export interface AudioFillResult {
  readonly detail: AudioWorkDetail;
  readonly linkedCount: number;
}

export interface AudioConnectionSyncResult {
  readonly connection: AudioOriginInfo;
  readonly syncedCount: number;
}

export interface AudioQueryParams {
  readonly query: string;
  readonly scope: AudioScope;
  readonly category: string | null;
  readonly circle: string | null;
  readonly voiceActor: string | null;
  readonly tag: string | null;
  readonly originId: string | null;
  readonly gameId: string | null;
  readonly playlistId: string | null;
  readonly sort: AudioSortKey;
}
