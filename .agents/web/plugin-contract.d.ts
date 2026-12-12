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
}

export interface PluginSessionSummary {
  readonly username: string;
  readonly account: string;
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

export interface PluginScopedStorage {
  get<T = unknown>(key: string): T | null;
  set<T = unknown>(key: string, value: T): void;
  remove(key: string): void;
}

export interface PluginScopedNavigation {
  readonly path: string;
  readonly searchParams: URLSearchParams;
  navigate(subPath: string, options?: NavigateOptions): void;
  subscribe(listener: () => void): () => void;
}

export interface PluginShortcutRegistry {
  register(combo: string, handler: (event: KeyboardEvent) => void): () => void;
}

export interface PluginEventStream {
  subscribe<TPayload = unknown>(
    type: string,
    listener: (event: WebHostEvent<TPayload>) => void,
  ): () => void;
  subscribeAll(listener: (event: WebHostEvent) => void): () => void;
}

export interface PluginApiClient {
  fetch(input: string, init?: RequestInit): Promise<Response>;
  fetchJson<T>(input: string, init?: RequestInit): Promise<T>;
}

export interface PluginMountContext {
  readonly pluginId: string;
  readonly pageId: string;
  readonly locale: string;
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
  notify(notification: HostNotification): void;
  browseDirectory(initialPath?: string): Promise<string | null>;
  setPageBadge(count: number | null): void;
}

export interface PluginMountHandle {
  unmount(): void;
  update?(context: PluginMountContext): void;
}

export type PluginCleanup = () => void;

export interface PluginWebModule {
  mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle | PluginCleanup;
}
