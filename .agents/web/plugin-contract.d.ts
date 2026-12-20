export type ColorScheme = 'light' | 'dark';

export type HostNotificationTone = 'info' | 'positive' | 'notice' | 'negative';

export interface HostNotification {
  readonly tone: HostNotificationTone;
  readonly title: string;
  readonly description?: string;
}

export interface PluginSessionGrant {
  readonly resource: string;
  readonly modes?: readonly string[];
  readonly denied?: boolean;
}

export type PluginAccessMode = 'read' | 'write' | 'read-write' | 'manage' | 'all';

export type PluginAuthorizationFlowStatus =
  | 'pending'
  | 'approved'
  | 'denied'
  | 'cancelled'
  | 'expired';

export interface PluginAuthorizationRequest {
  readonly resourceUri: string;
  readonly mode: PluginAccessMode;
  readonly targetSubject?: string;
  readonly subjectKind?: 'principal' | 'group';
  readonly denied?: boolean;
  readonly reason?: string;
  readonly metadata?: Readonly<Record<string, string>>;
}

export interface PluginAuthorizationFlow {
  readonly flowId: string;
  readonly status: PluginAuthorizationFlowStatus;
  readonly resourceUri: string;
  readonly mode: string;
  readonly denied: boolean;
  readonly requesterPrincipalId: string;
  readonly requesterDisplayName: string;
  readonly targetSubject: string;
  readonly subjectKind: 'principal' | 'group';
  readonly reason?: string | null;
  readonly resolutionNote?: string | null;
  readonly externalUri?: string | null;
  readonly createTime: string;
  readonly updateTime: string;
  readonly resolveTime?: string | null;
  readonly resolver?: string | null;
}

/**
 * UI-level permission helper and asynchronous authorization flow bridge.
 *
 * - `allows` evaluates the current session's compiled grants (Explicit-Deny-Wins
 *   and credential ceiling) for UI hints only; server endpoints remain authoritative.
 * - `initiateAuthorization` delegates an authorization request to the active
 *   permission provider and returns the resulting flow status so the plugin UI
 *   can render its own feedback.
 */
export interface PluginAccessClient {
  allows(uri: string, mode: PluginAccessMode): boolean;
  initiateAuthorization(request: PluginAuthorizationRequest): Promise<PluginAuthorizationFlow>;
}

export interface PluginSessionSummary {
  readonly username: string;
  readonly space: string;
  readonly expiresAt?: string | null;
  readonly grants: readonly PluginSessionGrant[];
}

export interface WebHostEvent<TPayload = unknown> {
  readonly pluginId: string;
  readonly type: string;
  readonly payload: TPayload;
  readonly timestamp: string;
}

export interface NavigateOptions {
  readonly replace?: boolean;
}

export interface SubscribableValue<T> {
  get(): T;
  subscribe(listener: () => void): () => void;
}

/**
 * Cluster- and plugin-scoped browser storage isolated under a host-managed key
 * prefix (`lth:{clusterId}:{pluginId}:`) so plugins never collide in `localStorage`.
 */
export interface PluginScopedStorage {
  get<T = unknown>(key: string): T | null;
  set<T = unknown>(key: string, value: T): void;
  remove(key: string): void;
}

/**
 * Sub-routing scoped under `/plugins/{pluginId}/{pageId}`.
 *
 * - `path` is the sub-path relative to that page base (empty string at page root).
 * - `searchParams` reflects the current URL query parameters.
 * - `navigate` resolves sub-paths inside `/plugins/{pluginId}/{pageId}`.
 * - `subscribe` fires only for navigations within this plugin page.
 */
export interface PluginScopedNavigation {
  readonly path: string;
  readonly searchParams: URLSearchParams;
  navigate(subPath: string, options?: NavigateOptions): void;
  subscribe(listener: () => void): () => void;
}

/**
 * Foreground-scoped keyboard shortcut registry. Registered shortcuts fire only
 * while this plugin page is the active foreground view and no host top-layer
 * modal, editable input control, or IME composition session is active.
 */
export interface PluginShortcutRegistry {
  register(combo: string, handler: (event: KeyboardEvent) => void): () => void;
}

/**
 * Live server-sent event subscription pre-filtered to events whose `pluginId`
 * matches this plugin's identifier.
 */
export interface PluginEventStream {
  subscribe<TPayload = unknown>(
    type: string,
    listener: (event: WebHostEvent<TPayload>) => void,
  ): () => void;
  subscribeAll(listener: (event: WebHostEvent) => void): () => void;
}

/**
 * Structural error contract rejected by `PluginApiClient.fetchJson` when an
 * HTTP response fails. Endpoints emitting AIP-193 `google.rpc.ErrorInfo`
 * populate `reason`, `domain`, and `metadata` so plugins can localize errors
 * without sharing Host error classes across bundle boundaries.
 */
export interface PluginApiError extends Error {
  readonly status: number;
  readonly reason?: string | null;
  readonly domain?: string | null;
  readonly metadata?: Readonly<Record<string, string>>;
}

/**
 * Authenticated HTTP client bound to the host session and mount lifecycle.
 *
 * - Relative URLs without a leading `/` resolve against `/api/plugins/{pluginId}/`
 *   (the plugin's own endpoint namespace).
 * - Root-relative URLs starting with `/` resolve against the host origin root
 *   (for example `/api/plugins/<otherPluginId>/v1/...` or `/api/v1/...`).
 * - Requests automatically include host auth/space headers and abort with
 *   `context.signal` (combined with any caller-supplied `init.signal`).
 * - Failed `fetchJson` requests reject with a `PluginApiError`.
 */
export interface PluginApiClient {
  fetch(input: string, init?: RequestInit): Promise<Response>;
  fetchJson<T>(input: string, init?: RequestInit): Promise<T>;
}

export type PluginMediaSleepTimer = 'off' | '15m' | '30m' | 'track';

export interface PluginMediaTrack {
  readonly id: string;
  readonly title: string;
  readonly subtitle?: string;
  readonly coverUrl?: string | null;
  readonly streamUrl: string;
  readonly startSec?: number;
  readonly endSec?: number | null;
  readonly initialPositionSec?: number;
  readonly targetHref?: string;
  readonly onReportProgress?: (positionSec: number, completed: boolean) => void;
}

export interface PluginMediaSnapshot {
  readonly ownerPluginId: string | null;
  readonly queue: readonly PluginMediaTrack[];
  readonly currentIndex: number;
  readonly currentTrack: PluginMediaTrack | null;
  readonly playing: boolean;
  readonly currentTimeSec: number;
  readonly durationSec: number;
  readonly volume: number;
  readonly muted: boolean;
  readonly playbackRate: number;
  readonly sleepTimer: PluginMediaSleepTimer;
}

export interface PluginMediaController {
  readonly state: SubscribableValue<PluginMediaSnapshot>;
  playQueue(tracks: readonly PluginMediaTrack[], startIndex?: number): void;
  togglePlay(): void;
  pause(): void;
  seek(positionSec: number): void;
  next(): void;
  previous(): void;
  setVolume(volume: number): void;
  setMuted(muted: boolean): void;
  setPlaybackRate(rate: number): void;
  setSleepTimer(mode: PluginMediaSleepTimer): void;
  clear(): void;
}

/**
 * Runtime host context passed to a plugin's `mount(container, context)` entry
 * point and subsequent `update(context)` callbacks.
 *
 * The host preserves a single stable `PluginMountContext` object identity across
 * `mount()` and `update(context)` for the lifetime of a mount; dynamic properties
 * (`reducedMotion`, `accessEnabled`, `session`, and `activePluginIds`) are live
 * getters that always reflect the latest host state. `locale` and `theme` are
 * live `SubscribableValue` handles that notify mounted plugins on runtime
 * language or color-scheme changes without remounting.
 */
export interface PluginMountContext {
  readonly pluginId: string;
  readonly pageId: string;
  readonly locale: SubscribableValue<string>;
  readonly reducedMotion: boolean;
  readonly accessEnabled: boolean;
  readonly session: PluginSessionSummary | null;
  readonly activePluginIds: readonly string[];
  readonly signal: AbortSignal;
  readonly theme: SubscribableValue<ColorScheme>;
  readonly storage: PluginScopedStorage;
  readonly navigation: PluginScopedNavigation;
  readonly shortcuts: PluginShortcutRegistry;
  readonly events: PluginEventStream;
  readonly api: PluginApiClient;
  readonly access: PluginAccessClient;
  readonly media: PluginMediaController;
  notify(notification: HostNotification): void;
  browseDirectory(initialPath?: string): Promise<string | null>;
  setPageBadge(count: number | null): void;
  openResource(uri: string): boolean;
}

export interface PluginMountHandle {
  unmount(): void;
  update?(context: PluginMountContext): void;
}

export type PluginCleanup = () => void;

export interface PluginWebModule {
  mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle | PluginCleanup;
}
