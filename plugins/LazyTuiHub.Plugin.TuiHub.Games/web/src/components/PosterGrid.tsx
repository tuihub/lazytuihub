import { getShelfSubtitle } from '../format';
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
  const selectedGameId = useGamesStore((state) => state.selectedGameId);
  const selectGame = useGamesStore((state) => state.selectGame);

  if (items.length === 0) {
    return <EmptyLibraryState overview={overview} isFiltered={isFiltered} />;
  }

  return (
    <ul className="games-poster-grid" aria-label="Game poster grid">
      {items.map((item) => {
        const selected = item.id === selectedGameId;
        const subtitle = getShelfSubtitle(item);
        const pillLabel = item.needsMatch
          ? 'Needs match'
          : item.installationCount > 0
            ? 'Installed'
            : item.accountCount > 0
              ? 'Online'
              : 'Library';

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
                    Needs match
                  </span>
                ) : item.coverUri && item.installationCount > 0 ? (
                  <span className="games-poster-corner-pill">Installed</span>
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
