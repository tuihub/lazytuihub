export type ShelfScope = 'All' | 'Installed' | 'Online' | 'Needs match';
export type ShelfSort = 'Title' | 'Recently played' | 'Most played';
export type ViewMode = 'grid' | 'table';
export type MainSection = 'library' | 'sources';

interface GamesPermissions {
  readonly canAdd: boolean;
  readonly canViewSources: boolean;
  readonly canManageSources: boolean;
}

export interface ProviderInfo {
  readonly id: string;
  readonly usesToken: boolean;
  readonly syncOnConnect: boolean;
  readonly credentialLabel: string;
  readonly signInPage: string;
}

interface OfflineCatalogInfo {
  readonly providerId: string;
  readonly databasePath: string;
  readonly available: boolean;
}

interface ScannerInfo {
  readonly id: string;
  readonly name: string;
  readonly description: string;
}

interface GameOriginBasic {
  readonly id: string;
  readonly provider: string;
  readonly externalId: string;
  readonly label: string;
  readonly local: boolean;
  readonly connected: boolean;
  readonly lastSync: string | null;
}

export interface GameOriginView extends GameOriginBasic {
  readonly count: number;
  readonly hasNews: boolean;
}

interface ScopeCounts {
  readonly all: number;
  readonly installed: number;
  readonly online: number;
  readonly needsMatch: number;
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
  readonly accounts: number;
  readonly installations: number;
  readonly cover: string | null;
  readonly totalMinutes: number | null;
  readonly lastPlayed: string | null;
  readonly aliases: readonly string[];
  readonly providers: readonly string[];
  readonly needsMatch: boolean;
  readonly summary: string;
}

export interface GameEntry {
  readonly id: string;
  readonly title: string;
  readonly categories: readonly string[];
}

interface GameFieldView {
  readonly name: string;
  readonly value: string;
  readonly source: string;
}

export interface GameMetadata {
  readonly provider: string;
  readonly externalId: string;
  readonly title: string;
  readonly url: string;
  readonly description?: string | null;
  readonly imageUrl?: string | null;
  readonly releaseDate?: string | null;
  readonly alternativeTitle?: string | null;
  readonly developers?: readonly string[] | null;
  readonly publishers?: readonly string[] | null;
  readonly otherTitles?: readonly string[] | null;
}

interface GameSession {
  readonly device: string;
  readonly start: string;
  readonly duration: string;
}

interface GameActivity {
  readonly totalMinutes: number | null;
  readonly recentMinutes: number | null;
  readonly lastPlayed: string | null;
  readonly platformMinutes: Readonly<Record<string, number>>;
}

interface InstallationEvidence {
  readonly store: string | null;
  readonly engine: string | null;
  readonly signals: readonly string[];
  readonly titleFile: string | null;
  readonly rule: string | null;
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
  readonly authorizationUrl: string | null;
}

export interface PendingConnectionStatus {
  readonly status: 'pending' | 'connected' | 'failed';
  readonly origin: GameOriginBasic | null;
  readonly error: string | null;
}

export interface ScanSummary {
  readonly found: number;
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
