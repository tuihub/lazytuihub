import { getShelfSubtitle } from '../format';
import { useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GameShelfItem, GamesOverview } from '../types';
import { CoverArt } from './CoverArt';
import { EmptyLibraryState } from './EmptyLibraryState';

interface PosterGridProps {
  readonly items: readonly GameShelfItem[];
  readonly overview: GamesOverview | undefined;
  readonly isFiltered: boolean;
}

export function PosterGrid({ items, overview, isFiltered }: PosterGridProps) {
  const { t } = useGamesI18n();
  const selectedGameId = useGamesStore((state) => state.selectedGameId);
  const selectGame = useGamesStore((state) => state.selectGame);

  if (items.length === 0) {
    return <EmptyLibraryState overview={overview} isFiltered={isFiltered} />;
  }

  return (
    <ul className="games-poster-grid" aria-label={t('games.grid.ariaLabel')}>
      {items.map((item) => {
        const selected = item.id === selectedGameId;
        const subtitle = getShelfSubtitle(item, t);
        const pillLabel = item.needsMatch
          ? t('games.grid.pillNeedsMatch')
          : item.installationCount > 0
            ? t('games.grid.pillInstalled')
            : item.accountCount > 0
              ? t('games.grid.pillOnline')
              : t('games.grid.pillLibrary');

        return (
          <li key={item.id} className="games-poster-cell">
            <button
              type="button"
              className={`games-poster-card ${selected ? 'games-poster-card-selected' : ''}`}
              aria-pressed={selected}
              onClick={() => selectGame(item.id, true)}
            >
              <div className="games-poster-art-wrap">
                <CoverArt
                  src={item.coverUri}
                  title={item.title}
                  statusLabel={pillLabel}
                  needsMatch={item.needsMatch}
                />
                {item.coverUri && item.needsMatch ? (
                  <span className="games-poster-corner-pill games-poster-corner-pill-notice">
                    {t('games.grid.pillNeedsMatch')}
                  </span>
                ) : item.coverUri && item.installationCount > 0 ? (
                  <span className="games-poster-corner-pill">{t('games.grid.pillInstalled')}</span>
                ) : null}
              </div>

              <div className="games-poster-meta">
                <span className="games-poster-title" title={item.title}>
                  {item.title}
                </span>
                <span className="games-poster-subtitle" title={subtitle}>
                  {subtitle}
                </span>
              </div>
            </button>
          </li>
        );
      })}
    </ul>
  );
}
