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
import { useGamesI18n } from '../i18n';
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
  const { t } = useGamesI18n();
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
          <Heading>{t('games.empty.filteredTitle')}</Heading>
          <Content>{t('games.empty.filteredBody')}</Content>
          <ButtonGroup>
            <Button variant="secondary" onPress={clearFilters}>
              {t('games.toolbar.clearFilters')}
            </Button>
          </ButtonGroup>
        </IllustratedMessage>
      </div>
    );
  }

  return (
    <div className={containerStyle}>
      <IllustratedMessage size="M">
        <Heading>{t('games.empty.libraryTitle')}</Heading>
        <Content>{t('games.empty.libraryBody')}</Content>
        <ButtonGroup>
          {canManageSources && hasProviders ? (
            <Button variant="accent" onPress={() => openDialog({ type: 'connect-account' })}>
              <UserAddIcon />
              <Text>{t('games.toolbar.connectAccount')}</Text>
            </Button>
          ) : null}
          {canManageSources && hasScanners ? (
            <Button variant="secondary" onPress={() => openDialog({ type: 'scan-directory' })}>
              <FolderSearchIcon />
              <Text>{t('games.toolbar.scanFolder')}</Text>
            </Button>
          ) : null}
          {canAdd ? (
            <Button variant="secondary" onPress={() => openDialog({ type: 'add-game' })}>
              <AddIcon />
              <Text>{t('games.toolbar.addGame')}</Text>
            </Button>
          ) : null}
        </ButtonGroup>
      </IllustratedMessage>
    </div>
  );
}
