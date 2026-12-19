import type { ColorScheme, HostNotification } from '@lazytuihub/plugin-contract';
import { ToastQueue } from '@react-spectrum/s2';
import { create } from 'zustand';

const STORAGE_KEYS = {
  colorScheme: 'lth:host:colorScheme',
  reducedMotion: 'lth:host:reducedMotion',
  developerMode: 'lth:host:developerMode',
  localePreference: 'lth:host:localePreference',
  sidebarCollapsed: 'lth:host:sidebarCollapsed',
  authToken: 'lth:host:authToken',
  selectedSpace: 'lth:host:selectedSpace',
} as const;

export type SupportedLocale = 'en-US' | 'zh-CN';
export type LocalePreference = 'system' | SupportedLocale;
export type AuthNoticeCode = 'session_expired' | 'signed_out' | null;

export function resolveSystemLocale(): SupportedLocale {
  const candidates =
    typeof navigator !== 'undefined'
      ? navigator.languages?.length
        ? navigator.languages
        : navigator.language
          ? [navigator.language]
          : []
      : [];
  for (const tag of candidates) {
    const lower = tag.trim().toLowerCase();
    if (lower.startsWith('zh')) {
      return 'zh-CN';
    }
    if (lower.startsWith('en')) {
      return 'en-US';
    }
  }
  return 'en-US';
}

function resolveEffectiveLocale(preference: LocalePreference): SupportedLocale {
  return preference === 'system' ? resolveSystemLocale() : preference;
}

function readStorage(key: string): string | null {
  try {
    return window.localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeStorage(key: string, value: string | null): void {
  try {
    if (value === null) {
      window.localStorage.removeItem(key);
    } else {
      window.localStorage.setItem(key, value);
    }
  } catch {
    // Ignore storage quota or private mode restrictions.
  }
}

function readTabStorage(key: string): string | null {
  try {
    return window.sessionStorage.getItem(key) ?? window.localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeTabStorage(key: string, value: string | null): void {
  try {
    if (value === null) {
      window.sessionStorage.removeItem(key);
      window.localStorage.removeItem(key);
    } else {
      window.sessionStorage.setItem(key, value);
    }
  } catch {
    // Ignore storage quota or private mode restrictions.
  }
}

function initialColorScheme(): ColorScheme {
  const saved = readStorage(STORAGE_KEYS.colorScheme);
  if (saved === 'light' || saved === 'dark') {
    return saved;
  }
  return window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}

function initialReducedMotion(): boolean {
  const saved = readStorage(STORAGE_KEYS.reducedMotion);
  if (saved === 'true') {
    return true;
  }
  if (saved === 'false') {
    return false;
  }
  return Boolean(window.matchMedia?.('(prefers-reduced-motion: reduce)').matches);
}

function initialLocalePreference(): LocalePreference {
  const saved = readStorage(STORAGE_KEYS.localePreference);
  if (saved === 'system' || saved === 'en-US' || saved === 'zh-CN') {
    return saved;
  }
  return 'system';
}

const initialLocalePref = initialLocalePreference();

type SseConnectionState = 'connecting' | 'connected' | 'disconnected';

interface DirectoryPromptRequest {
  initialPath?: string;
  resolve: (selectedPath: string | null) => void;
}

interface ShellState {
  colorScheme: ColorScheme;
  reducedMotion: boolean;
  developerMode: boolean;
  localePreference: LocalePreference;
  locale: SupportedLocale;
  sidebarCollapsed: boolean;
  mobileNavOpen: boolean;
  authToken: string | null;
  selectedSpace: string | null;
  authNotice: AuthNoticeCode;
  sseStatus: SseConnectionState;
  pageBadges: Record<string, number | null>;
  paletteOpen: boolean;
  restartRequired: boolean;
  directoryPrompt: DirectoryPromptRequest | null;

  setColorScheme(scheme: ColorScheme): void;
  toggleColorScheme(): void;
  setReducedMotion(enabled: boolean): void;
  setDeveloperMode(enabled: boolean): void;
  setLocalePreference(preference: LocalePreference): void;
  refreshSystemLocale(): void;
  toggleSidebar(): void;
  setMobileNavOpen(open: boolean): void;
  setCredentials(token: string, selectedSpace?: string | null): void;
  setSelectedSpace(space: string | null): void;
  clearSession(notice?: AuthNoticeCode): void;
  setSseStatus(status: SseConnectionState): void;
  setPageBadge(pluginId: string, pageId: string, count: number | null): void;
  setPaletteOpen(open: boolean): void;
  togglePalette(): void;
  markRestartRequired(): void;
  browseDirectory(initialPath?: string): Promise<string | null>;
  resolveDirectoryPrompt(selectedPath: string | null): void;
}

export function pageBadgeKey(pluginId: string, pageId: string): string {
  return `${pluginId}:${pageId}`;
}

export const useShellStore = create<ShellState>((set, get) => ({
  colorScheme: initialColorScheme(),
  reducedMotion: initialReducedMotion(),
  developerMode: readStorage(STORAGE_KEYS.developerMode) === 'true',
  localePreference: initialLocalePref,
  locale: resolveEffectiveLocale(initialLocalePref),
  sidebarCollapsed: readStorage(STORAGE_KEYS.sidebarCollapsed) === 'true',
  mobileNavOpen: false,
  authToken: readStorage(STORAGE_KEYS.authToken),
  selectedSpace: readTabStorage(STORAGE_KEYS.selectedSpace),
  authNotice: null,
  sseStatus: 'disconnected',
  pageBadges: {},
  paletteOpen: false,
  restartRequired: false,
  directoryPrompt: null,

  setColorScheme: (colorScheme) => {
    writeStorage(STORAGE_KEYS.colorScheme, colorScheme);
    set({ colorScheme });
  },

  toggleColorScheme: () => {
    const next: ColorScheme = get().colorScheme === 'light' ? 'dark' : 'light';
    writeStorage(STORAGE_KEYS.colorScheme, next);
    set({ colorScheme: next });
  },

  setReducedMotion: (reducedMotion) => {
    writeStorage(STORAGE_KEYS.reducedMotion, String(reducedMotion));
    set({ reducedMotion });
  },

  setDeveloperMode: (developerMode) => {
    writeStorage(STORAGE_KEYS.developerMode, String(developerMode));
    set({ developerMode });
  },

  setLocalePreference: (localePreference) => {
    writeStorage(STORAGE_KEYS.localePreference, localePreference);
    set({
      localePreference,
      locale: resolveEffectiveLocale(localePreference),
    });
  },

  refreshSystemLocale: () => {
    if (get().localePreference !== 'system') {
      return;
    }
    const next = resolveSystemLocale();
    if (next !== get().locale) {
      set({ locale: next });
    }
  },

  toggleSidebar: () => {
    const next = !get().sidebarCollapsed;
    writeStorage(STORAGE_KEYS.sidebarCollapsed, String(next));
    set({ sidebarCollapsed: next });
  },

  setMobileNavOpen: (mobileNavOpen) => set({ mobileNavOpen }),

  setCredentials: (token, selectedSpace) => {
    writeStorage(STORAGE_KEYS.authToken, token);
    const trimmedSpace = selectedSpace?.trim() ? selectedSpace.trim() : null;
    writeTabStorage(STORAGE_KEYS.selectedSpace, trimmedSpace);
    set({
      authToken: token,
      selectedSpace: trimmedSpace,
      authNotice: null,
    });
  },

  setSelectedSpace: (space) => {
    const trimmed = space?.trim() ? space.trim() : null;
    writeTabStorage(STORAGE_KEYS.selectedSpace, trimmed);
    set({ selectedSpace: trimmed });
  },

  clearSession: (notice = null) => {
    writeStorage(STORAGE_KEYS.authToken, null);
    writeTabStorage(STORAGE_KEYS.selectedSpace, null);
    const pending = get().directoryPrompt;
    if (pending) {
      pending.resolve(null);
    }
    set({
      authToken: null,
      selectedSpace: null,
      authNotice: notice,
      sseStatus: 'disconnected',
      pageBadges: {},
      paletteOpen: false,
      directoryPrompt: null,
    });
  },

  setSseStatus: (sseStatus) => set({ sseStatus }),

  setPageBadge: (pluginId, pageId, count) => {
    const key = pageBadgeKey(pluginId, pageId);
    const normalized =
      typeof count === 'number' && Number.isFinite(count) && count > 0 ? count : null;
    set((state) => {
      if (state.pageBadges[key] === normalized) {
        return state;
      }
      return {
        pageBadges: {
          ...state.pageBadges,
          [key]: normalized,
        },
      };
    });
  },

  setPaletteOpen: (paletteOpen) => set({ paletteOpen }),

  togglePalette: () => set((state) => ({ paletteOpen: !state.paletteOpen })),

  markRestartRequired: () => set({ restartRequired: true }),

  browseDirectory: (initialPath) => {
    const existing = get().directoryPrompt;
    if (existing) {
      existing.resolve(null);
    }
    return new Promise<string | null>((resolve) => {
      set({
        directoryPrompt: {
          initialPath,
          resolve,
        },
      });
    });
  },

  resolveDirectoryPrompt: (selectedPath) => {
    const current = get().directoryPrompt;
    if (!current) {
      return;
    }
    set({ directoryPrompt: null });
    current.resolve(selectedPath);
  },
}));

export function notifyHost(notification: HostNotification): void {
  const message = notification.description
    ? `${notification.title}: ${notification.description}`
    : notification.title;
  const timeout = notification.tone === 'negative' ? 7000 : 4500;
  switch (notification.tone) {
    case 'positive':
      ToastQueue.positive(message, { timeout });
      break;
    case 'negative':
      ToastQueue.negative(message, { timeout });
      break;
    case 'notice':
      ToastQueue.neutral(message, { timeout });
      break;
    default:
      ToastQueue.info(message, { timeout });
      break;
  }
}
