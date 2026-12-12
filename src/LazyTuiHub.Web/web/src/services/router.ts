import type { NavigateOptions } from '@lazytuihub/plugin-contract';
import { useSyncExternalStore } from 'react';

export interface RouterLocation {
  pathname: string;
  search: string;
}

export type AppRoute =
  | { kind: 'home' }
  | { kind: 'plugin'; pluginId: string; pageId: string; basePath: string; subPath: string }
  | { kind: 'nodes' }
  | { kind: 'workflows' }
  | { kind: 'operations' }
  | { kind: 'settings'; tab?: string };

class AppRouter {
  private current: RouterLocation;
  private readonly listeners = new Set<() => void>();

  constructor() {
    this.current = this.readLocation();
    if (typeof window !== 'undefined') {
      window.addEventListener('popstate', this.handlePopState);
    }
  }

  private readLocation(): RouterLocation {
    if (typeof window === 'undefined') {
      return { pathname: '/', search: '' };
    }
    return {
      pathname: window.location.pathname || '/',
      search: window.location.search || '',
    };
  }

  private readonly handlePopState = () => {
    this.sync();
  };

  private sync(): void {
    const next = this.readLocation();
    if (next.pathname === this.current.pathname && next.search === this.current.search) {
      return;
    }
    this.current = next;
    for (const listener of this.listeners) {
      listener();
    }
  }

  getLocation = (): RouterLocation => this.current;

  subscribe = (listener: () => void): (() => void) => {
    this.listeners.add(listener);
    return () => {
      this.listeners.delete(listener);
    };
  };

  navigate = (target: string, options?: NavigateOptions): void => {
    if (typeof window === 'undefined') {
      return;
    }
    const url = new URL(target, window.location.origin);
    const nextHref = `${url.pathname}${url.search}${url.hash}`;
    const currentHref = `${window.location.pathname}${window.location.search}${window.location.hash}`;
    if (nextHref === currentHref) {
      return;
    }
    if (options?.replace) {
      window.history.replaceState(null, '', nextHref);
    } else {
      window.history.pushState(null, '', nextHref);
    }
    this.sync();
  };
}

export const appRouter = new AppRouter();

export function useAppLocation(): RouterLocation {
  return useSyncExternalStore(appRouter.subscribe, appRouter.getLocation, appRouter.getLocation);
}

export function parseRoute(pathname: string): AppRoute {
  const normalized =
    pathname.endsWith('/') && pathname.length > 1 ? pathname.slice(0, -1) : pathname;
  if (normalized === '/' || normalized === '') {
    return { kind: 'home' };
  }
  if (normalized === '/nodes') {
    return { kind: 'nodes' };
  }
  if (normalized === '/workflows') {
    return { kind: 'workflows' };
  }
  if (normalized === '/operations') {
    return { kind: 'operations' };
  }
  if (normalized === '/settings') {
    return { kind: 'settings' };
  }
  if (normalized.startsWith('/settings/')) {
    const tab = decodeURIComponent(normalized.slice('/settings/'.length));
    return { kind: 'settings', tab };
  }
  if (normalized.startsWith('/p/')) {
    const remainder = normalized.slice(3);
    const parts = remainder.split('/');
    if (parts.length >= 2 && parts[0] && parts[1]) {
      const pluginId = decodeURIComponent(parts[0]);
      const pageId = decodeURIComponent(parts[1]);
      const basePath = `/p/${encodeURIComponent(pluginId)}/${encodeURIComponent(pageId)}`;
      const rest = parts.slice(2).join('/');
      const subPath = rest.length > 0 ? `/${rest}` : '';
      return { kind: 'plugin', pluginId, pageId, basePath, subPath };
    }
  }
  return { kind: 'home' };
}

export function pluginPageHref(pluginId: string, pageId: string): string {
  return `/p/${encodeURIComponent(pluginId)}/${encodeURIComponent(pageId)}`;
}

export function resolvePluginSubPath(basePath: string, subPath: string): string {
  const trimmed = subPath.trim();
  if (trimmed === '' || trimmed === '/') {
    return basePath;
  }
  if (trimmed.startsWith('?')) {
    return `${basePath}${trimmed}`;
  }
  const queryIndex = trimmed.indexOf('?');
  const pathPart = queryIndex >= 0 ? trimmed.slice(0, queryIndex) : trimmed;
  const queryPart = queryIndex >= 0 ? trimmed.slice(queryIndex) : '';
  const cleanPath = pathPart.replace(/^\/+/, '');
  if (cleanPath.length === 0) {
    return `${basePath}${queryPart}`;
  }
  return `${basePath}/${cleanPath}${queryPart}`;
}
