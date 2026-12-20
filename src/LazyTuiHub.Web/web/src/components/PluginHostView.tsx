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
import { useHostI18n } from '../i18n';
import { sessionAllowsUri } from '../services/accessEval';
import { combineSignals, formatHostError, hostFetch, hostFetchJson } from '../services/apiClient';
import { initiateAuthorizationFlow, resolvePageTitle } from '../services/controlApi';
import { webEventStream } from '../services/eventStream';
import { hostMediaPlayer } from '../services/mediaPlayer';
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
  onOpenResource: (uri: string) => boolean;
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
    if (grant.canManage) {
      modes.push('manage');
    }
    return {
      resource: grant.uri,
      modes,
      denied: grant.denied,
    };
  });
  return {
    username: session.username,
    space: session.space,
    expiresAt: session.expireTime,
    grants,
  };
}

function resolvePluginApiUrl(pluginId: string, input: string): string {
  if (input.startsWith('/') || /^https?:\/\//i.test(input)) {
    return input;
  }
  const base = `${window.location.origin}/api/plugins/${encodeURIComponent(pluginId)}/`;
  const relative = input.startsWith('.') || input.startsWith('?') ? input : `./${input}`;
  const url = new URL(relative, base);
  return `${url.pathname}${url.search}`;
}

function ensurePluginStylesheet(pluginId: string, styleUri: string): Promise<void> {
  const selector = `link[data-plugin-style="${CSS.escape(pluginId)}"]`;
  const existing = document.head.querySelector<HTMLLinkElement>(selector);
  if (existing) {
    if (existing.getAttribute('href') === styleUri) {
      return Promise.resolve();
    }
    existing.setAttribute('href', styleUri);
  }

  return new Promise((resolve) => {
    const link = existing ?? document.createElement('link');
    link.rel = 'stylesheet';
    link.href = styleUri;
    link.dataset.pluginStyle = pluginId;

    let settled = false;
    let timerId: number | undefined;
    const finish = () => {
      if (settled) {
        return;
      }
      settled = true;
      if (timerId !== undefined) {
        window.clearTimeout(timerId);
        timerId = undefined;
      }
      resolve();
    };

    link.addEventListener('load', finish, { once: true });
    link.addEventListener('error', finish, { once: true });
    // Prevent slow stylesheet responses from blocking mount indefinitely.
    timerId = window.setTimeout(finish, 2500);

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
  onOpenResource,
}: PluginHostViewProps) {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const handleRef = useRef<PluginMountHandle | PluginCleanup | null>(null);
  const contextRef = useRef<PluginMountContext | null>(null);

  const { locale, t } = useHostI18n();
  const reducedMotion = useShellStore((state) => state.reducedMotion);
  const authToken = useShellStore((state) => state.authToken);
  const selectedSpace = useShellStore((state) => state.selectedSpace);

  const latestPropsRef = useRef({
    subPath,
    session,
    activePluginIds,
    accessEnabled,
    reducedMotion,
    onOpenResource,
  });

  const [mountState, setMountState] = useState<'loading' | 'ready' | 'error' | 'missing'>(
    'loading',
  );
  const [mountError, setMountError] = useState<
    { kind: 'missing-export'; entryUri: string } | { kind: 'error'; error: unknown } | null
  >(null);
  const [retryNonce, setRetryNonce] = useState(0);

  useEffect(() => {
    latestPropsRef.current = {
      subPath,
      session,
      activePluginIds,
      accessEnabled,
      reducedMotion,
      onOpenResource,
    };
    const handle = handleRef.current;
    const ctx = contextRef.current;
    if (handle && typeof handle === 'object' && typeof handle.update === 'function' && ctx) {
      try {
        handle.update(ctx);
      } catch {
        // Isolate plugin update exceptions.
      }
    }
  }, [subPath, session, activePluginIds, accessEnabled, reducedMotion, onOpenResource]);

  useEffect(() => {
    const container = containerRef.current;
    if (!container) {
      return;
    }

    if (!page.entryUri) {
      setMountState('missing');
      setMountError(null);
      return;
    }

    const controller = new AbortController();
    const signal = controller.signal;
    const mountKey = `${authToken ? 'auth' : 'local'}:${session.space || selectedSpace || 'default'}:${retryNonce}`;
    const mountId = `plugin:${page.pluginId}:${page.id}:${mountKey}:${++mountSequence}`;
    const storagePrefix = `lth:${clusterId}:${page.pluginId}:`;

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

    let cachedSessionSource: SessionSummary | null = null;
    let cachedSessionSummary: PluginSessionSummary | null = null;
    const getSessionSummary = (): PluginSessionSummary => {
      const current = latestPropsRef.current.session;
      if (current !== cachedSessionSource || !cachedSessionSummary) {
        cachedSessionSource = current;
        cachedSessionSummary = toPluginSessionSummary(current);
      }
      return cachedSessionSummary;
    };

    const pluginFetch = (input: string, init?: RequestInit): Promise<Response> =>
      hostFetch(resolvePluginApiUrl(page.pluginId, input), {
        ...init,
        signal: combineSignals(signal, init?.signal),
      });

    function pluginFetchJson<T>(input: string, init?: RequestInit): Promise<T> {
      return hostFetchJson<T>(resolvePluginApiUrl(page.pluginId, input), {
        ...init,
        signal: combineSignals(signal, init?.signal),
      });
    }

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

    const localeSubscribable: PluginMountContext['locale'] = {
      get(): string {
        return useShellStore.getState().locale;
      },
      subscribe(listener: () => void) {
        if (signal.aborted) {
          return () => {};
        }
        let previous = useShellStore.getState().locale;
        const unsubscribe = useShellStore.subscribe((state) => {
          if (state.locale !== previous) {
            previous = state.locale;
            if (!signal.aborted) {
              listener();
            }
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
      locale: localeSubscribable,
      get reducedMotion() {
        return latestPropsRef.current.reducedMotion;
      },
      get accessEnabled() {
        return latestPropsRef.current.accessEnabled;
      },
      get session() {
        return getSessionSummary();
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
      access: {
        allows: (uri, mode) => sessionAllowsUri(latestPropsRef.current.session, uri, mode),
        initiateAuthorization: (request) => {
          if (signal.aborted) {
            return Promise.reject(new DOMException('Aborted', 'AbortError'));
          }
          return initiateAuthorizationFlow(request);
        },
      },
      media: hostMediaPlayer.createPluginController(page.pluginId),
      notify: (notification) => {
        if (!signal.aborted) {
          notifyHost(notification);
        }
      },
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
      openResource: (uri: string) => {
        if (signal.aborted) {
          return false;
        }
        return latestPropsRef.current.onOpenResource(uri);
      },
    };

    contextRef.current = context;
    shortcutDispatcher.setActiveOwner(mountId);
    setMountState('loading');
    setMountError(null);

    let mountedHandle: PluginMountHandle | PluginCleanup | null = null;
    const entryUri = page.entryUri;
    const styleUri = page.styleUri;

    void (async () => {
      try {
        if (styleUri) {
          await ensurePluginStylesheet(page.pluginId, styleUri);
        }
        if (signal.aborted) {
          return;
        }

        const mod = (await import(/* @vite-ignore */ entryUri)) as Partial<PluginWebModule>;
        if (signal.aborted) {
          return;
        }
        if (typeof mod?.mount !== 'function') {
          setMountState('error');
          setMountError({ kind: 'missing-export', entryUri });
          return;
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
        setMountError({ kind: 'error', error });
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
    page.entryUri,
    page.styleUri,
    basePath,
    clusterId,
    authToken,
    selectedSpace,
    session.space,
    retryNonce,
  ]);

  const pageTitle = resolvePageTitle(page, locale);
  const resolvedErrorMessage =
    mountError?.kind === 'missing-export'
      ? t('pluginHost.missingMountExport', { entryUri: mountError.entryUri })
      : mountError?.kind === 'error'
        ? formatHostError(mountError.error, t, t('pluginHost.moduleLoadFallback'), locale)
        : t('pluginHost.loadFailedFallback');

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
          <ProgressCircle
            aria-label={t('pluginHost.loadingAria', { title: pageTitle })}
            isIndeterminate
          />
          <Text>{t('pluginHost.loadingText', { title: pageTitle })}</Text>
        </div>
      ) : null}

      {mountState === 'missing' ? (
        <div className={overlayCenter}>
          <div className={alertBox}>
            <InlineAlert variant="informative">
              <Heading>{t('pluginHost.notBundledHeading')}</Heading>
              <Content>
                {t('pluginHost.notBundledBody', { title: pageTitle, pluginId: page.pluginId })}
              </Content>
            </InlineAlert>
          </div>
        </div>
      ) : null}

      {mountState === 'error' ? (
        <div className={overlayCenter}>
          <div className={alertBox}>
            <InlineAlert variant="negative">
              <Heading>{t('pluginHost.loadFailedHeading', { title: pageTitle })}</Heading>
              <Content>{resolvedErrorMessage}</Content>
            </InlineAlert>
            <div>
              <Button variant="secondary" onPress={() => setRetryNonce((n) => n + 1)}>
                {t('common.retry')}
              </Button>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}
