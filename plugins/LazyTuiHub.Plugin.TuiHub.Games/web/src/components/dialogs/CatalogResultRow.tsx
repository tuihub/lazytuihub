import { Badge } from '@react-spectrum/s2';
import type { ReactNode } from 'react';
import type { GameMetadata } from '../../types';
import { CoverArt } from '../CoverArt';

interface CatalogResultRowProps {
  readonly item: GameMetadata;
  readonly action: ReactNode;
}

export function CatalogResultRow({ item, action }: CatalogResultRowProps) {
  const devLine = item.developers?.join(', ');

  return (
    <li className="games-catalog-result-row">
      <CoverArt src={item.imageUrl} title={item.title} compact className="games-catalog-thumb" />
      <div className="games-catalog-result-info">
        <div className="games-catalog-result-title">{item.title}</div>
        {item.alternativeTitle && item.alternativeTitle !== item.title ? (
          <div className="games-catalog-result-alt">{item.alternativeTitle}</div>
        ) : null}
        <div className="games-catalog-result-meta">
          <Badge variant="neutral" fillStyle="subtle" size="S">
            {item.externalId}
          </Badge>
          {item.releaseDate ? <span>{item.releaseDate}</span> : null}
          {devLine ? <span>{devLine}</span> : null}
        </div>
      </div>
      {action}
    </li>
  );
}
