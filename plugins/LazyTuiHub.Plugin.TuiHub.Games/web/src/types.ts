export type ShelfScope = 'All' | 'Installed' | 'Online' | 'Needs match';
export type ShelfSort = 'Title' | 'Recently played' | 'Most played';
export type ViewMode = 'grid' | 'compact' | 'table';
export type MainSection = 'library' | 'sources';
export type GamesLayoutMode = 'wide' | 'medium' | 'mobile';

export interface GamesPermissions {
  readonly canAdd: boolean;
  readonly canViewSources: boolean;
  readonly canManageSources: boolean;
}

export interface ProviderInfo {
  readonly id: string;
  readonly usesToken: boolean;
  readonly autoSync: boolean;
  readonly credentialLabel: string;
  readonly loginUri: string;
}

export interface OfflineCatalogInfo {
  readonly providerId: string;
  readonly databasePath: string;
  readonly available: boolean;
}

export interface ScannerInfo {
  readonly id: string;
  readonly displayName: string;
  readonly description: string;
}

export interface GameOriginBasic {
  readonly id: string;
  readonly provider: string;
  readonly externalId: string;
  readonly label: string;
  readonly local: boolean;
  readonly connected: boolean;
  readonly lastSyncTime: string | null;
  readonly revision: number;
}

export interface GameOriginView extends GameOriginBasic {
  readonly gameCount: number;
  readonly hasNews: boolean;
}

export interface ScopeCounts {
  readonly allCount: number;
  readonly installedCount: number;
  readonly onlineCount: number;
  readonly needsMatchCount: number;
}

export interface GamesOverview {
  readonly permissions: GamesPermissions;
  readonly providers: readonly ProviderInfo[];
  readonly catalogProviders: readonly string[];
  readonly offlineCatalogs: readonly OfflineCatalogInfo[];
  readonly scanners: readonly ScannerInfo[];
  readonly origins: readonly GameOriginView[];
  readonly categories: readonly string[];
  readonly providerFilters: readonly string[];
  readonly scopeCounts: ScopeCounts;
  readonly editableFields: readonly string[];
}

export interface GameShelfItem {
  readonly id: string;
  readonly title: string;
  readonly accountCount: number;
  readonly installationCount: number;
  readonly coverUri: string | null;
  readonly iconUri: string | null;
  readonly totalMinutes: number | null;
  readonly lastPlayTime: string | null;
  readonly aliases: readonly string[];
  readonly categories: readonly string[];
  readonly providers: readonly string[];
  readonly released: string;
  readonly developers: string;
  readonly needsMatch: boolean;
  readonly summary: string;
}

export interface GameEntry {
  readonly id: string;
  readonly title: string;
  readonly categories: readonly string[];
}

export interface GameFieldView {
  readonly field: string;
  readonly value: string;
  readonly source: string;
}

export interface GameMetadata {
  readonly provider: string;
  readonly externalId: string;
  readonly title: string;
  readonly uri: string;
  readonly description: string | null;
  readonly imageUri: string | null;
  readonly released: string | null;
  readonly alternativeTitle: string | null;
  readonly developers: readonly string[];
  readonly publishers: readonly string[];
  readonly sourceKind: string | null;
  readonly otherTitles: readonly string[];
}

export interface GameSession {
  readonly device: string;
  readonly startTime: string;
  readonly duration: string;
}

export interface GameActivity {
  readonly totalMinutes: number | null;
  readonly recentMinutes: number | null;
  readonly lastPlayTime: string | null;
  readonly platformMinutes: Readonly<Record<string, number>>;
  readonly iconUri: string | null;
}

export interface InstallationEvidence {
  readonly store: string | null;
  readonly engine: string | null;
  readonly signals: readonly string[];
  readonly entries: readonly string[];
  readonly titleFile: string | null;
  readonly rule: string | null;
  readonly hints: Readonly<Record<string, string>>;
}

export interface GameAvailability {
  readonly origin: string;
  readonly provider: string;
  readonly label: string;
  readonly sourceId: string;
  readonly status: string;
  readonly location: string | null;
  readonly activity: GameActivity | null;
  readonly installation: InstallationEvidence | null;
}

export interface GameDetail {
  readonly entry: GameEntry;
  readonly canEdit: boolean;
  readonly hasNews: boolean;
  readonly fields: readonly GameFieldView[];
  readonly overrides: Readonly<Record<string, string>>;
  readonly sources: readonly GameMetadata[];
  readonly sessions: readonly GameSession[];
  readonly availability: readonly GameAvailability[];
}

export interface CatalogCandidate {
  readonly provider: string;
  readonly id: string;
}

export interface ConnectionAttemptResponse {
  readonly status: 'connected' | 'pending';
  readonly origin: GameOriginBasic | null;
  readonly pendingId: string | null;
  readonly authorizationUri: string | null;
}

export interface PendingConnectionStatus {
  readonly status: 'pending' | 'connected' | 'failed';
  readonly origin: GameOriginBasic | null;
  readonly error: string | null;
}

export interface ScanSummary {
  readonly foundCount: number;
  readonly unreadable: readonly string[];
}

export interface ShelfQueryParams {
  readonly query: string;
  readonly category: string | null;
  readonly provider: string | null;
  readonly scope: ShelfScope;
  readonly sort: ShelfSort;
  readonly connection: string | null;
}

export type ActiveDialog =
  | { readonly type: 'add-game' }
  | { readonly type: 'connect-account'; readonly defaultProvider?: string }
  | { readonly type: 'scan-directory' }
  | { readonly type: 'identify-game'; readonly gameId: string }
  | { readonly type: 'edit-metadata'; readonly gameId: string }
  | {
      readonly type: 'reassign-observation';
      readonly gameId: string;
      readonly gameTitle: string;
      readonly observation: GameAvailability;
    };
