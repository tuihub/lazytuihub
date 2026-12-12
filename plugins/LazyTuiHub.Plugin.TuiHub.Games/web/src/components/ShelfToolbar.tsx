import {
  ActionButton,
  Badge,
  Menu,
  MenuItem,
  MenuTrigger,
  Picker,
  PickerItem,
  SearchField,
  SegmentedControl,
  SegmentedControlItem,
  Text,
  type TextFieldRef,
  ToggleButton,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import FolderSearchIcon from '@react-spectrum/s2/icons/FolderSearch';
import LayoutIcon from '@react-spectrum/s2/icons/Layout';
import RefreshIcon from '@react-spectrum/s2/icons/Refresh';
import TableIcon from '@react-spectrum/s2/icons/Table';
import UserAddIcon from '@react-spectrum/s2/icons/UserAdd';
import ViewGridIcon from '@react-spectrum/s2/icons/ViewGrid';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import type { RefObject } from 'react';
import { formatProviderName } from '../format';
import { useGamesStore } from '../store';
import type { GamesOverview, ShelfSort, ViewMode } from '../types';

interface ShelfToolbarProps {
  readonly overview: GamesOverview | undefined;
  readonly resultCount: number;
  readonly isRefreshing: boolean;
  readonly onRefresh: () => void;
  readonly searchRef: RefObject<TextFieldRef<HTMLInputElement> | null>;
}

const ALL_VALUE = '__all__';

const searchFieldStyle = style({
  width: 220,
  minWidth: 160,
  flexShrink: 1,
});

const pickerStyle = style({
  width: 152,
  flexShrink: 0,
});

const sortPickerStyle = style({
  width: 156,
  flexShrink: 0,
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
}: ShelfToolbarProps) {
  const scope = useGamesStore((state) => state.scope);
  const connectionId = useGamesStore((state) => state.connectionId);
  const query = useGamesStore((state) => state.query);
  const category = useGamesStore((state) => state.category);
  const provider = useGamesStore((state) => state.provider);
  const sort = useGamesStore((state) => state.sort);
  const viewMode = useGamesStore((state) => state.viewMode);
  const inspectorOpen = useGamesStore((state) => state.inspectorOpen);

  const setQuery = useGamesStore((state) => state.setQuery);
  const setCategory = useGamesStore((state) => state.setCategory);
  const setProvider = useGamesStore((state) => state.setProvider);
  const setSort = useGamesStore((state) => state.setSort);
  const setViewMode = useGamesStore((state) => state.setViewMode);
  const setInspectorOpen = useGamesStore((state) => state.setInspectorOpen);
  const selectConnection = useGamesStore((state) => state.selectConnection);
  const clearFilters = useGamesStore((state) => state.clearFilters);
  const openDialog = useGamesStore((state) => state.openDialog);

  const categories = overview?.categories ?? [];
  const providerFilters = overview?.providerFilters ?? [];
  const activeOrigin = connectionId
    ? (overview?.origins.find((origin) => origin.id === connectionId) ?? null)
    : null;
  const canAdd = overview?.permissions.canAdd ?? false;
  const canManageSources = overview?.permissions.canManageSources ?? false;

  const headingLabel = activeOrigin ? activeOrigin.label : scope === 'All' ? 'All games' : scope;

  const hasActiveFilters = Boolean(query.trim() || category || provider || connectionId);

  return (
    <section className="games-toolbar" aria-label="Library toolbar">
      <div className="games-toolbar-row">
        <div className="games-toolbar-title-group">
          <h1 className="games-toolbar-heading">{headingLabel}</h1>
          <Badge variant="neutral" fillStyle="subtle">
            <span className="games-tabular">{resultCount}</span>
          </Badge>
          {activeOrigin ? (
            <ActionButton
              size="XS"
              isQuiet
              aria-label="Clear source filter"
              onPress={() => selectConnection(activeOrigin.id)}
            >
              <CloseIcon />
              <Text>Clear source</Text>
            </ActionButton>
          ) : null}
          {hasActiveFilters && !activeOrigin ? (
            <ActionButton size="XS" isQuiet onPress={clearFilters}>
              <CloseIcon />
              <Text>Clear filters</Text>
            </ActionButton>
          ) : null}
        </div>

        <div className={toolbarRightStyle}>
          <SegmentedControl
            aria-label="Library view mode"
            selectedKey={viewMode}
            onSelectionChange={(key) => setViewMode(String(key) as ViewMode)}
          >
            <SegmentedControlItem id="grid" aria-label="Poster grid view">
              <ViewGridIcon />
            </SegmentedControlItem>
            <SegmentedControlItem id="table" aria-label="Table view">
              <TableIcon />
            </SegmentedControlItem>
          </SegmentedControl>

          <ToggleButton
            isSelected={inspectorOpen}
            onChange={setInspectorOpen}
            aria-label="Toggle inspector"
          >
            <LayoutIcon />
            <Text>Inspector</Text>
          </ToggleButton>

          <MenuTrigger align="end">
            <ActionButton aria-label="Library actions">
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
                <Text>Add Game</Text>
              </MenuItem>
              <MenuItem
                id="connect-account"
                isDisabled={!canManageSources || (overview?.providers.length ?? 0) === 0}
              >
                <UserAddIcon />
                <Text>Connect Account</Text>
              </MenuItem>
              <MenuItem
                id="scan-folder"
                isDisabled={!canManageSources || (overview?.scanners.length ?? 0) === 0}
              >
                <FolderSearchIcon />
                <Text>Scan Local Folder</Text>
              </MenuItem>
              <MenuItem id="refresh" isDisabled={isRefreshing}>
                <RefreshIcon />
                <Text>{isRefreshing ? 'Refreshing…' : 'Refresh'}</Text>
              </MenuItem>
            </Menu>
          </MenuTrigger>
        </div>
      </div>

      <div className="games-toolbar-filters">
        <div className={toolbarLeftStyle}>
          <SearchField
            ref={searchRef}
            aria-label="Search games by title or alias"
            placeholder="Search titles & aliases…"
            size="S"
            value={query}
            onChange={setQuery}
            styles={searchFieldStyle}
          />

          <Picker
            aria-label="Filter by category"
            size="S"
            selectedKey={category ?? ALL_VALUE}
            onSelectionChange={(key) => {
              const next = key ? String(key) : ALL_VALUE;
              setCategory(next === ALL_VALUE ? null : next);
            }}
            styles={pickerStyle}
          >
            <PickerItem id={ALL_VALUE}>All categories</PickerItem>
            {categories.map((cat) => (
              <PickerItem key={cat} id={cat}>
                {cat}
              </PickerItem>
            ))}
          </Picker>

          <Picker
            aria-label="Filter by provider"
            size="S"
            selectedKey={provider ?? ALL_VALUE}
            onSelectionChange={(key) => {
              const next = key ? String(key) : ALL_VALUE;
              setProvider(next === ALL_VALUE ? null : next);
            }}
            styles={pickerStyle}
          >
            <PickerItem id={ALL_VALUE}>All providers</PickerItem>
            {providerFilters.map((prov) => (
              <PickerItem key={prov} id={prov}>
                {formatProviderName(prov)}
              </PickerItem>
            ))}
          </Picker>

          <Picker
            aria-label="Sort games"
            size="S"
            selectedKey={sort}
            onSelectionChange={(key) => {
              if (key) setSort(String(key) as ShelfSort);
            }}
            styles={sortPickerStyle}
          >
            <PickerItem id="Title">Sort: Title</PickerItem>
            <PickerItem id="Recently played">Sort: Recently played</PickerItem>
            <PickerItem id="Most played">Sort: Most played</PickerItem>
          </Picker>
        </div>
      </div>
    </section>
  );
}
