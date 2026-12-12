import { useState } from 'react';
import { getInitials } from '../format';

export type CoverArtVariant = 'large' | 'compact' | 'thumb';

interface CoverArtProps {
  readonly src: string | null | undefined;
  readonly title: string;
  readonly statusLabel?: string;
  readonly needsMatch?: boolean;
  readonly compact?: boolean;
  readonly variant?: CoverArtVariant;
  readonly className?: string;
}

function GamepadEmblem() {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.6}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className="games-placeholder-icon"
    >
      <path d="M6 11h4M8 9v4M15 12h.01M18 10h.01" />
      <path d="M17.32 5H6.68a4 4 0 0 0-3.978 3.59c-.006.052-.01.101-.017.152C2.604 9.416 2 14.456 2 16a3 3 0 0 0 3 3c1 0 1.5-.5 2-1l1.414-1.414A2 2 0 0 1 9.828 16h4.344a2 2 0 0 1 1.414.586L17 18c.5.5 1 1 2 1a3 3 0 0 0 3-3c0-1.545-.604-6.584-.685-7.258-.007-.05-.011-.1-.017-.151A4 4 0 0 0 17.32 5Z" />
    </svg>
  );
}

export function CoverArt({
  src,
  title,
  statusLabel,
  needsMatch = false,
  compact = false,
  variant,
  className = '',
}: CoverArtProps) {
  const [failedSrc, setFailedSrc] = useState<string | null>(null);
  const trimmedSrc = src?.trim() || null;
  const showImage = Boolean(trimmedSrc && failedSrc !== trimmedSrc);
  const effectiveVariant: CoverArtVariant = variant ?? (compact ? 'thumb' : 'large');
  const frameVariantClass =
    effectiveVariant === 'thumb'
      ? 'games-cover-frame-compact'
      : effectiveVariant === 'compact'
        ? 'games-cover-frame-compact-poster'
        : '';

  return (
    <div className={['games-cover-frame', frameVariantClass, className].filter(Boolean).join(' ')}>
      {showImage && trimmedSrc ? (
        <img
          src={trimmedSrc}
          alt={title}
          loading="lazy"
          decoding="async"
          referrerPolicy="no-referrer"
          className="games-cover-img"
          onError={() => setFailedSrc(trimmedSrc)}
        />
      ) : (
        <div
          className={[
            'games-cover-placeholder',
            effectiveVariant === 'compact' ? 'games-cover-placeholder-compact' : '',
            needsMatch ? 'games-cover-placeholder-notice' : '',
          ]
            .filter(Boolean)
            .join(' ')}
        >
          {effectiveVariant === 'thumb' ? (
            <span className="games-placeholder-monogram">{getInitials(title)}</span>
          ) : effectiveVariant === 'compact' ? (
            <>
              <span className="games-placeholder-monogram-badge">{getInitials(title)}</span>
              <span className="games-placeholder-title-compact">{title}</span>
            </>
          ) : (
            <>
              <GamepadEmblem />
              <span className="games-placeholder-title">{title}</span>
              {statusLabel ? (
                <span
                  className={`games-placeholder-pill ${needsMatch ? 'games-placeholder-pill-notice' : ''}`}
                >
                  {statusLabel}
                </span>
              ) : null}
            </>
          )}
        </div>
      )}
      <span className="games-cover-hairline" aria-hidden="true" />
    </div>
  );
}
