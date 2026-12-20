import {
  ActionButton,
  Badge,
  Button,
  Content,
  Divider,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  ProgressCircle,
  StatusLight,
  Text,
} from '@react-spectrum/s2';
import Apps from '@react-spectrum/s2/icons/Apps';
import AudioWave from '@react-spectrum/s2/icons/AudioWave';
import Bookmark from '@react-spectrum/s2/icons/Bookmark';
import BrightnessContrast from '@react-spectrum/s2/icons/BrightnessContrast';
import Calendar from '@react-spectrum/s2/icons/Calendar';
import ChevronDoubleLeft from '@react-spectrum/s2/icons/ChevronDoubleLeft';
import ChevronDoubleRight from '@react-spectrum/s2/icons/ChevronDoubleRight';
import Close from '@react-spectrum/s2/icons/Close';
import GlobeGrid from '@react-spectrum/s2/icons/GlobeGrid';
import Images from '@react-spectrum/s2/icons/Images';
import Layers from '@react-spectrum/s2/icons/Layers';
import MenuHamburger from '@react-spectrum/s2/icons/MenuHamburger';
import Plugin from '@react-spectrum/s2/icons/Plugin';
import Search from '@react-spectrum/s2/icons/Search';
import Settings from '@react-spectrum/s2/icons/Settings';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { lazy, Suspense, useEffect, useMemo, useRef } from 'react';
import { HostMessage, useHostI18n } from '../i18n';
import {
  notifyAuthorizationFlowError,
  notifyAuthorizationFlowOutcome,
} from '../services/accessEval';
import { ApiError, formatHostError } from '../services/apiClient';
import {
  bootstrapWorkspace,
  initiateAuthorizationFlow,
  inspectWorkspaceStatus,
  resolvePageTitle,
} from '../services/controlApi';
import { buildSpacePageUri, openResourceUri } from '../services/deepLinks';
import { webEventStream } from '../services/eventStream';
import { hostMediaPlayer } from '../services/mediaPlayer';
import { appRouter, parseRoute, pluginPageHref, useAppLocation } from '../services/router';
import { formatShortcutLabel, shortcutDispatcher } from '../services/shortcuts';
import { pageBadgeKey, useShellStore } from '../state/shellStore';
import type { BootstrapResponse, WebPageSummary } from '../types/api';
import { DirectoryBrowserDialog } from './DirectoryBrowserDialog';
import { GlobalMediaBar } from './GlobalMediaBar';
import { GlobalSearchDialog } from './GlobalSearchDialog';
import { PluginHostView } from './PluginHostView';
import { SignInView } from './SignInView';

const LazyNodesView = lazy(() =>
  import('../views/NodesView').then((mod) => ({ default: mod.NodesView })),
);
const LazyDeveloperInspectorView = lazy(() =>
  import('../views/DeveloperInspectorView').then((mod) => ({
    default: mod.DeveloperInspectorView,
  })),
);
const LazySettingsView = lazy(() =>
  import('../views/SettingsView').then((mod) => ({ default: mod.SettingsView })),
);

const fullCenter = style({
  minHeight: 'screen',
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 24,
  boxSizing: 'border-box',
  backgroundColor: 'layer-1',
});

const recoveryBox = style({
  maxWidth: '[520px]',
  width: 'full',
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const recoveryActions = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

function renderModuleIcon(icon: string | null) {
  switch (icon?.toLowerCase()) {
    case 'book':
    case 'reader':
    case 'article':
    case 'articles':
      return <Bookmark />;
    case 'gamepad':
    case 'game':
    case 'games':
      return <Apps />;
    case 'calendar':
      return <Calendar />;
    case 'gallery':
    case 'image':
    case 'images':
      return <Images />;
    case 'audio':
    case 'music':
      return <AudioWave />;
    default:
      return <Plugin />;
  }
}

function sortedPages(pages: readonly WebPageSummary[], locale: string): WebPageSummary[] {
  const collator = new Intl.Collator(locale);
  return [...pages].sort((a, b) => {
    if (a.order !== b.order) {
      return a.order - b.order;
    }
    return collator.compare(resolvePageTitle(a, locale), resolvePageTitle(b, locale));
  });
}

function defaultRouteFor(bootstrap: BootstrapResponse, locale: string): string {
  const ordered = sortedPages(bootstrap.pages, locale);
  if (ordered.length > 0) {
    return pluginPageHref(ordered[0].pluginId, ordered[0].id);
  }
  if (bootstrap.session.canManageOperations) {
    return '/nodes';
  }
  return '/settings';
}

export function AppShell() {
  const { locale, t } = useHostI18n();
  const queryClient = useQueryClient();
  const location = useAppLocation();
  const route = useMemo(() => parseRoute(location.pathname), [location.pathname]);
  const lastHrefBySectionRef = useRef<Record<string, string>>({});

  useEffect(() => {
    const fullHref = `${location.pathname}${location.search}`;
    if (route.kind === 'plugin') {
      lastHrefBySectionRef.current[`plugin:${route.pluginId}:${route.pageId}`] = fullHref;
    } else if (route.kind === 'nodes') {
      lastHrefBySectionRef.current.nodes = fullHref;
    } else if (route.kind === 'workflows' || route.kind === 'operations') {
      lastHrefBySectionRef.current.developer = fullHref;
    } else if (route.kind === 'settings') {
      lastHrefBySectionRef.current.settings = fullHref;
    }
  }, [location.pathname, location.search, route]);

  const colorScheme = useShellStore((state) => state.colorScheme);
  const toggleColorScheme = useShellStore((state) => state.toggleColorScheme);
  const developerMode = useShellStore((state) => state.developerMode);
  const setDeveloperMode = useShellStore((state) => state.setDeveloperMode);
  const sidebarCollapsed = useShellStore((state) => state.sidebarCollapsed);
  const toggleSidebar = useShellStore((state) => state.toggleSidebar);
  const mobileNavOpen = useShellStore((state) => state.mobileNavOpen);
  const setMobileNavOpen = useShellStore((state) => state.setMobileNavOpen);
  const authToken = useShellStore((state) => state.authToken);
  const selectedSpace = useShellStore((state) => state.selectedSpace);
  const setSelectedSpace = useShellStore((state) => state.setSelectedSpace);
  const clearSession = useShellStore((state) => state.clearSession);
  const sseStatus = useShellStore((state) => state.sseStatus);
  const pageBadges = useShellStore((state) => state.pageBadges);
  const setPaletteOpen = useShellStore((state) => state.setPaletteOpen);
  const restartRequired = useShellStore((state) => state.restartRequired);

  useEffect(() => {
    shortcutDispatcher.attach();
  }, []);

  const statusQuery = useQuery({
    queryKey: ['host-status'],
    queryFn: inspectWorkspaceStatus,
    retry: 1,
    staleTime: 60_000,
  });

  const accessEnabled = statusQuery.data?.accessEnabled ?? false;
  const clusterId = statusQuery.data?.clusterId || 'local';
  const authDescriptor = statusQuery.data?.authDescriptor ?? {
    mode: accessEnabled ? 'form' : 'none',
    providerId: accessEnabled ? 'session' : 'local',
    displayName: '',
    loginUri: '',
  };
  const requiresSignIn =
    statusQuery.isSuccess && accessEnabled && authDescriptor.mode !== 'none' && !authToken;

  const bootstrapQuery = useQuery({
    queryKey: ['host-bootstrap', authToken ?? 'local', selectedSpace ?? 'default'],
    queryFn: bootstrapWorkspace,
    enabled: statusQuery.isSuccess && !requiresSignIn,
    retry: false,
  });

  const bootstrap = bootstrapQuery.data ?? null;

  // Manage live authenticated SSE connection and host-level query invalidation.
  useEffect(() => {
    if (!bootstrap || requiresSignIn) {
      webEventStream.stop();
      return;
    }

    const key = `${bootstrap.cluster.id}:${authToken ?? 'local'}:${selectedSpace ?? ''}`;
    webEventStream.start(key);

    const unsubscribe = webEventStream.subscribe((event) => {
      if (event.pluginId !== 'host') {
        return;
      }
      if (event.type === 'workflows.changed' || event.type === 'workflows.executed') {
        void queryClient.invalidateQueries({ queryKey: ['host-workflows'] });
      } else if (event.type === 'plugins.changed') {
        void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
        void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
      } else if (event.type === 'dao.changed') {
        void queryClient.invalidateQueries({ queryKey: ['host-dao'] });
      } else if (event.type === 'access.changed') {
        void queryClient.invalidateQueries({ queryKey: ['host-access'] });
        void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
      } else if (event.type === 'capabilities.executed') {
        void queryClient.invalidateQueries({ queryKey: ['host-capabilities'] });
      }
    });

    return () => {
      unsubscribe();
      webEventStream.stop();
    };
  }, [bootstrap, requiresSignIn, authToken, selectedSpace, queryClient]);

  // Clear active media when signed out, space changes, or owning plugin becomes inactive.
  useEffect(() => {
    const owner = hostMediaPlayer.getSnapshot().ownerPluginId;
    if (!owner) {
      return;
    }
    if (requiresSignIn || (bootstrap && !bootstrap.activePluginIds.includes(owner))) {
      hostMediaPlayer.clear();
    }
  }, [bootstrap, requiresSignIn]);

  useEffect(() => {
    void authToken;
    void selectedSpace;
    lastHrefBySectionRef.current = {};
    hostMediaPlayer.clear();
  }, [authToken, selectedSpace]);

  const requestPageAccess = useMutation({
    mutationFn: (resourceUri: string) =>
      initiateAuthorizationFlow({
        resourceUri,
        mode: 'read',
        reason: t('shell.requestPageAccessReason'),
      }),
    onSuccess: (flow) =>
      notifyAuthorizationFlowOutcome(flow, t, () => {
        void queryClient.invalidateQueries({ queryKey: ['bootstrap'] });
      }),
    onError: (error) => notifyAuthorizationFlowError(error, t, locale),
  });

  // Redirect home route to first available plugin page or system view, and handle /open?uri=... deep-links.
  useEffect(() => {
    if (!bootstrap) {
      return;
    }
    if (route.kind === 'home') {
      appRouter.navigate(defaultRouteFor(bootstrap, locale), { replace: true });
      return;
    }
    if (route.kind === 'open') {
      const uri = new URLSearchParams(location.search).get('uri')?.trim() ?? '';
      const opened = uri
        ? openResourceUri(uri, bootstrap, { t, queryClient, replace: true })
        : false;
      if (!opened) {
        appRouter.navigate(defaultRouteFor(bootstrap, locale), { replace: true });
      }
    }
  }, [bootstrap, route.kind, location.search, locale, t, queryClient]);

  // Close mobile drawer when route changes.
  useEffect(() => {
    return appRouter.subscribe(() => {
      setMobileNavOpen(false);
    });
  }, [setMobileNavOpen]);

  if (statusQuery.isLoading) {
    return (
      <div className={fullCenter}>
        <ProgressCircle aria-label={t('shell.connectingAria')} isIndeterminate />
        <Text>{t('shell.connectingText')}</Text>
      </div>
    );
  }

  if (statusQuery.isError) {
    return (
      <div className={fullCenter}>
        <div className={recoveryBox}>
          <InlineAlert variant="negative">
            <Heading>{t('shell.unreachableHeading')}</Heading>
            <Content>
              {formatHostError(statusQuery.error, t, t('shell.unreachableFallback'), locale)}
            </Content>
          </InlineAlert>
          <div className={recoveryActions}>
            <Button variant="accent" onPress={() => void statusQuery.refetch()}>
              {t('common.retry')}
            </Button>
          </div>
        </div>
      </div>
    );
  }

  if (
    requiresSignIn ||
    (bootstrapQuery.isError &&
      bootstrapQuery.error instanceof ApiError &&
      bootstrapQuery.error.status === 401)
  ) {
    return (
      <SignInView
        clusterId={clusterId}
        authDescriptor={authDescriptor}
        onAuthenticated={() => {
          void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
        }}
      />
    );
  }

  if (bootstrapQuery.isLoading) {
    return (
      <div className={fullCenter}>
        <ProgressCircle aria-label={t('shell.loadingWorkspaceAria')} isIndeterminate />
        <Text>{t('shell.loadingWorkspaceText')}</Text>
      </div>
    );
  }

  if (bootstrapQuery.isError || !bootstrap) {
    const errorMessage = formatHostError(
      bootstrapQuery.error,
      t,
      t('shell.openFailedFallback'),
      locale,
    );
    return (
      <div className={fullCenter}>
        <div className={recoveryBox}>
          <InlineAlert variant="negative">
            <Heading>{t('shell.openFailedHeading')}</Heading>
            <Content>{errorMessage}</Content>
          </InlineAlert>
          <div className={recoveryActions}>
            <Button variant="accent" onPress={() => void bootstrapQuery.refetch()}>
              {t('common.retry')}
            </Button>
            {selectedSpace ? (
              <Button
                variant="secondary"
                onPress={() => {
                  setSelectedSpace(null);
                  void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
                }}
              >
                {t('shell.usePersonalAccount')}
              </Button>
            ) : null}
            {accessEnabled ? (
              <Button variant="negative" onPress={() => clearSession(null)}>
                {t('auth.signOutButton')}
              </Button>
            ) : null}
          </div>
        </div>
      </div>
    );
  }

  const orderedModules = sortedPages(bootstrap.pages, locale);
  const navigateTo = (href: string) => {
    appRouter.navigate(href);
    setMobileNavOpen(false);
  };
  const navigateSidebarSection = (sectionKey: string, rootHref: string, isActive: boolean) => {
    if (isActive) {
      delete lastHrefBySectionRef.current[sectionKey];
      navigateTo(rootHref);
      return;
    }
    navigateTo(lastHrefBySectionRef.current[sectionKey] ?? rootHref);
  };

  const activePluginPage =
    route.kind === 'plugin'
      ? (orderedModules.find(
          (page) => page.pluginId === route.pluginId && page.id === route.pageId,
        ) ?? null)
      : null;

  const currentTitle =
    route.kind === 'plugin'
      ? activePluginPage
        ? resolvePageTitle(activePluginPage, locale)
        : route.pageId
      : route.kind === 'nodes'
        ? t('shell.nav.nodes')
        : route.kind === 'workflows' || route.kind === 'operations'
          ? t('shell.nav.developer')
          : route.kind === 'settings'
            ? t('shell.nav.settings')
            : t('common.appName');

  const sseLabel =
    sseStatus === 'connected'
      ? t('shell.sse.live')
      : sseStatus === 'connecting'
        ? t('shell.sse.connecting')
        : t('shell.sse.reconnecting');
  const sseVariant =
    sseStatus === 'connected' ? 'positive' : sseStatus === 'connecting' ? 'informative' : 'notice';

  const shortcutHint = formatShortcutLabel('Mod+K');
  const themeToggleLabel =
    colorScheme === 'light' ? t('theme.switchToDark') : t('theme.switchToLight');

  return (
    <div className={`lth-app-shell${sidebarCollapsed ? ' is-sidebar-collapsed' : ''}`}>
      {mobileNavOpen ? (
        <button
          type="button"
          className="lth-mobile-backdrop"
          aria-label={t('shell.nav.closeMenuAria')}
          onClick={() => setMobileNavOpen(false)}
        />
      ) : null}

      <aside
        className={`lth-sidebar${mobileNavOpen ? ' is-mobile-open' : ''}`}
        aria-label={t('shell.nav.workspaceAria')}
      >
        <div className="lth-sidebar-header">
          <button
            type="button"
            className="lth-brand-button"
            title={sidebarCollapsed ? t('common.appName') : undefined}
            aria-label={sidebarCollapsed ? t('common.appName') : undefined}
            onClick={() => navigateTo(defaultRouteFor(bootstrap, locale))}
          >
            <span className="lth-brand-mark" aria-hidden="true">
              LT
            </span>
            {!sidebarCollapsed ? (
              <span className="lth-brand-title">{t('common.appName')}</span>
            ) : null}
          </button>

          <div className="lth-sidebar-collapse-desktop">
            <ActionButton
              isQuiet
              size="S"
              aria-label={
                sidebarCollapsed ? t('shell.nav.expandSidebar') : t('shell.nav.collapseSidebar')
              }
              onPress={toggleSidebar}
            >
              {sidebarCollapsed ? <ChevronDoubleRight /> : <ChevronDoubleLeft />}
            </ActionButton>
          </div>
          <div className="lth-sidebar-close-mobile">
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('shell.nav.closeSidebar')}
              onPress={() => setMobileNavOpen(false)}
            >
              <Close />
            </ActionButton>
          </div>
        </div>

        <div className="lth-sidebar-search-wrap">
          <button
            type="button"
            className="lth-palette-trigger"
            title={t('shell.nav.paletteTitle', { shortcut: shortcutHint })}
            onClick={() => setPaletteOpen(true)}
          >
            <Search />
            {!sidebarCollapsed ? (
              <>
                <span className="lth-palette-trigger-label">{t('shell.nav.paletteTrigger')}</span>
                <kbd className="lth-kbd">{shortcutHint}</kbd>
              </>
            ) : null}
          </button>
          {!sidebarCollapsed && bootstrap.accessibleSpaces.length > 1 ? (
            <div style={{ marginTop: 8 }}>
              <Picker
                aria-label={t('shell.spaceSwitcherAria')}
                size="S"
                selectedKey={bootstrap.session.space}
                onSelectionChange={(key) => {
                  if (typeof key !== 'string' || key === bootstrap.session.space) {
                    return;
                  }
                  const chosen = bootstrap.accessibleSpaces.find((item) => item.spaceId === key);
                  lastHrefBySectionRef.current = {};
                  if (route.kind === 'plugin') {
                    appRouter.navigate(route.basePath, { replace: true });
                  }
                  setSelectedSpace(chosen?.defaultSpace ? null : key);
                  hostMediaPlayer.clear();
                  void queryClient.invalidateQueries();
                }}
                styles={style({ width: 'full' })}
              >
                {bootstrap.accessibleSpaces.map((space) => (
                  <PickerItem key={space.spaceId} id={space.spaceId} textValue={space.displayName}>
                    {space.displayName}
                  </PickerItem>
                ))}
              </Picker>
            </div>
          ) : null}
        </div>

        <nav className="lth-sidebar-nav" aria-label={t('shell.nav.primarySectionsAria')}>
          {orderedModules.length > 0 ? (
            <div className="lth-nav-section">
              {!sidebarCollapsed ? (
                <div className="lth-nav-section-label">{t('shell.nav.modules')}</div>
              ) : null}
              {orderedModules.map((page) => {
                const href = pluginPageHref(page.pluginId, page.id);
                const pageTitle = resolvePageTitle(page, locale);
                const isActive =
                  route.kind === 'plugin' &&
                  route.pluginId === page.pluginId &&
                  route.pageId === page.id;
                const badgeCount = pageBadges[pageBadgeKey(page.pluginId, page.id)] ?? null;
                return (
                  <button
                    key={`${page.pluginId}:${page.id}`}
                    type="button"
                    className={`lth-nav-item${isActive ? ' is-active' : ''}`}
                    aria-current={isActive ? 'page' : undefined}
                    title={sidebarCollapsed ? pageTitle : undefined}
                    onClick={() =>
                      navigateSidebarSection(`plugin:${page.pluginId}:${page.id}`, href, isActive)
                    }
                  >
                    <span className="lth-nav-icon">{renderModuleIcon(page.icon)}</span>
                    {!sidebarCollapsed ? <span className="lth-nav-label">{pageTitle}</span> : null}
                    {badgeCount !== null ? (
                      <span
                        className={`lth-nav-badge${sidebarCollapsed ? ' is-compact' : ''}`}
                        title={t('shell.nav.badgeTitle', { count: badgeCount })}
                      >
                        {badgeCount > 99 ? '99+' : badgeCount}
                      </span>
                    ) : null}
                  </button>
                );
              })}
            </div>
          ) : null}

          <div className="lth-nav-section">
            {!sidebarCollapsed ? (
              <div className="lth-nav-section-label">{t('shell.nav.system')}</div>
            ) : null}

            {bootstrap.session.canManageOperations ? (
              <button
                type="button"
                className={`lth-nav-item${route.kind === 'nodes' ? ' is-active' : ''}`}
                aria-current={route.kind === 'nodes' ? 'page' : undefined}
                title={sidebarCollapsed ? t('shell.nav.nodes') : undefined}
                onClick={() => navigateSidebarSection('nodes', '/nodes', route.kind === 'nodes')}
              >
                <span className="lth-nav-icon">
                  <GlobeGrid />
                </span>
                {!sidebarCollapsed ? (
                  <span className="lth-nav-label">{t('shell.nav.nodes')}</span>
                ) : null}
                {!sidebarCollapsed && bootstrap.cluster.peerCount > 0 ? (
                  <Badge size="S" variant="neutral" fillStyle="subtle">
                    {bootstrap.cluster.peerCount + 1}
                  </Badge>
                ) : null}
              </button>
            ) : null}

            {developerMode ? (
              <button
                type="button"
                className={`lth-nav-item${route.kind === 'workflows' || route.kind === 'operations' ? ' is-active' : ''}`}
                aria-current={
                  route.kind === 'workflows' || route.kind === 'operations' ? 'page' : undefined
                }
                title={sidebarCollapsed ? t('shell.nav.developer') : undefined}
                onClick={() =>
                  navigateSidebarSection(
                    'developer',
                    bootstrap.session.canManageOperations ? '/workflows' : '/operations',
                    route.kind === 'workflows' || route.kind === 'operations',
                  )
                }
              >
                <span className="lth-nav-icon">
                  <Layers />
                </span>
                {!sidebarCollapsed ? (
                  <span className="lth-nav-label">{t('shell.nav.developer')}</span>
                ) : null}
              </button>
            ) : null}

            <button
              type="button"
              className={`lth-nav-item${route.kind === 'settings' ? ' is-active' : ''}`}
              aria-current={route.kind === 'settings' ? 'page' : undefined}
              title={sidebarCollapsed ? t('shell.nav.settings') : undefined}
              onClick={() =>
                navigateSidebarSection('settings', '/settings', route.kind === 'settings')
              }
            >
              <span className="lth-nav-icon">
                <Settings />
              </span>
              {!sidebarCollapsed ? (
                <span className="lth-nav-label">{t('shell.nav.settings')}</span>
              ) : null}
              {restartRequired ? (
                <span className="lth-restart-dot" title={t('shell.nav.restartRequiredTitle')} />
              ) : null}
            </button>
          </div>
        </nav>

        <div className="lth-sidebar-footer">
          <Divider />
          {!sidebarCollapsed ? (
            <div className="lth-footer-meta">
              <div
                className="lth-footer-cluster"
                title={t('shell.footer.clusterTitle', { id: bootstrap.cluster.id })}
              >
                <span className="lth-footer-label">{t('shell.footer.workspace')}</span>
                <code className="lth-footer-id">{bootstrap.cluster.id}</code>
              </div>
              {bootstrap.accessEnabled ? (
                <div
                  className="lth-footer-account"
                  title={t('shell.footer.accountTitle', { account: bootstrap.session.space })}
                >
                  {bootstrap.session.username} · {bootstrap.session.space}
                </div>
              ) : null}
            </div>
          ) : null}

          <div className="lth-footer-controls">
            <div title={t('shell.sse.title', { status: sseLabel })}>
              <StatusLight size="S" variant={sseVariant}>
                {!sidebarCollapsed ? sseLabel : undefined}
              </StatusLight>
            </div>
            <ActionButton
              isQuiet
              size="S"
              aria-label={themeToggleLabel}
              onPress={toggleColorScheme}
            >
              <BrightnessContrast />
            </ActionButton>
          </div>
        </div>
      </aside>

      <div className="lth-main-column">
        <header className="lth-mobile-topbar">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('shell.nav.openMenuAria')}
            onPress={() => setMobileNavOpen(true)}
          >
            <MenuHamburger />
          </ActionButton>
          <span className="lth-mobile-title">{currentTitle}</span>
          <div className="lth-mobile-actions">
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('shell.nav.openPaletteAria')}
              onPress={() => setPaletteOpen(true)}
            >
              <Search />
            </ActionButton>
            <ActionButton
              isQuiet
              size="S"
              aria-label={themeToggleLabel}
              onPress={toggleColorScheme}
            >
              <BrightnessContrast />
            </ActionButton>
          </div>
        </header>

        <main className="lth-main-viewport">
          {route.kind === 'plugin' ? (
            activePluginPage ? (
              <PluginHostView
                page={activePluginPage}
                basePath={route.basePath}
                subPath={route.subPath}
                clusterId={bootstrap.cluster.id}
                accessEnabled={bootstrap.accessEnabled}
                session={bootstrap.session}
                activePluginIds={bootstrap.activePluginIds}
                onOpenResource={(uri) => openResourceUri(uri, bootstrap, { t, queryClient })}
              />
            ) : (
              <div className={fullCenter}>
                <div className={recoveryBox}>
                  <InlineAlert variant="notice">
                    <Heading>{t('shell.pageUnavailableHeading')}</Heading>
                    <Content>
                      <HostMessage
                        id="shell.pageUnavailableBody"
                        values={{
                          path: `${route.pluginId}/${route.pageId}`,
                          code: (chunks) => <code>{chunks}</code>,
                        }}
                      />
                    </Content>
                  </InlineAlert>
                  <div className={recoveryActions}>
                    {bootstrap.accessEnabled &&
                    bootstrap.activePluginIds.includes(route.pluginId) ? (
                      <Button
                        variant="secondary"
                        isDisabled={requestPageAccess.isPending}
                        onPress={() =>
                          requestPageAccess.mutate(
                            buildSpacePageUri(
                              bootstrap.session.space,
                              route.pluginId,
                              route.pageId,
                            ),
                          )
                        }
                      >
                        {t('authorization.requestAccessButton')}
                      </Button>
                    ) : null}
                    <Button
                      variant="accent"
                      onPress={() => navigateTo(defaultRouteFor(bootstrap, locale))}
                    >
                      {t('shell.returnToWorkspace')}
                    </Button>
                  </div>
                </div>
              </div>
            )
          ) : null}

          {route.kind === 'nodes' ? (
            bootstrap.session.canManageOperations ? (
              <Suspense
                fallback={
                  <div className={fullCenter}>
                    <ProgressCircle aria-label={t('shell.loading.nodesAria')} isIndeterminate />
                    <Text>{t('shell.loading.nodesText')}</Text>
                  </div>
                }
              >
                <LazyNodesView />
              </Suspense>
            ) : (
              <div className={fullCenter}>
                <div className={recoveryBox}>
                  <InlineAlert variant="notice">
                    <Heading>{t('nodes.title')}</Heading>
                    <Content>{t('error.accessDenied')}</Content>
                  </InlineAlert>
                  <div className={recoveryActions}>
                    <Button
                      variant="accent"
                      onPress={() => navigateTo(defaultRouteFor(bootstrap, locale))}
                    >
                      {t('shell.returnToWorkspace')}
                    </Button>
                  </div>
                </div>
              </div>
            )
          ) : null}
          {route.kind === 'workflows' || route.kind === 'operations' ? (
            developerMode ? (
              <Suspense
                fallback={
                  <div className={fullCenter}>
                    <ProgressCircle aria-label={t('shell.loading.developerAria')} isIndeterminate />
                    <Text>{t('shell.loading.developerText')}</Text>
                  </div>
                }
              >
                <LazyDeveloperInspectorView
                  clusterId={bootstrap.cluster.id}
                  mode={route.kind}
                  canManageOperations={bootstrap.session.canManageOperations}
                  routeWorkflow={route.kind === 'workflows' ? route.workflow : undefined}
                  routeGroup={route.kind === 'operations' ? route.group : undefined}
                  routeAction={route.kind === 'operations' ? route.action : undefined}
                />
              </Suspense>
            ) : (
              <div className={fullCenter}>
                <div className={recoveryBox}>
                  <InlineAlert variant="informative">
                    <Heading>{t('shell.developerModeRequiredHeading')}</Heading>
                    <Content>{t('shell.developerModeRequiredBody')}</Content>
                  </InlineAlert>
                  <div className={recoveryActions}>
                    <Button variant="accent" onPress={() => setDeveloperMode(true)}>
                      {t('shell.enableDeveloperMode')}
                    </Button>
                    <Button
                      variant="secondary"
                      onPress={() => navigateTo(defaultRouteFor(bootstrap, locale))}
                    >
                      {t('shell.returnToWorkspace')}
                    </Button>
                  </div>
                </div>
              </div>
            )
          ) : null}
          {route.kind === 'settings' ? (
            <Suspense
              fallback={
                <div className={fullCenter}>
                  <ProgressCircle aria-label={t('shell.loading.settingsAria')} isIndeterminate />
                  <Text>{t('shell.loading.settingsText')}</Text>
                </div>
              }
            >
              <LazySettingsView bootstrap={bootstrap} initialTab={route.tab} />
            </Suspense>
          ) : null}
        </main>
        <GlobalMediaBar />
      </div>

      <GlobalSearchDialog bootstrap={bootstrap} />
      <DirectoryBrowserDialog />
    </div>
  );
}
