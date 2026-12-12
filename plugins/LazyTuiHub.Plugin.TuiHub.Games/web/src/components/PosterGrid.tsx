import { getShelfSubtitle } from '../format';
import { useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GameShelfItem, GamesOverview } from '../types';
import { CoverArt } from './CoverArt';
import { EmptyLibraryState } from './EmptyLibraryState';

export type PosterDensity = 'large' | 'compact';

interface PosterGridProps {
  readonly items: readonly GameShelfItem[];
  readonly overview: GamesOverview | undefined;
  readonly isFiltered: boolean;
  readonly density?: PosterDensity;
}

export function PosterGrid({ items, overview, isFiltered, density = 'large' }: PosterGridProps) {
  const { t } = useGamesI18n();
  const selectedGameId = useGamesStore((state) => state.selectedGameId);
  const selectGame = useGamesStore((state) => state.selectGame);

  if (items.length === 0) {
    return <EmptyLibraryState overview={overview} isFiltered={isFiltered} />;
  }

  const isCompact = density === 'compact';

  return (
    <ul className={`games-poster-grid is-${density}`} aria-label={t('games.grid.ariaLabel')}>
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
              className={`games-poster-card${isCompact ? ' games-poster-card-compact' : ''}${selected ? ' games-poster-card-selected' : ''}`}
              aria-pressed={selected}
              title={isCompact ? `${item.title} · ${subtitle}` : undefined}
              onClick={() => selectGame(item.id, true)}
            >
              <div
                className={`games-poster-art-wrap${isCompact ? ' games-poster-art-wrap-compact' : ''}`}
              >
                <CoverArt
                  src={item.coverUri}
                  title={item.title}
                  statusLabel={isCompact ? undefined : pillLabel}
                  needsMatch={item.needsMatch}
                  variant={isCompact ? 'compact' : 'large'}
                />
                {isCompact ? (
                  item.needsMatch ? (
                    <span
                      className="games-poster-corner-dot games-poster-corner-dot-notice"
                      aria-hidden="true"
                    />
                  ) : item.installationCount > 0 ? (
                    <span
                      className="games-poster-corner-dot games-poster-corner-dot-installed"
                      aria-hidden="true"
                    />
                  ) : null
                ) : item.coverUri && item.needsMatch ? (
                  <span className="games-poster-corner-pill games-poster-corner-pill-notice">
                    {t('games.grid.pillNeedsMatch')}
                  </span>
                ) : item.coverUri && item.installationCount > 0 ? (
                  <span className="games-poster-corner-pill">{t('games.grid.pillInstalled')}</span>
                ) : null}
              </div>

              {isCompact ? (
                <div className="games-poster-meta">
                  <span className="games-poster-title-compact">{item.title}</span>
                </div>
              ) : (
                <div className="games-poster-meta">
                  <span className="games-poster-title" title={item.title}>
                    {item.title}
                  </span>
                  <span className="games-poster-subtitle" title={subtitle}>
                    {subtitle}
                  </span>
                </div>
              )}
            </button>
          </li>
        );
      })}
    </ul>
  );
}
