import { ActionButton, Divider, Text } from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import AlertTriangleIcon from '@react-spectrum/s2/icons/AlertTriangle';
import AppsAllIcon from '@react-spectrum/s2/icons/AppsAll';
import CloudIcon from '@react-spectrum/s2/icons/Cloud';
import DeviceDesktopIcon from '@react-spectrum/s2/icons/DeviceDesktop';
import FolderIcon from '@react-spectrum/s2/icons/Folder';
import PluginGearIcon from '@react-spectrum/s2/icons/PluginGear';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import type { ReactNode } from 'react';
import { formatProviderName } from '../format';
import { useGamesStore } from '../store';
import type { GamesOverview, ShelfScope } from '../types';

interface GamesSidebarProps {
  readonly overview: GamesOverview | undefined;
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

export function GamesSidebar({ overview }: GamesSidebarProps) {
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
      label: 'All games',
      count: counts.allCount,
      icon: <AppsAllIcon />,
    },
    {
      id: 'Installed',
      label: 'Installed',
      count: counts.installedCount,
      icon: <DeviceDesktopIcon />,
    },
    {
      id: 'Online',
      label: 'Online',
      count: counts.onlineCount,
      icon: <CloudIcon />,
    },
    {
      id: 'Needs match',
      label: 'Needs match',
      count: counts.needsMatchCount,
      icon: <AlertTriangleIcon />,
      highlight: counts.needsMatchCount > 0,
    },
  ];

  return (
    <aside className="games-sidebar" aria-label="Game Library navigation">
      <div className="games-sidebar-scroll">
        <div className="games-sidebar-group">
          <div className="games-sidebar-heading">Library</div>
          <nav className="games-sidebar-list" aria-label="Library scopes">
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
                <span className="games-sidebar-heading">Sources</span>
                {canManageSources ? (
                  <ActionButton
                    size="XS"
                    isQuiet
                    aria-label="Connect account"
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
                  <span className="games-nav-item-label">Sources &amp; Folders</span>
                </span>
                <span className="games-nav-count">{origins.length}</span>
              </button>

              {accountOrigins.length > 0 ? (
                <div className="games-sidebar-subgroup">
                  <div className="games-sidebar-subheading">Connected Accounts</div>
                  <div className="games-sidebar-list">
                    {accountOrigins.map((origin) => {
                      const active = section === 'library' && connectionId === origin.id;
                      return (
                        <button
                          key={origin.id}
                          type="button"
                          className={`games-nav-item ${active ? 'games-nav-item-active' : ''}`}
                          aria-current={active ? 'page' : undefined}
                          title={`${formatProviderName(origin.provider)} · ${origin.label}${origin.connected ? '' : ' (Disconnected)'}`}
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
                  <div className="games-sidebar-subheading">Scanned Folders</div>
                  <div className="games-sidebar-list">
                    {folderOrigins.map((origin) => {
                      const active = section === 'library' && connectionId === origin.id;
                      return (
                        <button
                          key={origin.id}
                          type="button"
                          className={`games-nav-item ${active ? 'games-nav-item-active' : ''}`}
                          aria-current={active ? 'page' : undefined}
                          title={`${formatProviderName(origin.provider)} · ${origin.label}`}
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
                  <Text>No accounts or folders configured yet.</Text>
                </div>
              ) : null}
            </div>
          </>
        ) : null}
      </div>
    </aside>
  );
}
