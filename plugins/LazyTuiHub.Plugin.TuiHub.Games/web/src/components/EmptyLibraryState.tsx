import {
  Button,
  ButtonGroup,
  Content,
  Heading,
  IllustratedMessage,
  Text,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import FolderSearchIcon from '@react-spectrum/s2/icons/FolderSearch';
import UserAddIcon from '@react-spectrum/s2/icons/UserAdd';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useGamesStore } from '../store';
import type { GamesOverview } from '../types';

interface EmptyLibraryStateProps {
  readonly overview: GamesOverview | undefined;
  readonly isFiltered: boolean;
}

const containerStyle = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'center',
  padding: 32,
  minHeight: 320,
});

export function EmptyLibraryState({ overview, isFiltered }: EmptyLibraryStateProps) {
  const openDialog = useGamesStore((state) => state.openDialog);
  const clearFilters = useGamesStore((state) => state.clearFilters);

  const canAdd = overview?.permissions.canAdd ?? false;
  const canManageSources = overview?.permissions.canManageSources ?? false;
  const hasProviders = (overview?.providers.length ?? 0) > 0;
  const hasScanners = (overview?.scanners.length ?? 0) > 0;

  if (isFiltered) {
    return (
      <div className={containerStyle}>
        <IllustratedMessage size="M">
          <Heading>No matching games</Heading>
          <Content>
            No games match the current scope, source, or filter criteria. Adjust your filters or
            clear them to browse the full library.
          </Content>
          <ButtonGroup>
            <Button variant="secondary" onPress={clearFilters}>
              Clear filters
            </Button>
          </ButtonGroup>
        </IllustratedMessage>
      </div>
    );
  }

  return (
    <div className={containerStyle}>
      <IllustratedMessage size="M">
        <Heading>Your game library is empty</Heading>
        <Content>
          Connect an online account, scan a local games folder, or add a game manually to start
          building your library.
        </Content>
        <ButtonGroup>
          {canManageSources && hasProviders ? (
            <Button variant="accent" onPress={() => openDialog({ type: 'connect-account' })}>
              <UserAddIcon />
              <Text>Connect Account</Text>
            </Button>
          ) : null}
          {canManageSources && hasScanners ? (
            <Button variant="secondary" onPress={() => openDialog({ type: 'scan-directory' })}>
              <FolderSearchIcon />
              <Text>Scan Local Folder</Text>
            </Button>
          ) : null}
          {canAdd ? (
            <Button variant="secondary" onPress={() => openDialog({ type: 'add-game' })}>
              <AddIcon />
              <Text>Add Game</Text>
            </Button>
          ) : null}
        </ButtonGroup>
      </IllustratedMessage>
    </div>
  );
}
