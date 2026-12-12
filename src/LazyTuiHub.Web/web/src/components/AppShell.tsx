import {
  ActionButton,
  Badge,
  Button,
  Content,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  StatusLight,
  Text,
} from '@react-spectrum/s2';
import Apps from '@react-spectrum/s2/icons/Apps';
import Bookmark from '@react-spectrum/s2/icons/Bookmark';
import BrightnessContrast from '@react-spectrum/s2/icons/BrightnessContrast';
import ChevronDoubleLeft from '@react-spectrum/s2/icons/ChevronDoubleLeft';
import ChevronDoubleRight from '@react-spectrum/s2/icons/ChevronDoubleRight';
import Close from '@react-spectrum/s2/icons/Close';
import GlobeGrid from '@react-spectrum/s2/icons/GlobeGrid';
import Keyboard from '@react-spectrum/s2/icons/Keyboard';
import Layers from '@react-spectrum/s2/icons/Layers';
import MenuHamburger from '@react-spectrum/s2/icons/MenuHamburger';
import Plugin from '@react-spectrum/s2/icons/Plugin';
import Search from '@react-spectrum/s2/icons/Search';
import Settings from '@react-spectrum/s2/icons/Settings';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { lazy, Suspense, useEffect, useMemo } from 'react';
import { ApiError, formatErrorMessage, hostFetchJson } from '../services/apiClient';
import { webEventStream } from '../services/eventStream';
import { appRouter, parseRoute, pluginPageHref, useAppLocation } from '../services/router';
import { formatShortcutLabel, shortcutDispatcher } from '../services/shortcuts';
import { pageBadgeKey, useShellStore } from '../state/shellStore';
import type { BootstrapResponse, WebPageSummary, WebStatusResponse } from '../types/api';
import { DirectoryBrowserDialog } from './DirectoryBrowserDialog';
import { OperationsPalette } from './OperationsRunner';
import { PluginHostView } from './PluginHostView';
import { SignInView } from './SignInView';

const LazyNodesView = lazy(() =>
  import('../views/NodesView').then((mod) => ({ default: mod.NodesView })),
);
const LazyWorkflowsView = lazy(() =>
  import('../views/WorkflowsView').then((mod) => ({ default: mod.WorkflowsView })),
);
const LazyOperationsView = lazy(() =>
  import('../views/OperationsView').then((mod) => ({ default: mod.OperationsView })),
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
    default:
      return <Plugin />;
  }
}

function sortedPages(pages: readonly WebPageSummary[]): WebPageSummary[] {
  return [...pages].sort((a, b) => {
    if (a.order !== b.order) {
      return a.order - b.order;
    }
    return a.title.localeCompare(b.title);
  });
}

function defaultRouteFor(bootstrap: BootstrapResponse): string {
  const ordered = sortedPages(bootstrap.pages);
  if (ordered.length > 0) {
    return pluginPageHref(ordered[0].pluginId, ordered[0].id);
  }
  if (bootstrap.session.canManageOperations) {
    return '/nodes';
  }
  return '/settings';
}

export function AppShell() {
  const queryClient = useQueryClient();
  const location = useAppLocation();
  const route = useMemo(() => parseRoute(location.pathname), [location.pathname]);

  const colorScheme = useShellStore((state) => state.colorScheme);
  const toggleColorScheme = useShellStore((state) => state.toggleColorScheme);
  const sidebarCollapsed = useShellStore((state) => state.sidebarCollapsed);
  const toggleSidebar = useShellStore((state) => state.toggleSidebar);
  const mobileNavOpen = useShellStore((state) => state.mobileNavOpen);
  const setMobileNavOpen = useShellStore((state) => state.setMobileNavOpen);
  const authToken = useShellStore((state) => state.authToken);
  const selectedAccount = useShellStore((state) => state.selectedAccount);
  const setSelectedAccount = useShellStore((state) => state.setSelectedAccount);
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
    queryFn: async () => {
      const response = await fetch('/api/web/status', { cache: 'no-store' });
      if (!response.ok) {
        throw new ApiError(response.status, `Unable to reach host status (${response.status}).`);
      }
      return (await response.json()) as WebStatusResponse;
    },
    retry: 1,
    staleTime: 60_000,
  });

  const accessEnabled = statusQuery.data?.accessEnabled ?? false;
  const clusterId = statusQuery.data?.clusterId ?? 'local';
  const requiresSignIn = statusQuery.isSuccess && accessEnabled && !authToken;

  const bootstrapQuery = useQuery({
    queryKey: ['host-bootstrap', authToken ?? 'local', selectedAccount ?? 'default'],
    queryFn: () => hostFetchJson<BootstrapResponse>('/api/web/bootstrap'),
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

    const key = `${bootstrap.cluster.id}:${authToken ?? 'local'}:${selectedAccount ?? ''}`;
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
      } else if (event.type === 'capabilities.executed') {
        void queryClient.invalidateQueries({ queryKey: ['host-capabilities'] });
      }
    });

    return () => {
      unsubscribe();
      webEventStream.stop();
    };
  }, [bootstrap, requiresSignIn, authToken, selectedAccount, queryClient]);

  // Redirect home route to first available plugin page or system view.
  useEffect(() => {
    if (bootstrap && route.kind === 'home') {
      appRouter.navigate(defaultRouteFor(bootstrap), { replace: true });
    }
  }, [bootstrap, route.kind]);

  // Close mobile drawer when route changes.
  useEffect(() => {
    return appRouter.subscribe(() => {
      setMobileNavOpen(false);
    });
  }, [setMobileNavOpen]);

  if (statusQuery.isLoading) {
    return (
      <div className={fullCenter}>
        <ProgressCircle aria-label="Connecting to LazyTuiHub" isIndeterminate />
        <Text>Connecting to LazyTuiHub workspace...</Text>
      </div>
    );
  }

  if (statusQuery.isError) {
    return (
      <div className={fullCenter}>
        <div className={recoveryBox}>
          <InlineAlert variant="negative">
            <Heading>Workspace unreachable</Heading>
            <Content>
              {formatErrorMessage(statusQuery.error, 'Unable to contact LazyTuiHub host.')}
            </Content>
          </InlineAlert>
          <div className={recoveryActions}>
            <Button variant="accent" onPress={() => void statusQuery.refetch()}>
              Retry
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
        onAuthenticated={() => {
          void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
        }}
      />
    );
  }

  if (bootstrapQuery.isLoading) {
    return (
      <div className={fullCenter}>
        <ProgressCircle aria-label="Loading workspace" isIndeterminate />
        <Text>Loading workspace modules...</Text>
      </div>
    );
  }

  if (bootstrapQuery.isError || !bootstrap) {
    const errorMessage = formatErrorMessage(
      bootstrapQuery.error,
      'Failed to load workspace bootstrap.',
    );
    return (
      <div className={fullCenter}>
        <div className={recoveryBox}>
          <InlineAlert variant="negative">
            <Heading>Unable to open workspace</Heading>
            <Content>{errorMessage}</Content>
          </InlineAlert>
          <div className={recoveryActions}>
            <Button variant="accent" onPress={() => void bootstrapQuery.refetch()}>
              Retry
            </Button>
            {selectedAccount ? (
              <Button
                variant="secondary"
                onPress={() => {
                  setSelectedAccount(null);
                  void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
                }}
              >
                Use Personal Account
              </Button>
            ) : null}
            {accessEnabled ? (
              <Button variant="negative" onPress={() => clearSession(null)}>
                Sign Out
              </Button>
            ) : null}
          </div>
        </div>
      </div>
    );
  }

  const orderedModules = sortedPages(bootstrap.pages);
  const navigateTo = (href: string) => {
    appRouter.navigate(href);
    setMobileNavOpen(false);
  };

  const activePluginPage =
    route.kind === 'plugin'
      ? (orderedModules.find(
          (page) => page.pluginId === route.pluginId && page.id === route.pageId,
        ) ?? null)
      : null;

  const currentTitle =
    route.kind === 'plugin'
      ? (activePluginPage?.title ?? route.pageId)
      : route.kind === 'nodes'
        ? 'Nodes & Cluster'
        : route.kind === 'workflows'
          ? 'Workflows'
          : route.kind === 'operations'
            ? 'Operations'
            : route.kind === 'settings'
              ? 'Settings'
              : 'LazyTuiHub';

  const sseLabel =
    sseStatus === 'connected' ? 'Live' : sseStatus === 'connecting' ? 'Connecting' : 'Reconnecting';
  const sseVariant =
    sseStatus === 'connected' ? 'positive' : sseStatus === 'connecting' ? 'informative' : 'notice';

  const shortcutHint = formatShortcutLabel('Mod+K');

  return (
    <div className={`lth-app-shell${sidebarCollapsed ? ' is-sidebar-collapsed' : ''}`}>
      {mobileNavOpen ? (
        <button
          type="button"
          className="lth-mobile-backdrop"
          aria-label="Close navigation menu"
          onClick={() => setMobileNavOpen(false)}
        />
      ) : null}

      <aside
        className={`lth-sidebar${mobileNavOpen ? ' is-mobile-open' : ''}`}
        aria-label="Workspace navigation"
      >
        <div className="lth-sidebar-header">
          <button
            type="button"
            className="lth-brand-button"
            title={sidebarCollapsed ? 'LazyTuiHub' : undefined}
            aria-label={sidebarCollapsed ? 'LazyTuiHub' : undefined}
            onClick={() => navigateTo(defaultRouteFor(bootstrap))}
          >
            <span className="lth-brand-mark" aria-hidden="true">
              LT
            </span>
            {!sidebarCollapsed ? <span className="lth-brand-title">LazyTuiHub</span> : null}
          </button>

          <div className="lth-sidebar-collapse-desktop">
            <ActionButton
              isQuiet
              size="S"
              aria-label={sidebarCollapsed ? 'Expand sidebar' : 'Collapse sidebar'}
              onPress={toggleSidebar}
            >
              {sidebarCollapsed ? <ChevronDoubleRight /> : <ChevronDoubleLeft />}
            </ActionButton>
          </div>
          <div className="lth-sidebar-close-mobile">
            <ActionButton
              isQuiet
              size="S"
              aria-label="Close sidebar"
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
            title={`Operations Palette (${shortcutHint})`}
            onClick={() => setPaletteOpen(true)}
          >
            <Search />
            {!sidebarCollapsed ? (
              <>
                <span className="lth-palette-trigger-label">Operations...</span>
                <kbd className="lth-kbd">{shortcutHint}</kbd>
              </>
            ) : null}
          </button>
        </div>

        <nav className="lth-sidebar-nav" aria-label="Primary sections">
          {orderedModules.length > 0 ? (
            <div className="lth-nav-section">
              {!sidebarCollapsed ? <div className="lth-nav-section-label">Modules</div> : null}
              {orderedModules.map((page) => {
                const href = pluginPageHref(page.pluginId, page.id);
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
                    title={sidebarCollapsed ? page.title : undefined}
                    onClick={() => navigateTo(href)}
                  >
                    <span className="lth-nav-icon">{renderModuleIcon(page.icon)}</span>
                    {!sidebarCollapsed ? <span className="lth-nav-label">{page.title}</span> : null}
                    {badgeCount !== null ? (
                      <span
                        className={`lth-nav-badge${sidebarCollapsed ? ' is-compact' : ''}`}
                        title={`${badgeCount} items`}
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
            {!sidebarCollapsed ? <div className="lth-nav-section-label">System</div> : null}

            <button
              type="button"
              className={`lth-nav-item${route.kind === 'nodes' ? ' is-active' : ''}`}
              aria-current={route.kind === 'nodes' ? 'page' : undefined}
              title={sidebarCollapsed ? 'Nodes & Cluster' : undefined}
              onClick={() => navigateTo('/nodes')}
            >
              <span className="lth-nav-icon">
                <GlobeGrid />
              </span>
              {!sidebarCollapsed ? (
                <span className="lth-nav-label">Nodes &amp; Cluster</span>
              ) : null}
              {!sidebarCollapsed && bootstrap.cluster.peerCount > 0 ? (
                <Badge size="S" variant="neutral" fillStyle="subtle">
                  {bootstrap.cluster.peerCount + 1}
                </Badge>
              ) : null}
            </button>

            <button
              type="button"
              className={`lth-nav-item${route.kind === 'workflows' ? ' is-active' : ''}`}
              aria-current={route.kind === 'workflows' ? 'page' : undefined}
              title={sidebarCollapsed ? 'Workflows' : undefined}
              onClick={() => navigateTo('/workflows')}
            >
              <span className="lth-nav-icon">
                <Layers />
              </span>
              {!sidebarCollapsed ? <span className="lth-nav-label">Workflows</span> : null}
            </button>

            <button
              type="button"
              className={`lth-nav-item${route.kind === 'operations' ? ' is-active' : ''}`}
              aria-current={route.kind === 'operations' ? 'page' : undefined}
              title={sidebarCollapsed ? 'Operations' : undefined}
              onClick={() => navigateTo('/operations')}
            >
              <span className="lth-nav-icon">
                <Keyboard />
              </span>
              {!sidebarCollapsed ? <span className="lth-nav-label">Operations</span> : null}
            </button>

            <button
              type="button"
              className={`lth-nav-item${route.kind === 'settings' ? ' is-active' : ''}`}
              aria-current={route.kind === 'settings' ? 'page' : undefined}
              title={sidebarCollapsed ? 'Settings' : undefined}
              onClick={() => navigateTo('/settings')}
            >
              <span className="lth-nav-icon">
                <Settings />
              </span>
              {!sidebarCollapsed ? <span className="lth-nav-label">Settings</span> : null}
              {restartRequired ? (
                <span className="lth-restart-dot" title="Host restart required" />
              ) : null}
            </button>
          </div>
        </nav>

        <div className="lth-sidebar-footer">
          <Divider />
          {!sidebarCollapsed ? (
            <div className="lth-footer-meta">
              <div className="lth-footer-cluster" title={`Cluster: ${bootstrap.cluster.id}`}>
                <span className="lth-footer-label">Workspace</span>
                <code className="lth-footer-id">{bootstrap.cluster.id}</code>
              </div>
              {bootstrap.accessEnabled ? (
                <div className="lth-footer-account" title={`Account: ${bootstrap.session.account}`}>
                  {bootstrap.session.username} · {bootstrap.session.account}
                </div>
              ) : null}
            </div>
          ) : null}

          <div className="lth-footer-controls">
            <div title={`Event stream: ${sseLabel}`}>
              <StatusLight size="S" variant={sseVariant}>
                {!sidebarCollapsed ? sseLabel : undefined}
              </StatusLight>
            </div>
            <ActionButton
              isQuiet
              size="S"
              aria-label={`Switch to ${colorScheme === 'light' ? 'dark' : 'light'} theme`}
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
            aria-label="Open navigation menu"
            onPress={() => setMobileNavOpen(true)}
          >
            <MenuHamburger />
          </ActionButton>
          <span className="lth-mobile-title">{currentTitle}</span>
          <div className="lth-mobile-actions">
            <ActionButton
              isQuiet
              size="S"
              aria-label="Open Operations Palette"
              onPress={() => setPaletteOpen(true)}
            >
              <Search />
            </ActionButton>
            <ActionButton
              isQuiet
              size="S"
              aria-label={`Switch to ${colorScheme === 'light' ? 'dark' : 'light'} theme`}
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
              />
            ) : (
              <div className={fullCenter}>
                <div className={recoveryBox}>
                  <InlineAlert variant="notice">
                    <Heading>Module page unavailable</Heading>
                    <Content>
                      The page{' '}
                      <code>
                        {route.pluginId}/{route.pageId}
                      </code>{' '}
                      is either disabled, not loaded, or not permitted for the current account.
                    </Content>
                  </InlineAlert>
                  <div className={recoveryActions}>
                    <Button variant="accent" onPress={() => navigateTo(defaultRouteFor(bootstrap))}>
                      Return to Workspace
                    </Button>
                  </div>
                </div>
              </div>
            )
          ) : null}

          {route.kind === 'nodes' ? (
            <Suspense
              fallback={
                <div className={fullCenter}>
                  <ProgressCircle aria-label="Loading cluster nodes" isIndeterminate />
                  <Text>Loading cluster nodes...</Text>
                </div>
              }
            >
              <LazyNodesView />
            </Suspense>
          ) : null}
          {route.kind === 'workflows' ? (
            <Suspense
              fallback={
                <div className={fullCenter}>
                  <ProgressCircle aria-label="Loading workflow canvas" isIndeterminate />
                  <Text>Loading workflow canvas...</Text>
                </div>
              }
            >
              <LazyWorkflowsView clusterId={bootstrap.cluster.id} />
            </Suspense>
          ) : null}
          {route.kind === 'operations' ? (
            <Suspense
              fallback={
                <div className={fullCenter}>
                  <ProgressCircle aria-label="Loading operations" isIndeterminate />
                  <Text>Loading operations...</Text>
                </div>
              }
            >
              <LazyOperationsView />
            </Suspense>
          ) : null}
          {route.kind === 'settings' ? (
            <Suspense
              fallback={
                <div className={fullCenter}>
                  <ProgressCircle aria-label="Loading settings" isIndeterminate />
                  <Text>Loading settings...</Text>
                </div>
              }
            >
              <LazySettingsView bootstrap={bootstrap} initialTab={route.tab} />
            </Suspense>
          ) : null}
        </main>
      </div>

      <OperationsPalette />
      <DirectoryBrowserDialog />
    </div>
  );
}
