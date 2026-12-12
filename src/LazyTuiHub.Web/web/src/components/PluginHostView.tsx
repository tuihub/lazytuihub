import type {
  ColorScheme,
  NavigateOptions,
  PluginCleanup,
  PluginMountContext,
  PluginMountHandle,
  PluginSessionGrant,
  PluginSessionSummary,
  PluginWebModule,
  WebHostEvent,
} from '@lazytuihub/plugin-contract';
import { Button, Content, Heading, InlineAlert, ProgressCircle, Text } from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useEffect, useRef, useState } from 'react';
import { ApiError, combineSignals, extractErrorMessage, hostFetch } from '../services/apiClient';
import { webEventStream } from '../services/eventStream';
import { appRouter, parseRoute, resolvePluginSubPath } from '../services/router';
import { shortcutDispatcher } from '../services/shortcuts';
import { notifyHost, useShellStore } from '../state/shellStore';
import type { SessionSummary, WebPageSummary } from '../types/api';

interface PluginHostViewProps {
  page: WebPageSummary;
  basePath: string;
  subPath: string;
  clusterId: string;
  accessEnabled: boolean;
  session: SessionSummary;
  activePluginIds: readonly string[];
}

const hostWrapper = style({
  position: 'relative',
  flexGrow: 1,
  minHeight: 0,
  height: 'full',
  width: 'full',
  display: 'flex',
  flexDirection: 'column',
  overflow: 'hidden',
});

const mountRootStyle = style({
  flexGrow: 1,
  minHeight: 0,
  height: 'full',
  width: 'full',
  display: 'flex',
  flexDirection: 'column',
  overflow: 'hidden',
});

const overlayCenter = style({
  position: 'absolute',
  inset: 0,
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 24,
  backgroundColor: 'base',
  zIndex: 2,
});

const alertBox = style({
  maxWidth: '[520px]',
  width: 'full',
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

let mountSequence = 0;

function toPluginSessionSummary(session: SessionSummary): PluginSessionSummary {
  const grants: PluginSessionGrant[] = session.grants.map((grant) => {
    const modes: string[] = [];
    if (grant.canRead) {
      modes.push('read');
    }
    if (grant.canWrite) {
      modes.push('write');
    }
    return {
      resource: grant.uri,
      modes,
    };
  });
  return {
    username: session.username,
    account: session.account,
    expiresAt: session.expiresAt,
    grants,
  };
}

function ensurePluginStylesheet(pluginId: string, styleUrl: string): Promise<void> {
  const selector = `link[data-plugin-style="${CSS.escape(pluginId)}"]`;
  const existing = document.head.querySelector<HTMLLinkElement>(selector);
  if (existing) {
    if (existing.getAttribute('href') === styleUrl) {
      return Promise.resolve();
    }
    existing.setAttribute('href', styleUrl);
  }

  return new Promise((resolve) => {
    const link = existing ?? document.createElement('link');
    link.rel = 'stylesheet';
    link.href = styleUrl;
    link.dataset.pluginStyle = pluginId;

    let settled = false;
    const finish = () => {
      if (settled) {
        return;
      }
      settled = true;
      resolve();
    };

    link.addEventListener('load', finish, { once: true });
    link.addEventListener('error', finish, { once: true });
    // Prevent slow stylesheet responses from blocking mount indefinitely.
    window.setTimeout(finish, 2500);

    if (!existing) {
      document.head.appendChild(link);
    }
  });
}

function readCurrentPluginSubPath(basePath: string, fallback: string): string {
  const loc = appRouter.getLocation();
  const parsed = parseRoute(loc.pathname);
  if (parsed.kind === 'plugin' && parsed.basePath === basePath) {
    return parsed.subPath;
  }
  return fallback;
}

export function PluginHostView({
  page,
  basePath,
  subPath,
  clusterId,
  accessEnabled,
  session,
  activePluginIds,
}: PluginHostViewProps) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const handleRef = useRef<PluginMountHandle | PluginCleanup | null>(null);
  const contextRef = useRef<PluginMountContext | null>(null);

  const colorScheme = useShellStore((state) => state.colorScheme);
  const reducedMotion = useShellStore((state) => state.reducedMotion);
  const authToken = useShellStore((state) => state.authToken);
  const selectedAccount = useShellStore((state) => state.selectedAccount);

  const latestPropsRef = useRef({
    subPath,
    session,
    activePluginIds,
    accessEnabled,
  });
  latestPropsRef.current = {
    subPath,
    session,
    activePluginIds,
    accessEnabled,
  };

  const [mountState, setMountState] = useState<'loading' | 'ready' | 'error' | 'missing'>(
    'loading',
  );
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [retryNonce, setRetryNonce] = useState(0);

  useEffect(() => {
    const container = containerRef.current;
    if (!container) {
      return;
    }

    if (!page.entryUrl) {
      setMountState('missing');
      setErrorMessage(null);
      return;
    }

    const controller = new AbortController();
    const signal = controller.signal;
    const mountKey = `${authToken ? 'auth' : 'local'}:${selectedAccount ?? 'default'}:${retryNonce}`;
    const mountId = `plugin:${page.pluginId}:${page.id}:${mountKey}:${++mountSequence}`;
    const storagePrefix = `lth:${clusterId}:${page.pluginId}:`;
    const locale =
      typeof navigator !== 'undefined' && navigator.language ? navigator.language : 'en-US';

    const cleanups: (() => void)[] = [];
    const trackCleanup = (fn: () => void) => {
      let called = false;
      const dispose = () => {
        if (called) {
          return;
        }
        called = true;
        fn();
      };
      cleanups.push(dispose);
      return dispose;
    };

    const pluginFetch = (input: string, init?: RequestInit): Promise<Response> => {
      const mergedSignal = combineSignals(signal, init?.signal);
      return hostFetch(input, {
        ...init,
        signal: mergedSignal,
      });
    };

    const pluginFetchJson = async <T,>(input: string, init?: RequestInit): Promise<T> => {
      const headers = new Headers(init?.headers);
      if (
        init?.body !== undefined &&
        !headers.has('Content-Type') &&
        !(init.body instanceof FormData)
      ) {
        headers.set('Content-Type', 'application/json');
      }
      const response = await pluginFetch(input, { ...init, headers });
      if (!response.ok) {
        const { message, body } = await extractErrorMessage(response);
        throw new ApiError(response.status, message, body);
      }
      if (response.status === 204) {
        return undefined as T;
      }
      return (await response.json()) as T;
    };

    const scopedNavigation: PluginMountContext['navigation'] = {
      get path() {
        return readCurrentPluginSubPath(basePath, latestPropsRef.current.subPath);
      },
      get searchParams() {
        return new URLSearchParams(appRouter.getLocation().search);
      },
      navigate(nextSubPath: string, options?: NavigateOptions) {
        if (signal.aborted) {
          return;
        }
        appRouter.navigate(resolvePluginSubPath(basePath, nextSubPath), options);
      },
      subscribe(listener: () => void) {
        if (signal.aborted) {
          return () => {};
        }
        const unsubscribe = appRouter.subscribe(() => {
          if (signal.aborted) {
            return;
          }
          const parsed = parseRoute(appRouter.getLocation().pathname);
          if (parsed.kind === 'plugin' && parsed.basePath === basePath) {
            listener();
          }
        });
        return trackCleanup(unsubscribe);
      },
    };

    const themeSubscribable: PluginMountContext['theme'] = {
      get(): ColorScheme {
        return useShellStore.getState().colorScheme;
      },
      subscribe(listener: () => void) {
        if (signal.aborted) {
          return () => {};
        }
        let previous = useShellStore.getState().colorScheme;
        const unsubscribe = useShellStore.subscribe((state) => {
          if (state.colorScheme !== previous) {
            previous = state.colorScheme;
            if (!signal.aborted) {
              listener();
            }
          }
        });
        return trackCleanup(unsubscribe);
      },
    };

    const scopedStorage: PluginMountContext['storage'] = {
      get<T = unknown>(key: string): T | null {
        try {
          const raw = window.localStorage.getItem(`${storagePrefix}${key}`);
          if (raw === null) {
            return null;
          }
          return JSON.parse(raw) as T;
        } catch {
          return null;
        }
      },
      set<T = unknown>(key: string, value: T): void {
        try {
          window.localStorage.setItem(`${storagePrefix}${key}`, JSON.stringify(value));
        } catch {
          // Ignore storage quota errors.
        }
      },
      remove(key: string): void {
        try {
          window.localStorage.removeItem(`${storagePrefix}${key}`);
        } catch {
          // Ignore storage restrictions.
        }
      },
    };

    const scopedShortcuts: PluginMountContext['shortcuts'] = {
      register(combo: string, handler: (event: KeyboardEvent) => void) {
        if (signal.aborted) {
          return () => {};
        }
        const unregister = shortcutDispatcher.register(mountId, combo, handler);
        return trackCleanup(unregister);
      },
    };

    const scopedEvents: PluginMountContext['events'] = {
      subscribe<TPayload = unknown>(
        type: string,
        listener: (event: WebHostEvent<TPayload>) => void,
      ) {
        if (signal.aborted) {
          return () => {};
        }
        const unsubscribe = webEventStream.subscribePlugin(page.pluginId, (event) => {
          if (!signal.aborted && event.type === type) {
            listener(event as WebHostEvent<TPayload>);
          }
        });
        return trackCleanup(unsubscribe);
      },
      subscribeAll(listener: (event: WebHostEvent) => void) {
        if (signal.aborted) {
          return () => {};
        }
        const unsubscribe = webEventStream.subscribePlugin(page.pluginId, (event) => {
          if (!signal.aborted) {
            listener(event);
          }
        });
        return trackCleanup(unsubscribe);
      },
    };

    const context: PluginMountContext = {
      pluginId: page.pluginId,
      pageId: page.id,
      basePath,
      get subPath() {
        return readCurrentPluginSubPath(basePath, latestPropsRef.current.subPath);
      },
      apiBaseUrl: '',
      get colorScheme() {
        return useShellStore.getState().colorScheme;
      },
      locale,
      get reducedMotion() {
        return useShellStore.getState().reducedMotion;
      },
      get accessEnabled() {
        return latestPropsRef.current.accessEnabled;
      },
      get session() {
        return toPluginSessionSummary(latestPropsRef.current.session);
      },
      get activePluginIds() {
        return latestPropsRef.current.activePluginIds;
      },
      signal,
      theme: themeSubscribable,
      storage: scopedStorage,
      navigation: scopedNavigation,
      shortcuts: scopedShortcuts,
      events: scopedEvents,
      api: {
        fetch: pluginFetch,
        fetchJson: pluginFetchJson,
      },
      getAccessToken: () => useShellStore.getState().authToken,
      apiFetch: pluginFetch,
      navigate: (path: string, options?: NavigateOptions) => {
        if (signal.aborted) {
          return;
        }
        if (path.startsWith('/')) {
          appRouter.navigate(path, options);
        } else {
          appRouter.navigate(resolvePluginSubPath(basePath, path), options);
        }
      },
      notify: (notification) => {
        if (!signal.aborted) {
          notifyHost(notification);
        }
      },
      subscribeEvents: (listener) => scopedEvents.subscribeAll(listener),
      browseDirectory: (initialPath?: string) => {
        if (signal.aborted) {
          return Promise.resolve(null);
        }
        return useShellStore.getState().browseDirectory(initialPath);
      },
      setPageBadge: (count: number | null) => {
        if (!signal.aborted) {
          useShellStore.getState().setPageBadge(page.pluginId, page.id, count);
        }
      },
    };

    contextRef.current = context;
    shortcutDispatcher.setActiveOwner(mountId);
    setMountState('loading');
    setErrorMessage(null);

    let mountedHandle: PluginMountHandle | PluginCleanup | null = null;
    const entryUrl = page.entryUrl;
    const styleUrl = page.styleUrl;

    void (async () => {
      try {
        if (styleUrl) {
          await ensurePluginStylesheet(page.pluginId, styleUrl);
        }
        if (signal.aborted) {
          return;
        }

        const mod = (await import(/* @vite-ignore */ entryUrl)) as Partial<PluginWebModule>;
        if (signal.aborted) {
          return;
        }
        if (typeof mod?.mount !== 'function') {
          throw new Error(`Plugin bundle '${entryUrl}' does not export mount(container, context).`);
        }

        container.replaceChildren();
        mountedHandle = mod.mount(container, context);
        handleRef.current = mountedHandle;
        setMountState('ready');
      } catch (error) {
        if (signal.aborted) {
          return;
        }
        setMountState('error');
        setErrorMessage(
          error instanceof Error ? error.message : 'Failed to load plugin web module.',
        );
      }
    })();

    return () => {
      controller.abort();
      shortcutDispatcher.clearOwner(mountId);
      for (const dispose of cleanups) {
        try {
          dispose();
        } catch {
          // Ignore individual listener cleanup errors.
        }
      }
      cleanups.length = 0;

      const handleToDispose = mountedHandle ?? handleRef.current;
      handleRef.current = null;
      contextRef.current = null;
      if (handleToDispose) {
        try {
          if (typeof handleToDispose === 'function') {
            handleToDispose();
          } else if (typeof handleToDispose.unmount === 'function') {
            handleToDispose.unmount();
          }
        } catch {
          // Isolate plugin unmount exceptions from Host shell stability.
        }
      }
      container.replaceChildren();
    };
  }, [
    page.pluginId,
    page.id,
    page.entryUrl,
    page.styleUrl,
    basePath,
    clusterId,
    authToken,
    selectedAccount,
    retryNonce,
  ]);

  useEffect(() => {
    const handle = handleRef.current;
    const ctx = contextRef.current;
    if (handle && typeof handle === 'object' && typeof handle.update === 'function' && ctx) {
      const updatedContext: PluginMountContext = {
        ...ctx,
        colorScheme,
        reducedMotion,
        subPath,
        session: toPluginSessionSummary(session),
        activePluginIds,
      };
      try {
        handle.update(updatedContext);
      } catch {
        // Isolate plugin update exceptions.
      }
    }
  }, [colorScheme, reducedMotion, subPath, session, activePluginIds]);

  return (
    <div className={hostWrapper}>
      <div
        ref={containerRef}
        data-plugin={page.pluginId}
        data-plugin-page={page.id}
        className={mountRootStyle}
      />

      {mountState === 'loading' ? (
        <div className={overlayCenter}>
          <ProgressCircle aria-label={`Loading ${page.title}`} isIndeterminate />
          <Text>Loading {page.title}...</Text>
        </div>
      ) : null}

      {mountState === 'missing' ? (
        <div className={overlayCenter}>
          <div className={alertBox}>
            <InlineAlert variant="informative">
              <Heading>Web UI not bundled</Heading>
              <Content>
                {page.title} ({page.pluginId}) is active on the server, but does not ship a web
                entry bundle.
              </Content>
            </InlineAlert>
          </div>
        </div>
      ) : null}

      {mountState === 'error' ? (
        <div className={overlayCenter}>
          <div className={alertBox}>
            <InlineAlert variant="negative">
              <Heading>Failed to load {page.title}</Heading>
              <Content>
                {errorMessage ?? 'An unexpected error occurred while mounting this plugin.'}
              </Content>
            </InlineAlert>
            <div>
              <Button variant="secondary" onPress={() => setRetryNonce((n) => n + 1)}>
                Retry
              </Button>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}
