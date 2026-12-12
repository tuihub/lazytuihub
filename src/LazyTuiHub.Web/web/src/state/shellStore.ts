import type { ColorScheme, HostNotification } from '@lazytuihub/plugin-contract';
import { ToastQueue } from '@react-spectrum/s2';
import { create } from 'zustand';

const STORAGE_KEYS = {
  colorScheme: 'lth:host:colorScheme',
  reducedMotion: 'lth:host:reducedMotion',
  sidebarCollapsed: 'lth:host:sidebarCollapsed',
  authToken: 'lth:host:authToken',
  selectedAccount: 'lth:host:selectedAccount',
} as const;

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

function initialColorScheme(): ColorScheme {
  const saved = readStorage(STORAGE_KEYS.colorScheme);
  if (saved === 'light' || saved === 'dark') {
    return saved;
  }
  if (
    typeof window !== 'undefined' &&
    window.matchMedia?.('(prefers-color-scheme: dark)').matches
  ) {
    return 'dark';
  }
  return 'light';
}

function initialReducedMotion(): boolean {
  const saved = readStorage(STORAGE_KEYS.reducedMotion);
  if (saved === 'true') {
    return true;
  }
  if (saved === 'false') {
    return false;
  }
  if (
    typeof window !== 'undefined' &&
    window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  ) {
    return true;
  }
  return false;
}

export type SseConnectionState = 'connecting' | 'connected' | 'disconnected';

export interface DirectoryPromptRequest {
  initialPath?: string;
  resolve: (selectedPath: string | null) => void;
}

export interface ShellState {
  colorScheme: ColorScheme;
  reducedMotion: boolean;
  sidebarCollapsed: boolean;
  mobileNavOpen: boolean;
  authToken: string | null;
  selectedAccount: string | null;
  authNotice: string | null;
  sseStatus: SseConnectionState;
  pageBadges: Record<string, number | null>;
  paletteOpen: boolean;
  restartRequired: boolean;
  directoryPrompt: DirectoryPromptRequest | null;

  setColorScheme(scheme: ColorScheme): void;
  toggleColorScheme(): void;
  setReducedMotion(enabled: boolean): void;
  setSidebarCollapsed(collapsed: boolean): void;
  toggleSidebar(): void;
  setMobileNavOpen(open: boolean): void;
  setCredentials(token: string, selectedAccount?: string | null): void;
  setSelectedAccount(account: string | null): void;
  clearSession(notice?: string | null): void;
  setSseStatus(status: SseConnectionState): void;
  setPageBadge(pluginId: string, pageId: string, count: number | null): void;
  clearPageBadges(): void;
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
  sidebarCollapsed: readStorage(STORAGE_KEYS.sidebarCollapsed) === 'true',
  mobileNavOpen: false,
  authToken: readStorage(STORAGE_KEYS.authToken),
  selectedAccount: readStorage(STORAGE_KEYS.selectedAccount),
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

  setSidebarCollapsed: (sidebarCollapsed) => {
    writeStorage(STORAGE_KEYS.sidebarCollapsed, String(sidebarCollapsed));
    set({ sidebarCollapsed });
  },

  toggleSidebar: () => {
    const next = !get().sidebarCollapsed;
    writeStorage(STORAGE_KEYS.sidebarCollapsed, String(next));
    set({ sidebarCollapsed: next });
  },

  setMobileNavOpen: (mobileNavOpen) => set({ mobileNavOpen }),

  setCredentials: (token, selectedAccount) => {
    writeStorage(STORAGE_KEYS.authToken, token);
    const trimmedAccount = selectedAccount?.trim() ? selectedAccount.trim() : null;
    writeStorage(STORAGE_KEYS.selectedAccount, trimmedAccount);
    set({
      authToken: token,
      selectedAccount: trimmedAccount,
      authNotice: null,
    });
  },

  setSelectedAccount: (account) => {
    const trimmed = account?.trim() ? account.trim() : null;
    writeStorage(STORAGE_KEYS.selectedAccount, trimmed);
    set({ selectedAccount: trimmed });
  },

  clearSession: (notice = null) => {
    writeStorage(STORAGE_KEYS.authToken, null);
    writeStorage(STORAGE_KEYS.selectedAccount, null);
    const pending = get().directoryPrompt;
    if (pending) {
      pending.resolve(null);
    }
    set({
      authToken: null,
      selectedAccount: null,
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

  clearPageBadges: () => set({ pageBadges: {} }),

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
