import { ActionButton, Badge, Menu, MenuItem, MenuTrigger, Text } from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import AlertTriangleIcon from '@react-spectrum/s2/icons/AlertTriangle';
import ChevronLeftIcon from '@react-spectrum/s2/icons/ChevronLeft';
import ChevronRightIcon from '@react-spectrum/s2/icons/ChevronRight';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import CloudIcon from '@react-spectrum/s2/icons/Cloud';
import CloudStateDisconnectedIcon from '@react-spectrum/s2/icons/CloudStateDisconnected';
import DeleteIcon from '@react-spectrum/s2/icons/Delete';
import DownloadIcon from '@react-spectrum/s2/icons/Download';
import EditIcon from '@react-spectrum/s2/icons/Edit';
import MoreIcon from '@react-spectrum/s2/icons/More';
import PluginIcon from '@react-spectrum/s2/icons/Plugin';
import RefreshIcon from '@react-spectrum/s2/icons/Refresh';
import UploadIcon from '@react-spectrum/s2/icons/Upload';
import { useEffect, useMemo, useState } from 'react';
import {
  addMonthsToKey,
  formatTimestampRelative,
  getMonthGridDateKeys,
  getWeekdayLabels,
  keyToCivil,
  keyToLocalDate,
  todayDateKey,
} from '../dateUtils';
import { resolveCalendarDisplayName, useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalDavConnectionInfo, CalendarInfo } from '../types';

interface CalendarSidebarProps {
  readonly calendars: readonly CalendarInfo[];
  readonly connections: readonly CalDavConnectionInfo[];
  readonly canWrite: boolean;
  readonly activeDateDots: ReadonlySet<string>;
  readonly busyCalendarName: string | null;
  readonly busyConnectionName: string | null;
  readonly isOverlay: boolean;
  readonly isClosing?: boolean;
  readonly onCloseOverlay: () => void;
  readonly onToggleVisibility: (calendar: CalendarInfo) => void;
  readonly onRefreshCalendar: (calendar: CalendarInfo) => void;
  readonly onExportIcs: (calendar: CalendarInfo) => void;
  readonly onSyncConnection: (connection: CalDavConnectionInfo) => void;
}

function shortPluginTag(pluginId: string): string {
  const parts = pluginId.split('.').filter(Boolean);
  return parts.length > 0 ? parts[parts.length - 1] : pluginId;
}

function hostFromUri(uri: string): string {
  try {
    return new URL(uri).host;
  } catch {
    return uri;
  }
}

export function CalendarSidebar({
  calendars,
  connections,
  canWrite,
  activeDateDots,
  busyCalendarName,
  busyConnectionName,
  isOverlay,
  isClosing = false,
  onCloseOverlay,
  onToggleVisibility,
  onRefreshCalendar,
  onExportIcs,
  onSyncConnection,
}: CalendarSidebarProps) {
  const { locale, t } = useCalendarI18n();
  const layoutMode = useCalendarStore((s) => s.layoutMode);
  const anchorDateKey = useCalendarStore((s) => s.anchorDateKey);
  const selectDate = useCalendarStore((s) => s.selectDate);
  const openDialog = useCalendarStore((s) => s.openDialog);

  const [miniMonthKey, setMiniMonthKey] = useState(anchorDateKey);

  useEffect(() => {
    setMiniMonthKey(anchorDateKey);
  }, [anchorDateKey]);

  const miniCivil = keyToCivil(miniMonthKey);
  const miniHeading = useMemo(
    () =>
      new Intl.DateTimeFormat(locale, { year: 'numeric', month: 'long' }).format(
        keyToLocalDate(miniMonthKey),
      ),
    [locale, miniMonthKey],
  );
  const weekdays = useMemo(() => getWeekdayLabels(locale, 'narrow'), [locale]);
  const miniCells = useMemo(
    () => getMonthGridDateKeys(miniCivil.year, miniCivil.month - 1),
    [miniCivil.year, miniCivil.month],
  );
  const todayKey = todayDateKey();

  const localCalendars = calendars.filter((c) => c.sourceKind === 'LOCAL');
  const calDavCalendars = calendars.filter((c) => c.sourceKind === 'CALDAV');
  const subscriptionCalendars = calendars.filter((c) => c.sourceKind === 'SUBSCRIPTION');
  const pluginCalendars = calendars.filter((c) => c.sourceKind === 'PLUGIN');

  const connectedNames = new Set(connections.map((conn) => conn.name));
  const orphanCalDavCalendars = calDavCalendars.filter(
    (cal) => !cal.caldavConnection || !connectedNames.has(cal.caldavConnection),
  );

  const renderCalendarRow = (calendar: CalendarInfo, nested = false) => {
    const label = resolveCalendarDisplayName(calendar, locale) || t('calendar.common.untitled');
    const isBusy = busyCalendarName === calendar.name;
    const isRefreshable =
      calendar.sourceKind === 'SUBSCRIPTION' ||
      (calendar.sourceKind === 'CALDAV' && Boolean(calendar.caldavConnection));
    const isLocal = calendar.sourceKind === 'LOCAL';
    const isSubscription = calendar.sourceKind === 'SUBSCRIPTION';
    const isDisconnectedCalDav = calendar.sourceKind === 'CALDAV' && !calendar.caldavConnection;

    return (
      <div key={calendar.name} className={`lth-cal-layer-row${nested ? ' is-nested' : ''}`}>
        <label className="lth-cal-layer-toggle">
          <input
            type="checkbox"
            className="lth-cal-layer-checkbox"
            checked={calendar.visible}
            disabled={!calendar.canManage}
            aria-label={t('calendar.sidebar.visibilityAria', { name: label })}
            onChange={() => onToggleVisibility(calendar)}
          />
          <span
            className={`lth-cal-color-dot${calendar.visible ? ' is-checked' : ''}`}
            style={{
              backgroundColor: calendar.visible ? calendar.color : 'transparent',
              borderColor: calendar.color,
            }}
            aria-hidden="true"
          />
          <span className="lth-cal-layer-meta">
            <span className="lth-cal-layer-name" title={label}>
              {label}
            </span>
            {calendar.sourceKind === 'PLUGIN' && calendar.ownerPluginId ? (
              <span className="lth-cal-layer-sub">
                <PluginIcon />
                <span>{shortPluginTag(calendar.ownerPluginId)}</span>
              </span>
            ) : isDisconnectedCalDav ? (
              <span className="lth-cal-layer-sub">
                <Badge size="S" variant="neutral" fillStyle="subtle">
                  {t('calendar.sidebar.calDavDisconnectedBadge')}
                </Badge>
              </span>
            ) : calendar.lastSyncTime ? (
              <span className="lth-cal-layer-sub">
                {t('calendar.sidebar.lastSynced', {
                  time: formatTimestampRelative(calendar.lastSyncTime, locale),
                })}
              </span>
            ) : null}
          </span>
        </label>

        {calendar.lastSyncError ? (
          <span
            className="lth-cal-sync-error-icon"
            title={t('calendar.sidebar.syncErrorTooltip', { error: calendar.lastSyncError })}
          >
            <AlertTriangleIcon />
          </span>
        ) : null}

        <span className="lth-cal-layer-count lth-cal-tabular">{calendar.eventCount}</span>

        <MenuTrigger align="end">
          <ActionButton
            isQuiet
            size="XS"
            isDisabled={isBusy}
            aria-label={t('calendar.sidebar.actionsAria', { name: label })}
          >
            <MoreIcon />
          </ActionButton>
          <Menu
            onAction={(key) => {
              switch (String(key)) {
                case 'edit':
                  openDialog({ type: 'edit-calendar', calendar });
                  break;
                case 'refresh':
                  onRefreshCalendar(calendar);
                  break;
                case 'import':
                  openDialog({ type: 'import-ics', calendar });
                  break;
                case 'export':
                  onExportIcs(calendar);
                  break;
                case 'delete':
                  openDialog({ type: 'delete-calendar', calendar });
                  break;
              }
            }}
          >
            {calendar.canManage ? (
              <MenuItem id="edit">
                <EditIcon />
                <Text>{t('calendar.sidebar.actionEdit')}</Text>
              </MenuItem>
            ) : null}
            {isRefreshable && calendar.canManage ? (
              <MenuItem id="refresh">
                <RefreshIcon />
                <Text>{t('calendar.sidebar.actionRefresh')}</Text>
              </MenuItem>
            ) : null}
            {isLocal && calendar.canEditEvents ? (
              <MenuItem id="import">
                <UploadIcon />
                <Text>{t('calendar.sidebar.actionImportIcs')}</Text>
              </MenuItem>
            ) : null}
            <MenuItem id="export">
              <DownloadIcon />
              <Text>{t('calendar.sidebar.actionExportIcs')}</Text>
            </MenuItem>
            {calendar.canManage ? (
              <MenuItem id="delete">
                <DeleteIcon />
                <Text>
                  {isSubscription
                    ? t('calendar.sidebar.actionUnsubscribe')
                    : t('calendar.sidebar.actionDelete')}
                </Text>
              </MenuItem>
            ) : null}
          </Menu>
        </MenuTrigger>
      </div>
    );
  };

  return (
    <aside
      className={`lth-cal-sidebar${isOverlay ? ' is-overlay' : ''}${isClosing ? ' is-closing' : ''}`}
      inert={isClosing || undefined}
      aria-label={t('calendar.sidebar.ariaLabel')}
    >
      {isOverlay ? (
        <div className="lth-cal-drawer-top">
          <span className="lth-cal-inspector-kicker">{t('calendar.sidebar.ariaLabel')}</span>
          <ActionButton
            isQuiet
            size="XS"
            aria-label={t('calendar.sidebar.closeAria')}
            onPress={onCloseOverlay}
          >
            <CloseIcon />
          </ActionButton>
        </div>
      ) : null}

      <div className="lth-cal-mini-month">
        <div className="lth-cal-mini-header">
          <span className="lth-cal-mini-title">{miniHeading}</span>
          <div className="lth-cal-mini-nav">
            <ActionButton
              isQuiet
              size="XS"
              aria-label={t('calendar.sidebar.miniPrevMonth')}
              onPress={() => setMiniMonthKey((prev) => addMonthsToKey(prev, -1))}
            >
              <ChevronLeftIcon />
            </ActionButton>
            <ActionButton
              isQuiet
              size="XS"
              aria-label={t('calendar.sidebar.miniNextMonth')}
              onPress={() => setMiniMonthKey((prev) => addMonthsToKey(prev, 1))}
            >
              <ChevronRightIcon />
            </ActionButton>
          </div>
        </div>

        <div className="lth-cal-mini-weekdays" aria-hidden="true">
          {weekdays.map((day) => (
            <span key={day.key} className="lth-cal-mini-weekday">
              {day.label}
            </span>
          ))}
        </div>

        <div className="lth-cal-mini-grid">
          {miniCells.map((cellKey) => {
            const cell = keyToCivil(cellKey);
            const inMonth = cell.month === miniCivil.month;
            const isToday = cellKey === todayKey;
            const isSelected = cellKey === anchorDateKey;
            const hasActivity = activeDateDots.has(cellKey);
            return (
              <button
                key={cellKey}
                type="button"
                className={`lth-cal-mini-day lth-cal-tabular${inMonth ? '' : ' is-outside'}${isToday ? ' is-today' : ''}${isSelected ? ' is-selected' : ''}`}
                onClick={() => {
                  selectDate(cellKey, false);
                  if (layoutMode === 'mobile') {
                    onCloseOverlay();
                  }
                }}
              >
                <span>{cell.day}</span>
                {hasActivity ? <span className="lth-cal-mini-dot" aria-hidden="true" /> : null}
              </button>
            );
          })}
        </div>
      </div>

      <div className="lth-cal-sidebar-sections">
        {/* 1. My Calendars (LOCAL) */}
        <section className="lth-cal-layer-section">
          <div className="lth-cal-section-header">
            <span className="lth-cal-section-title">{t('calendar.sidebar.sectionLocal')}</span>
            {canWrite ? (
              <ActionButton
                isQuiet
                size="XS"
                aria-label={t('calendar.sidebar.addLocalAria')}
                onPress={() => openDialog({ type: 'create-calendar' })}
              >
                <AddIcon />
              </ActionButton>
            ) : null}
          </div>
          {localCalendars.length > 0 ? (
            <div className="lth-cal-layer-list">
              {localCalendars.map((cal) => renderCalendarRow(cal))}
            </div>
          ) : (
            <p className="lth-cal-section-empty">{t('calendar.sidebar.emptyLocal')}</p>
          )}
        </section>

        {/* 2. CalDAV Accounts & Calendars */}
        <section className="lth-cal-layer-section">
          <div className="lth-cal-section-header">
            <span className="lth-cal-section-title">{t('calendar.sidebar.sectionCalDav')}</span>
            {canWrite ? (
              <ActionButton
                isQuiet
                size="XS"
                aria-label={t('calendar.sidebar.addCalDavAria')}
                onPress={() => openDialog({ type: 'connect-caldav' })}
              >
                <AddIcon />
              </ActionButton>
            ) : null}
          </div>

          {connections.length > 0 || orphanCalDavCalendars.length > 0 ? (
            <div className="lth-cal-caldav-groups">
              {connections.map((conn) => {
                const connCals = calDavCalendars.filter(
                  (cal) => cal.caldavConnection === conn.name,
                );
                const isSyncing = busyConnectionName === conn.name;
                return (
                  <div key={conn.name} className="lth-cal-caldav-account">
                    <div className="lth-cal-caldav-header">
                      <span className="lth-cal-caldav-lead">
                        <CloudIcon />
                        <span className="lth-cal-caldav-meta">
                          <span className="lth-cal-caldav-title" title={conn.displayName}>
                            {conn.displayName || hostFromUri(conn.serverUri)}
                          </span>
                          <span className="lth-cal-caldav-host">{hostFromUri(conn.serverUri)}</span>
                        </span>
                      </span>

                      {conn.lastSyncError ? (
                        <span
                          className="lth-cal-sync-error-icon"
                          title={t('calendar.sidebar.syncErrorTooltip', {
                            error: conn.lastSyncError,
                          })}
                        >
                          <AlertTriangleIcon />
                        </span>
                      ) : null}

                      {conn.canManage ? (
                        <MenuTrigger align="end">
                          <ActionButton
                            isQuiet
                            size="XS"
                            isDisabled={isSyncing}
                            aria-label={t('calendar.sidebar.calDavAccountActionsAria', {
                              name: conn.displayName || conn.serverUri,
                            })}
                          >
                            <MoreIcon />
                          </ActionButton>
                          <Menu
                            onAction={(key) => {
                              if (key === 'sync') {
                                onSyncConnection(conn);
                              } else if (key === 'disconnect') {
                                openDialog({ type: 'disconnect-caldav', connection: conn });
                              }
                            }}
                          >
                            <MenuItem id="sync">
                              <RefreshIcon />
                              <Text>{t('calendar.sidebar.calDavSyncAccount')}</Text>
                            </MenuItem>
                            <MenuItem id="disconnect">
                              <CloudStateDisconnectedIcon />
                              <Text>{t('calendar.sidebar.calDavDisconnectAccount')}</Text>
                            </MenuItem>
                          </Menu>
                        </MenuTrigger>
                      ) : null}
                    </div>

                    {connCals.length > 0 ? (
                      <div className="lth-cal-layer-list">
                        {connCals.map((cal) => renderCalendarRow(cal, true))}
                      </div>
                    ) : null}
                  </div>
                );
              })}

              {orphanCalDavCalendars.length > 0 ? (
                <div className="lth-cal-layer-list">
                  {orphanCalDavCalendars.map((cal) => renderCalendarRow(cal))}
                </div>
              ) : null}
            </div>
          ) : (
            <p className="lth-cal-section-empty">{t('calendar.sidebar.emptyCalDav')}</p>
          )}
        </section>

        {/* 3. Subscriptions (.ics / webcal://) */}
        <section className="lth-cal-layer-section">
          <div className="lth-cal-section-header">
            <span className="lth-cal-section-title">
              {t('calendar.sidebar.sectionSubscriptions')}
            </span>
            {canWrite ? (
              <ActionButton
                isQuiet
                size="XS"
                aria-label={t('calendar.sidebar.addSubscriptionAria')}
                onPress={() => openDialog({ type: 'subscribe-calendar' })}
              >
                <AddIcon />
              </ActionButton>
            ) : null}
          </div>
          {subscriptionCalendars.length > 0 ? (
            <div className="lth-cal-layer-list">
              {subscriptionCalendars.map((cal) => renderCalendarRow(cal))}
            </div>
          ) : (
            <p className="lth-cal-section-empty">{t('calendar.sidebar.emptySubscriptions')}</p>
          )}
        </section>

        {/* 4. Plugin Calendars (PLUGIN) */}
        <section className="lth-cal-layer-section">
          <div className="lth-cal-section-header">
            <span className="lth-cal-section-title">{t('calendar.sidebar.sectionPlugins')}</span>
          </div>
          {pluginCalendars.length > 0 ? (
            <div className="lth-cal-layer-list">
              {pluginCalendars.map((cal) => renderCalendarRow(cal))}
            </div>
          ) : (
            <p className="lth-cal-section-empty">{t('calendar.sidebar.emptyPlugins')}</p>
          )}
        </section>
      </div>
    </aside>
  );
}
