import {
  Badge,
  Cell,
  Column,
  Row,
  type Selection,
  StatusLight,
  TableBody,
  TableHeader,
  TableView,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { formatDateTime, formatPlaytime, formatProviderName, formatShelfSummary } from '../format';
import { useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GameShelfItem, GamesOverview } from '../types';
import { CoverArt } from './CoverArt';
import { EmptyLibraryState } from './EmptyLibraryState';

interface GamesTableViewProps {
  readonly items: readonly GameShelfItem[];
  readonly overview: GamesOverview | undefined;
  readonly locale: string;
  readonly isFiltered: boolean;
}

const tableStyle = style({
  width: 'full',
  height: 'full',
});

function getStatusVariant(item: GameShelfItem): 'positive' | 'informative' | 'notice' | 'neutral' {
  if (item.needsMatch) return 'notice';
  if (item.installationCount > 0) return 'positive';
  if (item.accountCount > 0) return 'informative';
  return 'neutral';
}

export function GamesTableView({ items, overview, locale, isFiltered }: GamesTableViewProps) {
  const { t } = useGamesI18n();
  const selectedGameId = useGamesStore((state) => state.selectedGameId);
  const selectGame = useGamesStore((state) => state.selectGame);

  if (items.length === 0) {
    return <EmptyLibraryState overview={overview} isFiltered={isFiltered} />;
  }

  const selectedKeys: Selection = selectedGameId ? new Set([selectedGameId]) : new Set();

  const handleSelectionChange = (selection: Selection) => {
    if (selection === 'all') return;
    const first = selection.values().next().value;
    if (first !== undefined) {
      selectGame(String(first), true);
    }
  };

  return (
    <div className="games-table-wrap">
      <TableView
        aria-label={t('games.table.ariaLabel')}
        selectionMode="single"
        selectionStyle="highlight"
        density="regular"
        selectedKeys={selectedKeys}
        onSelectionChange={handleSelectionChange}
        onAction={(key) => selectGame(String(key), true)}
        styles={tableStyle}
      >
        <TableHeader>
          <Column id="title" isRowHeader defaultWidth="3fr" minWidth={220}>
            {t('games.table.colTitle')}
          </Column>
          <Column id="sources" defaultWidth="1.4fr" minWidth={120}>
            {t('games.table.colSources')}
          </Column>
          <Column id="status" defaultWidth="1.4fr" minWidth={140}>
            {t('games.table.colStatus')}
          </Column>
          <Column id="playtime" align="end" width={104}>
            {t('games.table.colPlaytime')}
          </Column>
          <Column id="lastPlayed" align="end" width={132}>
            {t('games.table.colLastPlayed')}
          </Column>
        </TableHeader>
        <TableBody items={items}>
          {(item) => {
            const firstAlias = item.aliases.find(
              (alias) => alias.toLowerCase() !== item.title.toLowerCase(),
            );
            return (
              <Row id={item.id} textValue={item.title}>
                <Cell>
                  <div className="games-table-title-cell">
                    <CoverArt
                      src={item.coverUri}
                      title={item.title}
                      compact
                      needsMatch={item.needsMatch}
                      className="games-table-thumb"
                    />
                    <div className="games-table-title-stack">
                      <span className="games-table-title-text">{item.title}</span>
                      {firstAlias ? (
                        <span className="games-table-alias-text">{firstAlias}</span>
                      ) : null}
                    </div>
                  </div>
                </Cell>
                <Cell>
                  {item.providers.length > 0 ? (
                    <div className="games-chip-row">
                      {item.providers.map((provider) => (
                        <Badge key={provider} variant="neutral" fillStyle="subtle" size="S">
                          {formatProviderName(provider, t)}
                        </Badge>
                      ))}
                    </div>
                  ) : (
                    <Badge variant="notice" fillStyle="subtle" size="S">
                      {t('games.grid.pillNeedsMatch')}
                    </Badge>
                  )}
                </Cell>
                <Cell>
                  <StatusLight variant={getStatusVariant(item)} size="S">
                    {formatShelfSummary(item, t)}
                  </StatusLight>
                </Cell>
                <Cell align="end">
                  <span className="games-tabular games-table-playtime">
                    {formatPlaytime(item.totalMinutes, t)}
                  </span>
                </Cell>
                <Cell align="end">
                  <span className="games-tabular games-table-date">
                    {formatDateTime(item.lastPlayTime, locale)}
                  </span>
                </Cell>
              </Row>
            );
          }}
        </TableBody>
      </TableView>
    </div>
  );
}
