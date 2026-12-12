import { ActionButton, Divider, Text } from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import AlertTriangleIcon from '@react-spectrum/s2/icons/AlertTriangle';
import AppsAllIcon from '@react-spectrum/s2/icons/AppsAll';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import CloudIcon from '@react-spectrum/s2/icons/Cloud';
import DeviceDesktopIcon from '@react-spectrum/s2/icons/DeviceDesktop';
import FolderIcon from '@react-spectrum/s2/icons/Folder';
import PluginGearIcon from '@react-spectrum/s2/icons/PluginGear';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import type { ReactNode } from 'react';
import { formatProviderName } from '../format';
import { useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GamesOverview, ShelfScope } from '../types';

interface GamesSidebarProps {
  readonly overview: GamesOverview | undefined;
  readonly isOverlay?: boolean;
  readonly isClosing?: boolean;
  readonly onCloseOverlay?: () => void;
}

const sectionDividerStyle = style({
  marginY: 8,
});

interface ScopeNavEntry {
  readonly id: ShelfScope;
  readonly label: string;
  readonly count: number;
  readonly icon: ReactNode;
  readonly highlight?: boolean;
}

export function GamesSidebar({
  overview,
  isOverlay = false,
  isClosing = false,
  onCloseOverlay,
}: GamesSidebarProps) {
  const { t } = useGamesI18n();
  const section = useGamesStore((state) => state.section);
  const scope = useGamesStore((state) => state.scope);
  const connectionId = useGamesStore((state) => state.connectionId);
  const selectScope = useGamesStore((state) => state.selectScope);
  const selectConnection = useGamesStore((state) => state.selectConnection);
  const setSection = useGamesStore((state) => state.setSection);
  const openDialog = useGamesStore((state) => state.openDialog);

  const counts = overview?.scopeCounts ?? {
    allCount: 0,
    installedCount: 0,
    onlineCount: 0,
    needsMatchCount: 0,
  };
  const origins = overview?.origins ?? [];
  const accountOrigins = origins.filter((origin) => !origin.local);
  const folderOrigins = origins.filter((origin) => origin.local);
  const canViewSources = overview?.permissions.canViewSources ?? false;
  const canManageSources = overview?.permissions.canManageSources ?? false;

  const scopes: readonly ScopeNavEntry[] = [
    {
      id: 'All',
      label: t('games.scope.all'),
      count: counts.allCount,
      icon: <AppsAllIcon />,
    },
    {
      id: 'Installed',
      label: t('games.scope.installed'),
      count: counts.installedCount,
      icon: <DeviceDesktopIcon />,
    },
    {
      id: 'Online',
      label: t('games.scope.online'),
      count: counts.onlineCount,
      icon: <CloudIcon />,
    },
    {
      id: 'Needs match',
      label: t('games.scope.needsMatch'),
      count: counts.needsMatchCount,
      icon: <AlertTriangleIcon />,
      highlight: counts.needsMatchCount > 0,
    },
  ];

  return (
    <aside
      className={`games-sidebar${isOverlay ? ' is-overlay' : ''}${isClosing ? ' is-closing' : ''}`}
      inert={isClosing || undefined}
      aria-label={t('games.sidebar.navAria')}
    >
      {isOverlay ? (
        <div className="games-drawer-top">
          <span className="games-inspector-kicker">{t('games.sidebar.navAria')}</span>
          <ActionButton
            isQuiet
            size="XS"
            aria-label={t('games.sidebar.closeAria')}
            onPress={() => onCloseOverlay?.()}
          >
            <CloseIcon />
          </ActionButton>
        </div>
      ) : null}
      <div className="games-sidebar-scroll">
        <div className="games-sidebar-group">
          <div className="games-sidebar-heading">{t('games.sidebar.libraryHeading')}</div>
          <nav className="games-sidebar-list" aria-label={t('games.sidebar.libraryScopesAria')}>
            {scopes.map((item) => {
              const active = section === 'library' && connectionId === null && scope === item.id;
              return (
                <button
                  key={item.id}
                  type="button"
                  className={`games-nav-item ${active ? 'games-nav-item-active' : ''}`}
                  aria-current={active ? 'page' : undefined}
                  onClick={() => selectScope(item.id)}
                >
                  <span className="games-nav-item-lead">
                    {item.icon}
                    <span className="games-nav-item-label">{item.label}</span>
                  </span>
                  <span
                    className={`games-nav-count ${item.highlight ? 'games-nav-count-notice' : ''}`}
                  >
                    {item.count}
                  </span>
                </button>
              );
            })}
          </nav>
        </div>

        {canViewSources ? (
          <>
            <Divider size="S" styles={sectionDividerStyle} />
            <div className="games-sidebar-group">
              <div className="games-sidebar-heading-row">
                <span className="games-sidebar-heading">{t('games.sidebar.sourcesHeading')}</span>
                {canManageSources ? (
                  <ActionButton
                    size="XS"
                    isQuiet
                    aria-label={t('games.sidebar.connectAccountAria')}
                    onPress={() => openDialog({ type: 'connect-account' })}
                  >
                    <AddIcon />
                  </ActionButton>
                ) : null}
              </div>

              <button
                type="button"
                className={`games-nav-item ${section === 'sources' ? 'games-nav-item-active' : ''}`}
                aria-current={section === 'sources' ? 'page' : undefined}
                onClick={() => setSection('sources')}
              >
                <span className="games-nav-item-lead">
                  <PluginGearIcon />
                  <span className="games-nav-item-label">
                    {t('games.sidebar.sourcesAndFolders')}
                  </span>
                </span>
                <span className="games-nav-count">{origins.length}</span>
              </button>

              {accountOrigins.length > 0 ? (
                <div className="games-sidebar-subgroup">
                  <div className="games-sidebar-subheading">
                    {t('games.sidebar.connectedAccounts')}
                  </div>
                  <div className="games-sidebar-list">
                    {accountOrigins.map((origin) => {
                      const active = section === 'library' && connectionId === origin.id;
                      const providerName = formatProviderName(origin.provider, t);
                      return (
                        <button
                          key={origin.id}
                          type="button"
                          className={`games-nav-item ${active ? 'games-nav-item-active' : ''}`}
                          aria-current={active ? 'page' : undefined}
                          title={
                            origin.connected
                              ? `${providerName} · ${origin.label}`
                              : t('games.sidebar.disconnectedSuffix', {
                                  provider: providerName,
                                  label: origin.label,
                                })
                          }
                          onClick={() => selectConnection(origin.id)}
                        >
                          <span className="games-nav-item-lead">
                            <span
                              className={`games-origin-dot ${origin.connected ? 'games-origin-dot-online' : 'games-origin-dot-offline'}`}
                              aria-hidden="true"
                            />
                            <span className="games-nav-item-label">{origin.label}</span>
                          </span>
                          <span className="games-nav-count">{origin.gameCount}</span>
                        </button>
                      );
                    })}
                  </div>
                </div>
              ) : null}

              {folderOrigins.length > 0 ? (
                <div className="games-sidebar-subgroup">
                  <div className="games-sidebar-subheading">
                    {t('games.sidebar.scannedFolders')}
                  </div>
                  <div className="games-sidebar-list">
                    {folderOrigins.map((origin) => {
                      const active = section === 'library' && connectionId === origin.id;
                      return (
                        <button
                          key={origin.id}
                          type="button"
                          className={`games-nav-item ${active ? 'games-nav-item-active' : ''}`}
                          aria-current={active ? 'page' : undefined}
                          title={`${formatProviderName(origin.provider, t)} · ${origin.label}`}
                          onClick={() => selectConnection(origin.id)}
                        >
                          <span className="games-nav-item-lead">
                            <FolderIcon />
                            <span className="games-nav-item-label">{origin.label}</span>
                          </span>
                          <span className="games-nav-count">{origin.gameCount}</span>
                        </button>
                      );
                    })}
                  </div>
                </div>
              ) : null}

              {origins.length === 0 ? (
                <div className="games-sidebar-empty">
                  <Text>{t('games.sidebar.emptySources')}</Text>
                </div>
              ) : null}
            </div>
          </>
        ) : null}
      </div>
    </aside>
  );
}
