import { ActionButton, Badge, Button, Divider, Text } from '@react-spectrum/s2';
import Edit from '@react-spectrum/s2/icons/Edit';
import FullScreen from '@react-spectrum/s2/icons/FullScreen';
import Heart from '@react-spectrum/s2/icons/Heart';
import HeartFilled from '@react-spectrum/s2/icons/HeartFilled';
import LinkIcon from '@react-spectrum/s2/icons/Link';
import MagicWand from '@react-spectrum/s2/icons/MagicWand';
import { useState } from 'react';
import { useGalleryI18n } from '../i18n';
import type { GalleryItemDetail } from '../types';

function formatBytes(bytes: number): string {
  if (bytes >= 1024 * 1024) {
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }
  if (bytes >= 1024) {
    return `${(bytes / 1024).toFixed(0)} KB`;
  }
  return `${bytes} B`;
}

interface GalleryInspectorProps {
  readonly detail: GalleryItemDetail | null;
  readonly initialPageIndex?: number;
  readonly hasCatalogs?: boolean;
  readonly onOpenLightbox: (pageIndex: number) => void;
  readonly onToggleFavorite: () => void;
  readonly onOpenEdit: () => void;
  readonly onOpenCatalog: () => void;
  readonly onAutoFill: () => void;
  readonly onUnlinkCatalog: (provider: string) => void;
  readonly onSplitSet: () => void;
}

export function GalleryInspector({
  detail,
  initialPageIndex = 0,
  hasCatalogs = false,
  onOpenLightbox,
  onToggleFavorite,
  onOpenEdit,
  onOpenCatalog,
  onAutoFill,
  onUnlinkCatalog,
  onSplitSet,
}: GalleryInspectorProps) {
  const { t } = useGalleryI18n();
  const [activePageIndex, setActivePageIndex] = useState(initialPageIndex);

  if (!detail) {
    return (
      <aside className="gal-inspector">
        <div className="gal-empty" style={{ padding: 18 }}>
          <span>{t('gallery.inspector.empty')}</span>
        </div>
      </aside>
    );
  }

  const clampedIdx = Math.min(activePageIndex, Math.max(0, detail.pages.length - 1));
  const activePage = detail.pages[clampedIdx] ?? detail.pages[0];

  return (
    <aside className="gal-inspector">
      {activePage ? (
        <button
          type="button"
          className="gal-preview-box"
          style={{ background: activePage.dominantColor, padding: 0, width: '100%' }}
          onClick={() => onOpenLightbox(clampedIdx)}
        >
          <img src={activePage.thumbnailUri} alt={detail.summary.title} />
        </button>
      ) : (
        <div
          className="gal-preview-box"
          style={{
            background: detail.summary.dominantColor,
            color: '#fff',
            fontSize: 12,
            padding: 16,
            textAlign: 'center',
          }}
        >
          {t('gallery.inspector.onlineOnly')}
        </div>
      )}

      {detail.pages.length > 1 ? (
        <div>
          <div className="gal-section-title" style={{ paddingLeft: 0 }}>
            {t('gallery.inspector.pages', { count: detail.pages.length })}
          </div>
          <div className="gal-page-strip">
            {detail.pages.map((page, idx) => (
              <button
                key={page.id}
                type="button"
                className="gal-page-thumb"
                data-active={idx === clampedIdx}
                onClick={() => setActivePageIndex(idx)}
              >
                <img src={page.thumbnailUri} alt="" />
              </button>
            ))}
          </div>
        </div>
      ) : null}

      <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
        <div style={{ fontSize: 15, fontWeight: 600, overflowWrap: 'anywhere' }}>
          {detail.summary.title}
        </div>
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, alignItems: 'center' }}>
          <Badge variant="neutral">{detail.summary.category}</Badge>
          {detail.summary.hasLocal ? (
            <Badge variant="positive">{t('gallery.badge.local')}</Badge>
          ) : null}
          {detail.summary.hasOnline ? (
            <Badge variant="informative">{t('gallery.badge.online')}</Badge>
          ) : null}
          {detail.summary.needsMatch ? (
            <Badge variant="notice">{t('gallery.badge.needsMatch')}</Badge>
          ) : null}
          {detail.summary.rating > 0 ? (
            <Badge variant="informative">{'★'.repeat(detail.summary.rating)}</Badge>
          ) : null}
          {detail.summary.gameTitle ? (
            <Badge variant="accent">{detail.summary.gameTitle}</Badge>
          ) : null}
        </div>
      </div>

      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
        {activePage ? (
          <Button variant="accent" size="S" onPress={() => onOpenLightbox(clampedIdx)}>
            <FullScreen />
            <Text>{t('gallery.action.openLightbox')}</Text>
          </Button>
        ) : null}
        {detail.canEdit ? (
          <>
            <ActionButton size="S" onPress={onToggleFavorite}>
              {detail.summary.favorite ? <HeartFilled /> : <Heart />}
              <Text>
                {detail.summary.favorite
                  ? t('gallery.action.unfavorite')
                  : t('gallery.action.favorite')}
              </Text>
            </ActionButton>
            <ActionButton size="S" onPress={onOpenEdit}>
              <Edit />
              <Text>{t('gallery.action.edit')}</Text>
            </ActionButton>
            {hasCatalogs ? (
              <>
                <ActionButton size="S" onPress={onAutoFill}>
                  <MagicWand />
                  <Text>{t('gallery.action.autoFill')}</Text>
                </ActionButton>
                <ActionButton size="S" onPress={onOpenCatalog}>
                  <LinkIcon />
                  <Text>{t('gallery.action.matchCatalog')}</Text>
                </ActionButton>
              </>
            ) : null}
            {detail.pages.length >= 2 ? (
              <ActionButton size="S" onPress={onSplitSet}>
                <Text>{t('gallery.action.splitSet')}</Text>
              </ActionButton>
            ) : null}
          </>
        ) : null}
      </div>

      <Divider />

      <div className="gal-kv-grid">
        {activePage ? (
          <>
            <span className="gal-kv-label">{t('gallery.inspector.resolution')}</span>
            <span className="gal-kv-value">{`${activePage.width} × ${activePage.height}`}</span>
            <span className="gal-kv-label">{t('gallery.inspector.format')}</span>
            <span className="gal-kv-value">{activePage.format.toUpperCase()}</span>
            <span className="gal-kv-label">{t('gallery.inspector.size')}</span>
            <span className="gal-kv-value">{formatBytes(activePage.sizeBytes)}</span>
          </>
        ) : null}
        {detail.summary.creator ? (
          <>
            <span className="gal-kv-label">{t('gallery.inspector.creator')}</span>
            <span className="gal-kv-value">{detail.summary.creator}</span>
          </>
        ) : null}
        {detail.summary.captureTime ? (
          <>
            <span className="gal-kv-label">{t('gallery.inspector.captured')}</span>
            <span className="gal-kv-value">
              {new Date(detail.summary.captureTime).toLocaleString()}
            </span>
          </>
        ) : null}
        {detail.summary.externalHint ? (
          <>
            <span className="gal-kv-label">{t('gallery.inspector.hint')}</span>
            <span className="gal-kv-value gal-mono">{detail.summary.externalHint}</span>
          </>
        ) : null}
        {detail.summary.sourceUri ? (
          <>
            <span className="gal-kv-label">{t('gallery.inspector.sourceUri')}</span>
            <a
              className="gal-kv-value"
              href={detail.summary.sourceUri}
              target="_blank"
              rel="noreferrer"
            >
              {detail.summary.sourceUri}
            </a>
          </>
        ) : null}
      </div>

      {detail.summary.tags.length > 0 ? (
        <div className="gal-chip-wrap" style={{ padding: 0 }}>
          {detail.summary.tags.map((tag) => (
            <span key={tag} className="gal-chip">
              {`#${tag}`}
            </span>
          ))}
        </div>
      ) : null}

      {detail.overriddenFields.length > 0 ? (
        <div>
          <div className="gal-section-title" style={{ paddingLeft: 0 }}>
            {t('gallery.inspector.overrides')}
          </div>
          <div className="gal-chip-wrap" style={{ padding: 0 }}>
            {detail.overriddenFields.map((field) => (
              <span key={field} className="gal-chip">
                {field}
              </span>
            ))}
          </div>
        </div>
      ) : null}

      {detail.catalogLinks.length > 0 ? (
        <div>
          <div className="gal-section-title" style={{ paddingLeft: 0 }}>
            {t('gallery.inspector.catalogLinks')}
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            {detail.catalogLinks.map((link) => (
              <div
                key={`${link.provider}:${link.externalId}`}
                style={{
                  padding: '6px 8px',
                  borderRadius: 6,
                  background: 'var(--gal-surface-alt)',
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontSize: 12, fontWeight: 600 }}>
                    {`${link.provider} #${link.externalId}`}
                  </div>
                  {link.sourceUri ? (
                    <a
                      href={link.sourceUri}
                      target="_blank"
                      rel="noreferrer"
                      style={{ fontSize: 11, overflowWrap: 'anywhere' }}
                    >
                      {link.title || link.sourceUri}
                    </a>
                  ) : null}
                </div>
                {detail.canEdit ? (
                  <ActionButton size="S" isQuiet onPress={() => onUnlinkCatalog(link.provider)}>
                    <Text>{t('gallery.action.unlink')}</Text>
                  </ActionButton>
                ) : null}
              </div>
            ))}
          </div>
        </div>
      ) : null}

      {detail.notes ? (
        <div>
          <div className="gal-section-title" style={{ paddingLeft: 0 }}>
            {t('gallery.inspector.notes')}
          </div>
          <p style={{ margin: 0, fontSize: 12, whiteSpace: 'pre-wrap' }}>{detail.notes}</p>
        </div>
      ) : null}

      {detail.accountObservations.length > 0 ? (
        <div>
          <div className="gal-section-title" style={{ paddingLeft: 0 }}>
            {t('gallery.inspector.accountObservations')}
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            {detail.accountObservations.map((obs) => (
              <div
                key={`${obs.connectionId}:${obs.externalId}`}
                style={{
                  padding: '6px 8px',
                  borderRadius: 6,
                  background: 'var(--gal-surface-alt)',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11 }}>
                  <span>{`${obs.provider} · ${obs.label}`}</span>
                  <span>{obs.status}</span>
                </div>
                <div className="gal-mono">{obs.externalId}</div>
              </div>
            ))}
          </div>
        </div>
      ) : null}

      {activePage && activePage.observations.length > 0 ? (
        <div>
          <div className="gal-section-title" style={{ paddingLeft: 0 }}>
            {t('gallery.inspector.observations')}
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            {activePage.observations.map((obs) => (
              <div
                key={`${obs.originId}:${obs.path}`}
                style={{
                  padding: '6px 8px',
                  borderRadius: 6,
                  background: 'var(--gal-surface-alt)',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11 }}>
                  <span>
                    {obs.provider
                      ? `${obs.device} · ${obs.provider}:${obs.externalId}`
                      : obs.device}
                  </span>
                  <span>
                    {obs.present ? t('gallery.inspector.present') : t('gallery.inspector.missing')}
                  </span>
                </div>
                <div className="gal-mono">{obs.path}</div>
              </div>
            ))}
          </div>
        </div>
      ) : null}
    </aside>
  );
}
