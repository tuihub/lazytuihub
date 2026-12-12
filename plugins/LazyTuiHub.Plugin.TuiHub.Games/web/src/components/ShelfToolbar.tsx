import {
  ActionButton,
  Badge,
  Menu,
  MenuItem,
  MenuTrigger,
  Picker,
  PickerItem,
  SearchField,
  Text,
  type TextFieldRef,
  ToggleButton,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import AppsAllIcon from '@react-spectrum/s2/icons/AppsAll';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import FilterIcon from '@react-spectrum/s2/icons/Filter';
import FolderSearchIcon from '@react-spectrum/s2/icons/FolderSearch';
import LayoutIcon from '@react-spectrum/s2/icons/Layout';
import ListBulletedIcon from '@react-spectrum/s2/icons/ListBulleted';
import RefreshIcon from '@react-spectrum/s2/icons/Refresh';
import SearchIcon from '@react-spectrum/s2/icons/Search';
import TableIcon from '@react-spectrum/s2/icons/Table';
import UserAddIcon from '@react-spectrum/s2/icons/UserAdd';
import ViewGridIcon from '@react-spectrum/s2/icons/ViewGrid';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { type CSSProperties, type KeyboardEvent, type RefObject, useEffect, useState } from 'react';
import { formatProviderName } from '../format';
import { useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GamesOverview, ShelfSort, ViewMode } from '../types';

interface ShelfToolbarProps {
  readonly overview: GamesOverview | undefined;
  readonly resultCount: number;
  readonly isRefreshing: boolean;
  readonly onRefresh: () => void;
  readonly searchRef: RefObject<TextFieldRef<HTMLInputElement> | null>;
  readonly mobileSearchFocusNonce: number;
}

const ALL_VALUE = '__all__';
const VIEW_MODES: readonly ViewMode[] = ['grid', 'compact', 'table'];

const searchFieldStyle = style({
  width: 220,
  minWidth: 160,
  flexShrink: 1,
});

const mobileSearchFieldStyle = style({
  width: 'full',
});

const pickerStyle = style({
  width: 152,
  flexShrink: 0,
});

const sortPickerStyle = style({
  width: 156,
  flexShrink: 0,
});

const mobilePickerStyle = style({
  width: 'full',
});

const toolbarLeftStyle = style({
  display: 'flex',
  alignItems: 'center',
  flexWrap: 'wrap',
  gap: 8,
  flexGrow: 1,
  minWidth: 0,
});

const toolbarRightStyle = style({
  display: 'flex',
  alignItems: 'center',
  flexWrap: 'wrap',
  gap: 8,
  flexShrink: 0,
});

export function ShelfToolbar({
  overview,
  resultCount,
  isRefreshing,
  onRefresh,
  searchRef,
  mobileSearchFocusNonce,
}: ShelfToolbarProps) {
  const { t } = useGamesI18n();
  const layoutMode = useGamesStore((state) => state.layoutMode);
  const scope = useGamesStore((state) => state.scope);
  const connectionId = useGamesStore((state) => state.connectionId);
  const query = useGamesStore((state) => state.query);
  const category = useGamesStore((state) => state.category);
  const provider = useGamesStore((state) => state.provider);
  const sort = useGamesStore((state) => state.sort);
  const viewMode = useGamesStore((state) => state.viewMode);
  const sidebarOpen = useGamesStore((state) => state.sidebarOpen);
  const inspectorOpen = useGamesStore((state) => state.inspectorOpen);
  const overlaySidebarOpen = useGamesStore((state) => state.overlaySidebarOpen);
  const overlayInspectorOpen = useGamesStore((state) => state.overlayInspectorOpen);

  const setQuery = useGamesStore((state) => state.setQuery);
  const setCategory = useGamesStore((state) => state.setCategory);
  const setProvider = useGamesStore((state) => state.setProvider);
  const setSort = useGamesStore((state) => state.setSort);
  const setViewMode = useGamesStore((state) => state.setViewMode);
  const toggleSidebar = useGamesStore((state) => state.toggleSidebar);
  const setInspectorOpen = useGamesStore((state) => state.setInspectorOpen);
  const selectConnection = useGamesStore((state) => state.selectConnection);
  const clearFilters = useGamesStore((state) => state.clearFilters);
  const openDialog = useGamesStore((state) => state.openDialog);

  const [mobileSearchOpen, setMobileSearchOpen] = useState(false);
  const [mobileFiltersOpen, setMobileFiltersOpen] = useState(false);

  const isMobile = layoutMode === 'mobile';
  const isSidebarActive = layoutMode === 'wide' ? sidebarOpen : overlaySidebarOpen;
  const isInspectorActive = layoutMode === 'wide' ? inspectorOpen : overlayInspectorOpen;

  useEffect(() => {
    if (mobileSearchFocusNonce === 0) {
      return;
    }
    if (isMobile) {
      setMobileSearchOpen(true);
    }
    const frame = window.requestAnimationFrame(() => {
      searchRef.current?.focus();
      searchRef.current?.select();
    });
    return () => window.cancelAnimationFrame(frame);
  }, [isMobile, mobileSearchFocusNonce, searchRef]);

  const categories = overview?.categories ?? [];
  const providerFilters = overview?.providerFilters ?? [];
  const activeOrigin = connectionId
    ? (overview?.origins.find((origin) => origin.id === connectionId) ?? null)
    : null;
  const canAdd = overview?.permissions.canAdd ?? false;
  const canManageSources = overview?.permissions.canManageSources ?? false;

  const scopeLabel = (() => {
    switch (scope) {
      case 'Installed':
        return t('games.scope.installed');
      case 'Online':
        return t('games.scope.online');
      case 'Needs match':
        return t('games.scope.needsMatch');
      default:
        return t('games.scope.all');
    }
  })();

  const headingLabel = activeOrigin ? activeOrigin.label : scopeLabel;
  const hasActiveFilters = Boolean(query.trim() || category || provider || connectionId);
  const hasMobileFilterIndicator = Boolean(
    category || provider || connectionId || sort !== 'Title',
  );
  const showMobileSearch = mobileSearchOpen || query.trim().length > 0;
  const activeViewIndex = Math.max(0, VIEW_MODES.indexOf(viewMode));

  const handleSwitcherKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') {
      return;
    }
    event.preventDefault();
    event.stopPropagation();
    const delta = event.key === 'ArrowRight' ? 1 : -1;
    const nextIdx = (activeViewIndex + delta + VIEW_MODES.length) % VIEW_MODES.length;
    const nextMode = VIEW_MODES[nextIdx];
    setViewMode(nextMode);
    event.currentTarget
      .querySelector<HTMLButtonElement>(`[data-games-view-tab="${nextMode}"]`)
      ?.focus();
  };

  const renderViewSwitcher = (compact: boolean) => (
    <div
      role="tablist"
      aria-label={t('games.toolbar.viewModeAria')}
      className={`games-view-switcher${compact ? ' is-compact' : ''}`}
      style={{ '--active-view-index': activeViewIndex } as CSSProperties}
      onKeyDown={handleSwitcherKeyDown}
    >
      <span className="games-view-thumb" aria-hidden="true" />
      <button
        type="button"
        role="tab"
        aria-selected={viewMode === 'grid'}
        aria-label={t('games.toolbar.gridViewAria')}
        tabIndex={viewMode === 'grid' ? 0 : -1}
        data-games-view-tab="grid"
        className={`games-view-tab${viewMode === 'grid' ? ' is-selected' : ''}`}
        onClick={() => setViewMode('grid')}
      >
        <ViewGridIcon />
        {!compact ? <span>{t('games.toolbar.gridView')}</span> : null}
      </button>
      <button
        type="button"
        role="tab"
        aria-selected={viewMode === 'compact'}
        aria-label={t('games.toolbar.compactViewAria')}
        tabIndex={viewMode === 'compact' ? 0 : -1}
        data-games-view-tab="compact"
        className={`games-view-tab${viewMode === 'compact' ? ' is-selected' : ''}`}
        onClick={() => setViewMode('compact')}
      >
        <AppsAllIcon />
        {!compact ? <span>{t('games.toolbar.compactView')}</span> : null}
      </button>
      <button
        type="button"
        role="tab"
        aria-selected={viewMode === 'table'}
        aria-label={t('games.toolbar.tableViewAria')}
        tabIndex={viewMode === 'table' ? 0 : -1}
        data-games-view-tab="table"
        className={`games-view-tab${viewMode === 'table' ? ' is-selected' : ''}`}
        onClick={() => setViewMode('table')}
      >
        <TableIcon />
        {!compact ? <span>{t('games.toolbar.tableView')}</span> : null}
      </button>
    </div>
  );

  const actionsMenu = (
    <MenuTrigger align="end">
      <ActionButton size="S" aria-label={t('games.toolbar.actionsAria')}>
        <AddIcon />
      </ActionButton>
      <Menu
        onAction={(key) => {
          switch (String(key)) {
            case 'add-game':
              openDialog({ type: 'add-game' });
              break;
            case 'connect-account':
              openDialog({ type: 'connect-account' });
              break;
            case 'scan-folder':
              openDialog({ type: 'scan-directory' });
              break;
            case 'refresh':
              onRefresh();
              break;
          }
        }}
      >
        <MenuItem id="add-game" isDisabled={!canAdd}>
          <AddIcon />
          <Text>{t('games.toolbar.addGame')}</Text>
        </MenuItem>
        <MenuItem
          id="connect-account"
          isDisabled={!canManageSources || (overview?.providers.length ?? 0) === 0}
        >
          <UserAddIcon />
          <Text>{t('games.toolbar.connectAccount')}</Text>
        </MenuItem>
        <MenuItem
          id="scan-folder"
          isDisabled={!canManageSources || (overview?.scanners.length ?? 0) === 0}
        >
          <FolderSearchIcon />
          <Text>{t('games.toolbar.scanFolder')}</Text>
        </MenuItem>
        <MenuItem id="refresh" isDisabled={isRefreshing}>
          <RefreshIcon />
          <Text>{isRefreshing ? t('games.common.refreshing') : t('games.common.refresh')}</Text>
        </MenuItem>
      </Menu>
    </MenuTrigger>
  );

  if (isMobile) {
    return (
      <section className="games-toolbar is-mobile" aria-label={t('games.toolbar.ariaLabel')}>
        <div className="games-toolbar-mobile-top">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('games.toolbar.toggleSidebarAria')}
            aria-pressed={isSidebarActive}
            onPress={toggleSidebar}
          >
            <ListBulletedIcon />
          </ActionButton>

          <div className="games-toolbar-mobile-title">
            <h1 className="games-toolbar-heading">{headingLabel}</h1>
            <Badge variant="neutral" fillStyle="subtle" size="S">
              <span className="games-tabular">{resultCount}</span>
            </Badge>
          </div>

          <div className="games-toolbar-mobile-actions">
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('games.toolbar.toggleSearchAria')}
              aria-pressed={showMobileSearch}
              onPress={() => {
                if (showMobileSearch && query.trim().length > 0) {
                  setQuery('');
                  setMobileSearchOpen(false);
                } else {
                  setMobileSearchOpen((prev) => !prev);
                }
              }}
            >
              <SearchIcon />
            </ActionButton>

            <span className="games-filter-btn-wrap">
              <ActionButton
                isQuiet
                size="S"
                aria-label={t('games.toolbar.toggleFiltersAria')}
                aria-pressed={mobileFiltersOpen}
                onPress={() => setMobileFiltersOpen((prev) => !prev)}
              >
                <FilterIcon />
              </ActionButton>
              {hasMobileFilterIndicator ? (
                <span className="games-filter-dot" aria-hidden="true" />
              ) : null}
            </span>

            {renderViewSwitcher(true)}

            <ToggleButton
              size="S"
              isQuiet
              isSelected={isInspectorActive}
              onChange={setInspectorOpen}
              aria-label={t('games.toolbar.toggleInspectorAria')}
            >
              <LayoutIcon />
            </ToggleButton>

            {actionsMenu}
          </div>
        </div>

        {showMobileSearch ? (
          <div className="games-toolbar-mobile-search">
            <SearchField
              ref={searchRef}
              aria-label={t('games.toolbar.searchAria')}
              placeholder={t('games.toolbar.searchPlaceholder')}
              size="S"
              value={query}
              onChange={setQuery}
              styles={mobileSearchFieldStyle}
            />
          </div>
        ) : null}

        {mobileFiltersOpen ? (
          <div className="games-toolbar-mobile-filters">
            <Picker
              aria-label={t('games.toolbar.filterCategoryAria')}
              size="S"
              selectedKey={category ?? ALL_VALUE}
              onSelectionChange={(key) => {
                const next = key ? String(key) : ALL_VALUE;
                setCategory(next === ALL_VALUE ? null : next);
              }}
              styles={mobilePickerStyle}
            >
              <PickerItem id={ALL_VALUE}>{t('games.toolbar.allCategories')}</PickerItem>
              {categories.map((cat) => (
                <PickerItem key={cat} id={cat}>
                  {cat}
                </PickerItem>
              ))}
            </Picker>

            <Picker
              aria-label={t('games.toolbar.filterProviderAria')}
              size="S"
              selectedKey={provider ?? ALL_VALUE}
              onSelectionChange={(key) => {
                const next = key ? String(key) : ALL_VALUE;
                setProvider(next === ALL_VALUE ? null : next);
              }}
              styles={mobilePickerStyle}
            >
              <PickerItem id={ALL_VALUE}>{t('games.toolbar.allProviders')}</PickerItem>
              {providerFilters.map((prov) => (
                <PickerItem key={prov} id={prov}>
                  {formatProviderName(prov, t)}
                </PickerItem>
              ))}
            </Picker>

            <Picker
              aria-label={t('games.toolbar.sortAria')}
              size="S"
              selectedKey={sort}
              onSelectionChange={(key) => {
                if (key) setSort(String(key) as ShelfSort);
              }}
              styles={mobilePickerStyle}
            >
              <PickerItem id="Title">{t('games.toolbar.sortTitle')}</PickerItem>
              <PickerItem id="Recently played">{t('games.toolbar.sortRecentlyPlayed')}</PickerItem>
              <PickerItem id="Most played">{t('games.toolbar.sortMostPlayed')}</PickerItem>
            </Picker>

            {hasActiveFilters ? (
              <div className="games-toolbar-mobile-clear">
                <ActionButton size="S" isQuiet onPress={clearFilters}>
                  <CloseIcon />
                  <Text>{t('games.toolbar.clearFilters')}</Text>
                </ActionButton>
              </div>
            ) : null}
          </div>
        ) : null}
      </section>
    );
  }

  return (
    <section className="games-toolbar" aria-label={t('games.toolbar.ariaLabel')}>
      <div className="games-toolbar-row">
        <div className="games-toolbar-title-group">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('games.toolbar.toggleSidebarAria')}
            aria-pressed={isSidebarActive}
            onPress={toggleSidebar}
          >
            <ListBulletedIcon />
          </ActionButton>
          <h1 className="games-toolbar-heading">{headingLabel}</h1>
          <Badge variant="neutral" fillStyle="subtle">
            <span className="games-tabular">{resultCount}</span>
          </Badge>
          {activeOrigin ? (
            <ActionButton
              size="XS"
              isQuiet
              aria-label={t('games.toolbar.clearSourceAria')}
              onPress={() => selectConnection(activeOrigin.id)}
            >
              <CloseIcon />
              <Text>{t('games.toolbar.clearSource')}</Text>
            </ActionButton>
          ) : null}
          {hasActiveFilters && !activeOrigin ? (
            <ActionButton size="XS" isQuiet onPress={clearFilters}>
              <CloseIcon />
              <Text>{t('games.toolbar.clearFilters')}</Text>
            </ActionButton>
          ) : null}
        </div>

        <div className={toolbarRightStyle}>
          {renderViewSwitcher(false)}

          <ToggleButton
            size="S"
            isSelected={isInspectorActive}
            onChange={setInspectorOpen}
            aria-label={t('games.toolbar.toggleInspectorAria')}
          >
            <LayoutIcon />
            <Text>{t('games.toolbar.inspector')}</Text>
          </ToggleButton>

          {actionsMenu}
        </div>
      </div>

      <div className="games-toolbar-filters">
        <div className={toolbarLeftStyle}>
          <SearchField
            ref={searchRef}
            aria-label={t('games.toolbar.searchAria')}
            placeholder={t('games.toolbar.searchPlaceholder')}
            size="S"
            value={query}
            onChange={setQuery}
            styles={searchFieldStyle}
          />

          <Picker
            aria-label={t('games.toolbar.filterCategoryAria')}
            size="S"
            selectedKey={category ?? ALL_VALUE}
            onSelectionChange={(key) => {
              const next = key ? String(key) : ALL_VALUE;
              setCategory(next === ALL_VALUE ? null : next);
            }}
            styles={pickerStyle}
          >
            <PickerItem id={ALL_VALUE}>{t('games.toolbar.allCategories')}</PickerItem>
            {categories.map((cat) => (
              <PickerItem key={cat} id={cat}>
                {cat}
              </PickerItem>
            ))}
          </Picker>

          <Picker
            aria-label={t('games.toolbar.filterProviderAria')}
            size="S"
            selectedKey={provider ?? ALL_VALUE}
            onSelectionChange={(key) => {
              const next = key ? String(key) : ALL_VALUE;
              setProvider(next === ALL_VALUE ? null : next);
            }}
            styles={pickerStyle}
          >
            <PickerItem id={ALL_VALUE}>{t('games.toolbar.allProviders')}</PickerItem>
            {providerFilters.map((prov) => (
              <PickerItem key={prov} id={prov}>
                {formatProviderName(prov, t)}
              </PickerItem>
            ))}
          </Picker>

          <Picker
            aria-label={t('games.toolbar.sortAria')}
            size="S"
            selectedKey={sort}
            onSelectionChange={(key) => {
              if (key) setSort(String(key) as ShelfSort);
            }}
            styles={sortPickerStyle}
          >
            <PickerItem id="Title">{t('games.toolbar.sortTitle')}</PickerItem>
            <PickerItem id="Recently played">{t('games.toolbar.sortRecentlyPlayed')}</PickerItem>
            <PickerItem id="Most played">{t('games.toolbar.sortMostPlayed')}</PickerItem>
          </Picker>
        </div>
      </div>
    </section>
  );
}
